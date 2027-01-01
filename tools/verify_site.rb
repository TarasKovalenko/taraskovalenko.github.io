# frozen_string_literal: true

require "nokogiri"
require "json"
require "rexml/document"

root = File.expand_path(ARGV.fetch(0, "_site"))
source_root = File.expand_path("..", __dir__)
post_sources = Dir[File.join(source_root, "_posts", "*.md")]
english_post_sources = Dir[File.join(source_root, "_posts_en", "*.md")]
source_slugs = post_sources.map { |source| File.basename(source, ".md").sub(/^\d{4}-\d{2}-\d{2}-/, "") }.sort
english_slugs = english_post_sources.map { |source| File.basename(source, ".md") }.sort

abort "English article coverage does not match Ukrainian sources" unless english_slugs == source_slugs

post_sources.each do |source|
  slug = File.basename(source, ".md").sub(/^\d{4}-\d{2}-\d{2}-/, "")
  output = File.join(root, "posts", slug, "index.html")
  abort "Missing legacy article URL: /posts/#{slug}/" unless File.file?(output)
  markdown_output = File.join(root, "posts", slug, "index.md")
  abort "Missing Markdown endpoint: /posts/#{slug}/index.md" unless File.file?(markdown_output)
  abort "Markdown endpoint is empty: /posts/#{slug}/index.md" if File.size(markdown_output) < 100

  english_output = File.join(root, "en", "posts", slug, "index.html")
  abort "Missing English article URL: /en/posts/#{slug}/" unless File.file?(english_output)
  english_markdown = File.join(root, "en", "posts", slug, "index.md")
  abort "Missing English Markdown endpoint: /en/posts/#{slug}/index.md" unless File.file?(english_markdown)
  abort "English Markdown endpoint is empty: /en/posts/#{slug}/index.md" if File.size(english_markdown) < 100

  uk_document = Nokogiri::HTML(File.read(output))
  en_document = Nokogiri::HTML(File.read(english_output))
  abort "Ukrainian article language changed: #{slug}" unless uk_document.at_css("html")["lang"] == "uk"
  abort "English article language is missing: #{slug}" unless en_document.at_css("html")["lang"] == "en"
  abort "Ukrainian article is missing its English alternate: #{slug}" unless uk_document.at_css('link[hreflang="en"]')
  abort "English article is missing its Ukrainian alternate: #{slug}" unless en_document.at_css('link[hreflang="uk"]')
  abort "English article switcher is missing: #{slug}" unless en_document.at_css(".article-language-switch")
  abort "English article switcher should sit in the meta line: #{slug}" unless en_document.at_css(".article-meta .article-language-switch")
end

home = Nokogiri::HTML(File.read(File.join(root, "index.html")))
card_count = home.css("[data-article]").size
abort "Expected #{post_sources.size} article cards, found #{card_count}" unless card_count == post_sources.size
abort "CSS-native interface icons are missing" if home.css(".ui-search, .ui-theme").size < 2

english_home = Nokogiri::HTML(File.read(File.join(root, "en", "index.html")))
english_card_count = english_home.css("[data-article]").size
abort "Expected #{post_sources.size} English article cards, found #{english_card_count}" unless english_card_count == post_sources.size
abort "English home links leaked to Ukrainian articles" if english_home.css('[data-article] a[href^="/posts/"]').any?
abort "English search index is incomplete" unless english_home.css("[data-search-item]").size == english_post_sources.size
abort "Decorative home sections should be removed" if home.at_css(".signal-card, .topic-ticker, .generated-cover, .newsletter")
abort "Home ledger is incomplete" unless home.css(".ledger .year-group .entry[data-article]").size == post_sources.size
abort "English home ledger is incomplete" unless english_home.css(".ledger .year-group .entry[data-article]").size == english_post_sources.size
abort "Home track sentence should link all four tracks" unless home.css(".home-tracks a").size == 4
abort "English home track sentence should link all four tracks" unless english_home.css(".home-tracks a").size == 4
abort "Article filters are missing" unless home.css(".filter-bar [data-filter]").size == 5
abort "The home ledger is text-only; thumbnails should be gone" if home.at_css(".post-item-thumb, .ledger img")

