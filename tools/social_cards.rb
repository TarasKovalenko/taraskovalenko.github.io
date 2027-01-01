# frozen_string_literal: true

# Renders a 1200x630 social preview for every article, in both languages.
#
# Usage: ruby tools/social_cards.rb            only the missing cards
#        ruby tools/social_cards.rb --force    all cards, for example after a title change
#
# Needs Google Chrome, sips (macOS) and a connection for the web fonts.

require "cgi"
require "date"
require "fileutils"
require "tmpdir"
require "yaml"

ROOT = File.expand_path("..", __dir__)
OUT = File.join(ROOT, "assets", "img", "social", "posts")
CHROME = ENV.fetch("CHROME", "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome")

TEMPLATE = <<~HTML
  <!doctype html>
  <meta charset="utf-8">
  <link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Literata:opsz,wght@7..72,400;7..72,500;7..72,600&display=block">
  <style>
    * { box-sizing: border-box; margin: 0; }
    body { background: %<background>s; color: #1e1c24; font-family: Literata, Georgia, serif; height: 630px; overflow: hidden; width: 1200px; }
    .card { display: grid; grid-template: auto 1fr / 232px 1fr; height: 630px; padding: 60px 72px; }
    .name { font-size: 32px; font-weight: 600; grid-column: 1 / -1; letter-spacing: -0.01em; }
    .year { align-self: end; color: #8b8994; font-size: 76px; font-variant-numeric: oldstyle-nums; letter-spacing: -0.02em; line-height: 1.12; }
    h1 { align-self: end; font-size: 84px; font-weight: 500; letter-spacing: -0.02em; line-height: 1.12; text-wrap: balance; }
    .drawn { display: flex; flex-direction: column; gap: 28px; height: 630px; padding: 48px 72px 40px; }
    .drawn h1 { align-self: start; font-size: 58px; }
    .drawn img { flex: 1; min-height: 0; object-fit: contain; object-position: left bottom; width: 100%%; }
  </style>
  %<body>s
  <script>
    document.fonts.ready.then(() => {
      const title = document.querySelector("h1");
      const limit = document.querySelector(".drawn") ? 136 : 400;
      for (let size = parseFloat(getComputedStyle(title).fontSize); title.offsetHeight > limit && size > 32; size -= 2) title.style.fontSize = `${size}px`;
    });
  </script>
HTML

Card = Struct.new(:source, :language, keyword_init: true) do
  def slug = File.basename(source, ".md").sub(/^\d{4}-\d{2}-\d{2}-/, "")
  def output = File.join(OUT, "#{slug}-#{language}.jpg")

  def html
    text = File.read(source, encoding: "UTF-8")
    data = YAML.safe_load(text.split(/^---\s*$/, 3)[1], permitted_classes: [Time, Date])
    title = CGI.escapeHTML(data.fetch("title"))
    drawing = text[%r{\]\((/assets/img/posts/[^)]+\.svg)\)}, 1]
    return format(TEMPLATE, background: "#ffffff", body: plain_body(title, data)) unless drawing

    path = File.join(ROOT, drawing)
    paper = File.read(path)[/<rect[^>]*width="960"[^>]*fill="(#\h{6})"/, 1] || "#ffffff"
    format(TEMPLATE, background: paper, body: %(<div class="drawn"><h1>#{title}</h1><img src="file://#{path}"></div>))
  end

  def plain_body(title, data)
    year = (data["date"]&.to_s || File.basename(source))[0, 4]
    %(<div class="card"><p class="name">Taras Kovalenko</p><p class="year">#{year}</p><h1>#{title}</h1></div>)
  end
end

cards = { "_posts" => "uk", "_posts_en" => "en" }.flat_map do |folder, language|
  Dir[File.join(ROOT, folder, "*.md")].map { |source| Card.new(source: source, language: language) }
end
cards.reject! { |card| File.file?(card.output) } unless ARGV.include?("--force")
FileUtils.mkdir_p(OUT)

queue = Queue.new
cards.each { |card| queue << card }
queue.close
Dir.mktmpdir do |tmp|
  Array.new(4) do |worker|
    Thread.new do
      while (card = queue.pop)
        page = File.join(tmp, "#{card.slug}-#{card.language}.html")
        png = page.sub(/html\z/, "png")
        File.write(page, card.html)
        system(CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
               "--user-data-dir=#{File.join(tmp, "chrome-#{worker}")}", "--virtual-time-budget=8000",
               "--window-size=1200,630", "--screenshot=#{png}", "file://#{page}", out: File::NULL, err: File::NULL)
        system("sips", "-s", "format", "jpeg", "-s", "formatOptions", "85", png, "--out", card.output, out: File::NULL, err: File::NULL)
        warn "Failed: #{card.slug} (#{card.language})" unless File.file?(card.output)
      end
    end
  end.each(&:join)
end
puts "Rendered #{cards.size} social cards to #{OUT}"