front_matter_year = lambda do |source|
  File.read(source)[/^date:\s*(\d{4})/, 1] || File.basename(source)[/\A(\d{4})-/, 1]
end
uk_years = post_sources.map(&front_matter_year).compact.uniq
en_years = english_post_sources.map(&front_matter_year).compact.uniq
abort "Could not read post years" if uk_years.empty? || en_years.empty?
abort "Expected #{uk_years.size} home year groups, found #{home.css(".year-group").size}" unless home.css(".year-group").size == uk_years.size
abort "Expected #{en_years.size} English home year groups, found #{english_home.css(".year-group").size}" unless english_home.css(".year-group").size == en_years.size
home.css(".year-group").each do |group|
  year = group.at_css("h2")&.text&.strip
  abort "Home year group #{year} holds a post from another year" unless group.css("time[datetime]").all? { |time| time["datetime"].start_with?(year.to_s) }
end

%w[404.html feed.xml llms.txt llms-full.txt offline.html paths/index.html robots.txt sitemap.xml sw.js].each do |endpoint|
  abort "Missing generated endpoint: /#{endpoint}" unless File.file?(File.join(root, endpoint))
end
%w[en/index.html en/feed.xml en/llms.txt en/llms-full.txt en/paths/index.html en/about/index.html].each do |endpoint|
  abort "Missing generated English endpoint: /#{endpoint}" unless File.file?(File.join(root, endpoint))
end
abort "Full LLM corpus is unexpectedly small" if File.size(File.join(root, "llms-full.txt")) < 100_000
abort "English LLM corpus is unexpectedly small" if File.size(File.join(root, "en", "llms-full.txt")) < 100_000

utf8_bom = "\xEF\xBB\xBF".b
%w[llms.txt llms-full.txt en/llms.txt en/llms-full.txt].each do |endpoint|
  abort "#{endpoint} is missing its UTF-8 signature" unless File.binread(File.join(root, endpoint), 3) == utf8_bom
end

REXML::Document.new(File.read(File.join(root, "feed.xml")))
REXML::Document.new(File.read(File.join(root, "en", "feed.xml")))

manifest_path = File.join(root, "assets", "img", "favicons", "site.webmanifest")
manifest = JSON.parse(File.read(manifest_path))
abort "Web manifest is missing its application name" if manifest["name"].to_s.empty?
manifest.fetch("icons").each do |icon|
  icon_path = icon.fetch("src").sub(%r{\A/}, "")
  abort "Manifest icon does not exist: #{icon["src"]}" unless File.file?(File.join(root, icon_path))
end

home_schema = JSON.parse(home.at_css('script[type="application/ld+json"]').text)
abort "Homepage structured data is not a WebSite" unless home_schema["@type"] == "WebSite"
english_home_schema = JSON.parse(english_home.at_css('script[type="application/ld+json"]').text)
abort "English homepage language metadata is missing" unless english_home_schema["inLanguage"] == "en-US"

stylesheet_path = File.join(root, "assets", "css", "site.css")
abort "Compiled stylesheet is missing" unless File.file?(stylesheet_path)
stylesheet = File.read(stylesheet_path)
abort "Editorial design tokens are missing" unless stylesheet.include?("--measure")
abort "Legacy design tokens leaked into the stylesheet" if stylesheet.include?("--paper")
abort "Stylesheet source map should not be generated" if File.file?("#{stylesheet_path}.map")

stylesheet_href = home.at_css('link[rel="stylesheet"][href*="/assets/css/site.css"]')&.[]("href")
abort "Homepage stylesheet link is missing" unless stylesheet_href
sw_source = File.read(File.join(root, "sw.js"))
sw_stylesheet_entry = sw_source[%r{"(/assets/css/site\.css[^"]*)"}, 1]
abort "Service worker is not precaching the versioned stylesheet URL" unless sw_stylesheet_entry
abort "Service worker precache URL does not match the homepage stylesheet URL: #{sw_stylesheet_entry.inspect} vs #{stylesheet_href.inspect}" unless sw_stylesheet_entry == stylesheet_href
script_src = home.at_css('script[src*="/assets/js/site.js"]')&.[]("src")
abort "Site script URL must be versioned and precached" unless script_src&.include?("?v=") && sw_source.include?("\"#{script_src}\"")
abort "Header brand mark should be removed" if home.at_css(".brand-mark")
abort "Footer archive link is missing" unless home.at_css('.site-footer a[href="/archives/"]')
abort "Footer RSS link is missing" unless home.at_css('.site-footer a[href="/feed.xml"]')
abort "English footer RSS link is missing" unless english_home.at_css('.site-footer a[href="/en/feed.xml"]')

sample_post_path = File.join(root, "posts", "result-pattern", "index.html")
sample_post = Nokogiri::HTML(File.read(sample_post_path))
post_schema = JSON.parse(sample_post.at_css('script[type="application/ld+json"]').text)
abort "Article structured data is not a BlogPosting" unless post_schema["@type"] == "BlogPosting"
comments_button = sample_post.at_css("[data-comments-load]")
abort "Production comments are missing" unless comments_button
abort "Comments repository is missing" if comments_button["data-repo"].to_s.empty?
abort "Article metadata is incomplete" unless sample_post.at_css('meta[property="article:published_time"]')
abort "Crowded article header elements should be removed" if sample_post.at_css(".article-facts, .article-byline, .breadcrumbs, .article-share")
abort "Article meta line is missing its date" unless sample_post.at_css(".article-meta time[datetime]")
abort "Article meta line is missing its level" unless sample_post.at_css(".article-meta [data-level]")&.text&.strip == "Intermediate"
abort "Article scope tags are missing" unless sample_post.css(".article-scope li").map { |item| item.text.strip } == [".NET", "error handling"]
abort "Article share actions are missing" unless sample_post.at_css(".article-end [data-share]") && sample_post.at_css(".article-end [data-copy-link]")
abort "Markdown article tools are missing" unless sample_post.at_css(".article-end .article-tools [data-copy-markdown][data-markdown-url]")
abort "Table of contents container is missing" unless sample_post.at_css(".article-toc [data-toc]")
abort "Learning-path navigation is missing" unless sample_post.at_css(".learning-path-callout")
abort "Related articles are missing" if sample_post.css(".related-articles a").size < 3

paths_page = Nokogiri::HTML(File.read(File.join(root, "paths", "index.html")))
abort "Expected four learning paths" unless paths_page.css(".path-card").size == 4
abort "Not every article belongs to a learning path" unless paths_page.css(".path-card li a").size == post_sources.size

english_paths_page = Nokogiri::HTML(File.read(File.join(root, "en", "paths", "index.html")))
abort "Expected four English learning paths" unless english_paths_page.css(".path-card").size == 4
abort "Not every English article belongs to a learning path" unless english_paths_page.css(".path-card li a").size == english_post_sources.size

archive_page = Nokogiri::HTML(File.read(File.join(root, "archives", "index.html")))
{
  "/" => home,
  "/en/" => english_home,
  "/posts/result-pattern/" => sample_post,
  "/en/posts/result-pattern/" => Nokogiri::HTML(File.read(File.join(root, "en", "posts", "result-pattern", "index.html"))),
  "/archives/" => archive_page,
  "/paths/" => paths_page,
  "/en/paths/" => english_paths_page
}.each do |url, document|
  main_text = document.at_css("main")&.text.to_s
  %w[· → ↗ ←].each do |glyph|
    abort "Template chrome glyph #{glyph} found inside <main> on #{url}" if main_text.include?(glyph)
  end
end
abort "Archive should use the year ledger" unless archive_page.css(".year-group").size == uk_years.size

search_items = home.css("[data-search-item]")
abort "Search index is incomplete" unless search_items.size == post_sources.size
abort "Weighted search metadata is missing" if search_items.any? { |item| item["data-topics"].to_s.empty? }
site_javascript = File.read(File.join(root, "assets", "js", "site.js"))
abort "Keyboard search navigation is missing" unless site_javascript.include?("ArrowDown") && site_javascript.include?("activeSearchIndex")
abort "Recent search support is missing" unless site_javascript.include?("tk-recent-searches")

mermaid_post = Nokogiri::HTML(File.read(File.join(root, "posts", "cli-jit-il", "index.html")))
abort "Mermaid source blocks are missing" if mermaid_post.css("code.language-mermaid").empty?
abort "Mermaid renderer is missing" unless mermaid_post.at_css('script[type="module"][src^="/assets/js/mermaid.js"]')
abort "Mermaid renderer asset is missing" unless File.file?(File.join(root, "assets", "js", "mermaid.js"))

Dir.glob(File.join(root, "**", "*.html")).each do |page_path|
  abort "Uppercase eyebrow label remains: #{page_path}" if Nokogiri::HTML(File.read(page_path)).at_css(".eyebrow")
end
categories_page = Nokogiri::HTML(File.read(File.join(root, "categories", "index.html")))
abort "Category cards should not show index numbers" if categories_page.at_css(".taxonomy-card > span, .taxonomy-card > i")
abort "Category cards are missing their article count" if categories_page.css(".taxonomy-card p").empty?
categories_page.css(".taxonomy-card p").each do |count_node|
  text = count_node.text.strip
  abort "Category card count is not a pluralized noun: \"#{text}\"" unless text.match?(/\A\d+ (стаття|статті|статей)\z/)
end
abort "Track cards should not show index numbers" if paths_page.css(".path-card header span").any? { |span| span.text.include?("/") }

def uk_article_word(count)
  mod100 = count % 100
  mod10 = count % 10
  if mod100 >= 11 && mod100 <= 14
    "статей"
  elsif mod10 == 1
    "стаття"
  elsif mod10 >= 2 && mod10 <= 4
    "статті"
  else
    "статей"
  end
end

Dir.glob(File.join(root, "categories", "*", "index.html")).each do |category_page_path|
  category_page = Nokogiri::HTML(File.read(category_page_path))
  next if category_page.at_css('meta[http-equiv="refresh"]')

  actual_count = category_page.css(".simple-post-list a").size
  expected_text = "#{actual_count} #{uk_article_word(actual_count)}"
  hero_text = category_page.at_css(".page-hero p")&.text&.strip
  abort "Ukrainian article count is wrong on #{category_page_path}: expected \"#{expected_text}\", got \"#{hero_text}\"" unless hero_text == expected_text
end

legacy_theme = %w[chi rpy].join
theme_reference = Dir.glob(File.join(root, "**", "*")).find do |path|
  File.file?(path) && File.binread(path).downcase.include?(legacy_theme)
rescue ArgumentError
  false
end
abort "Legacy theme reference leaked into generated output: #{theme_reference}" if theme_reference

archive_urls = Nokogiri::HTML(File.read(File.join(root, "tags", "index.html"))).css(".tag-cloud a").map { |link| link["href"] } +
  categories_page.css(".taxonomy-card").map { |link| link["href"] }
category_pages = Dir.glob(File.join(root, "categories", "*", "index.html")).reject { |path| File.read(path).include?('http-equiv="refresh"') }
abort "Topics page and _data/category_names.yml do not match the categories in use" unless categories_page.css(".taxonomy-card").size == category_pages.size
duplicate_archives = archive_urls.tally.select { |_, count| count > 1 }.keys
abort "Categories or tags share a URL, so one hides the other: #{duplicate_archives.join(", ")}" if duplicate_archives.any?

track_ids = home.css("[data-filter]").map { |button| button["data-filter"] } - ["all"]
[home, english_home].each do |document|
  abort "An article matches no home filter" unless document.css("[data-article]").all? { |entry| track_ids.include?(entry["data-track"]) }
end

home_minutes = home.css("[data-article]").to_h { |entry| [entry.at_css("a")["href"], entry.at_css(".entry-meta").text[/(\d+) хв/, 1]] }
paths_page.css(".path-card li").each do |step|
  href = step.at_css("a")["href"]
  abort "Reading time differs between pages: #{href}" unless step.at_css("small").text[/\d+/] == home_minutes[href]
end

Dir.glob(File.join(root, "en", "**", "*.html")).each do |page_path|
  leaked = Nokogiri::HTML(File.read(page_path)).css('a[href^="/categories/"], a[href^="/tags/"], a[href="/archives/"], a[href="/about/"]:not([hreflang])')
  abort "English page links to a Ukrainian-only page: #{page_path} #{leaked.first["href"]}" if leaked.any?
end
abort "Mobile table of contents is missing" unless sample_post.at_css("details[data-toc-inline] [data-toc]")

[["posts", "uk"], ["en/posts", "en"]].each do |prefix, language|
  Dir.glob(File.join(root, prefix, "*", "index.html")).each do |page_path|
    document = Nokogiri::HTML(File.read(page_path))
    slug = File.basename(File.dirname(page_path))
    document.css(".article-hero img, .article-content img").each do |image|
      abort "Image has no size, so text will jump: #{image["src"]} in #{page_path}" unless image["width"] && image["height"]
      next if image["src"].start_with?("http")

      abort "Image is over 300 KB, convert it to WebP: #{image["src"]}" if File.size(File.join(root, image["src"])) > 300_000
    end
    document.css(".article-content img").each do |image|
      abort "Image needs a real description, not a file name: #{image["src"]} in #{page_path}" if image["alt"].to_s.split.size < 3
    end
    card = document.at_css('meta[property="og:image"]')["content"].sub(%r{\Ahttps?://[^/]+}, "")
    abort "Social image does not exist: #{card}" unless File.file?(File.join(root, card))
    warn "No social card for #{slug} (#{language}). Run: ruby tools/social_cards.rb" unless card.include?("/social/posts/")
  end
end

{ "graph" => ["/posts/", post_sources.size], "en/graph" => ["/en/posts/", english_post_sources.size] }.each do |folder, (prefix, count)|
  page = Nokogiri::HTML(File.read(File.join(root, folder, "index.html")))
  graph = JSON.parse(page.at_css("[data-graph-source]").text)
  articles = graph["nodes"].select { |node| node["kind"] == "article" }
  ids = graph["nodes"].map { |node| node["id"] }
  connected = graph["edges"].flat_map { |edge| edge.values_at("source", "target") }.uniq
  abort "Graph is missing articles on /#{folder}/" unless articles.size == count && articles.all? { |node| node["url"].start_with?(prefix) }
  abort "Graph has an edge to an unknown node on /#{folder}/" unless (connected - ids).empty?
  abort "Graph has no links between articles on /#{folder}/" unless graph["edges"].any? { |edge| edge["kind"] == "link" }
  loose = ids - connected
  warn "Not connected in /#{folder}/, add a link or a topic: #{loose.join(", ")}" if loose.any?
end

puts "Verified #{post_sources.size} Ukrainian and #{english_post_sources.size} English articles, reciprocal language URLs, Markdown endpoints, bilingual cards, tracks, search, feeds, AI corpora, PWA files, comments, structured data, and no legacy theme output."
