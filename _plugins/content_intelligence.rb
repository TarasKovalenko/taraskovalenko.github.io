# frozen_string_literal: true

require "fileutils"

module ContentIntelligence
  module_function

  UTF8_BOM = "\xEF\xBB\xBF".b

  def write_utf8(path, content)
    File.binwrite(path, UTF8_BOM + content.b)
  end

  def ensure_utf8_bom(path)
    return unless File.file?(path)

    content = File.binread(path)
    File.binwrite(path, UTF8_BOM + content) unless content.start_with?(UTF8_BOM)
  end

  def slug_for(post)
    File.basename(post.relative_path, ".md").sub(/^\d{4}-\d{2}-\d{2}-/, "")
  end

  def normalized(values)
    Array(values).map { |value| value.to_s.downcase.strip }.reject(&:empty?)
  end

  # Pixel size of a PNG, JPEG, WebP or SVG file, or nil when it can't be read.
  def image_size(path)
    return unless File.file?(path)

    data = File.binread(path)
    if data.start_with?("\x89PNG".b)
      data[16, 8].unpack("N2")
    elsif data[8, 4] == "WEBP"
      case data[12, 4]
      when "VP8X" then [24, 27].map { |at| (data[at, 3] + "\0".b).unpack1("V") + 1 }
      when "VP8L" then data[21, 4].unpack1("V").then { |bits| [(bits & 0x3FFF) + 1, ((bits >> 14) & 0x3FFF) + 1] }
      when "VP8 " then data[26, 4].unpack("v2").map { |side| side & 0x3FFF }
      end
    elsif data.start_with?("\xFF\xD8".b)
      jpeg_size(data)
    elsif path.end_with?(".svg")
      data[/viewBox="([^"]+)"/, 1]&.split&.last(2)&.map { |side| side.to_f.round }
    end
  end

  def jpeg_size(data)
    at = 2
    while at < data.bytesize - 9
      marker = data.getbyte(at + 1)
      return data[at + 5, 4].unpack("n2").reverse if (0xC0..0xCF).cover?(marker) && ![0xC4, 0xC8, 0xCC].include?(marker)

      at += 2 + data[at + 2, 2].unpack1("n")
    end
  end

  module ImageFilter
    # Loads images lazily and sets their real proportions, so text doesn't jump while
    # they load. A width written in the post stays as the display width.
    def sized_images(html)
      source = @context.registers[:site].source
      html.to_s.gsub(/<img\b[^>]*>/) do |tag|
        attributes = ' loading="lazy" decoding="async"'
        src = tag[/\ssrc="(\/[^"]+)"/, 1]
        size = src && ContentIntelligence.image_size(File.join(source, src))
        if size
          width = tag[/\swidth="(\d+)"/, 1]&.to_i || size[0]
          tag = tag.gsub(/\s(?:width|height)="[^"]*"/, "")
          attributes += %( width="#{width}" height="#{(width * size[1] / size[0].to_f).round}")
        end
        tag.sub("<img", "<img#{attributes}")
      end
    end

    def image_size_attributes(src)
      size = ContentIntelligence.image_size(File.join(@context.registers[:site].source, src.to_s))
      size ? %(width="#{size[0]}" height="#{size[1]}") : ""
    end
  end
  Liquid::Template.register_filter(ImageFilter)

  WORDS_PER_MINUTE = 200

  # Counts prose only. Takes the Markdown source, because rendered HTML adds
  # markup and code line numbers to the word count.
  def reading_minutes(markdown)
    prose = markdown
      .gsub(/^[ \t]*(`{3,}|~{3,}).*?^[ \t]*\1[ \t]*$/m, " ")
      .gsub(/<!--.*?-->/m, " ")
      .gsub(/<[^>\n]+>/, " ")
      .gsub(/^\{:.*\}[ \t]*$/, " ")
      .gsub(/!?\[([^\]]*)\]\([^)]*\)(\{:[^}]*\})?/, '\1')
    words = prose.scan(/[[:alnum:]][[:alnum:]'’.\-]*/).length
    [(words / WORDS_PER_MINUTE.to_f).ceil, 1].max
  end

  class Generator < Jekyll::Generator
    safe true
    priority :low

    def generate(site)
      uk_posts = site.posts.docs
      en_posts = site.collections.fetch("posts_en").docs.sort_by(&:date).reverse
      uk_by_slug = uk_posts.to_h { |post| [ContentIntelligence.slug_for(post), post] }
      en_by_slug = en_posts.to_h { |post| [ContentIntelligence.slug_for(post), post] }

      attach_metadata(site, uk_posts, "uk", "/posts")
      attach_metadata(site, en_posts, "en", "/en/posts")
      attach_translations(uk_by_slug, en_by_slug)
      attach_learning_paths(site, uk_by_slug, "learning_paths")
      attach_learning_paths(site, en_by_slug, "learning_paths_en")
      attach_related_posts(uk_posts)
      attach_related_posts(en_posts)
      add_archive_redirects(site)
      site.data["graph"] = {
        "uk" => article_graph(site, uk_by_slug, "/posts/"),
        "en" => article_graph(site, en_by_slug, "/en/posts/")
      }

      site.config["posts_by_slug"] = uk_by_slug
      site.config["english_posts"] = en_posts
    end

    private

    def attach_metadata(site, posts, language, url_prefix)
      metadata = site.data.fetch("content_metadata", {})
      posts.each do |post|
        slug = ContentIntelligence.slug_for(post)
        post.data["content_meta"] = metadata.fetch(slug, {})
        post.data["source_slug"] = slug
        post.data["reading_minutes"] = ContentIntelligence.reading_minutes(post.content)
        post.data["lang"] = language
        card = "/assets/img/social/posts/#{slug}-#{language}.jpg"
        post.data["social_image"] = card if File.file?(File.join(site.source, card))
        post.data["markdown_url"] = "#{url_prefix}/#{slug}/index.md"
      end
    end

    def attach_translations(uk_by_slug, en_by_slug)
      uk_by_slug.each do |slug, post|
        counterpart = en_by_slug[slug]
        next unless counterpart

        post.data["translation_url"] = counterpart.url
        post.data["translation_lang"] = "en"
        counterpart.data["translation_url"] = post.url
        counterpart.data["translation_lang"] = "uk"
      end
    end

    def attach_learning_paths(site, posts_by_slug, data_key)
      Array(site.data[data_key]).each do |path|
        documents = Array(path["posts"]).filter_map { |slug| posts_by_slug[slug] }
        path["documents"] = documents
        path["count"] = documents.length

        documents.each_with_index do |post, index|
          post.data["learning_path"] = {
            "id" => path["id"],
            "title" => path["title"],
            "description" => path["description"],
            "level" => path["level"],
            "position" => index + 1,
            "total" => documents.length,
            "previous_post" => index.positive? ? documents[index - 1] : nil,
            "next_post" => documents[index + 1]
          }
        end
      end
    end

    def add_archive_redirects(site)
      site.data.fetch("archive_redirects", {}).each do |type, slugs|
        slugs.each do |old_slug, new_slug|
          page = Jekyll::PageWithoutAFile.new(site, site.source, "#{type}/#{old_slug}", "index.html")
          page.data.merge!("layout" => "redirect", "redirect_to" => "/#{type}/#{new_slug}/", "sitemap" => false)
          site.pages << page
        end
      end
    end

    # Nearly every article has these topics, so as graph hubs they would connect everything.
    BROAD_TOPICS = [".net", "C#"].freeze

    # Nodes are articles and topics. Edges are links written in the article text ("link")
    # and topic membership ("topic").
    def article_graph(site, posts_by_slug, url_prefix)
      names = site.data.fetch("category_names", {})
      topics = posts_by_slug.values.flat_map { |post| post.data["categories"] }.uniq - BROAD_TOPICS
      topic_nodes = topics.sort.map { |topic| { "id" => "topic:#{topic}", "kind" => "topic", "title" => names.fetch(topic, topic) } }
      article_nodes = posts_by_slug.map do |slug, post|
        { "id" => slug, "kind" => "article", "title" => post.data["title"], "url" => post.url, "minutes" => post.data["reading_minutes"] }
      end

      links = posts_by_slug.flat_map do |slug, post|
        targets = post.content.scan(/#{Regexp.escape("](#{url_prefix}")}([a-z0-9-]+)/).flatten.uniq
        targets.select { |target| target != slug && posts_by_slug.key?(target) }.map { |target| [slug, target].sort }
      end
      link_edges = links.uniq.map { |from, to| { "source" => from, "target" => to, "kind" => "link" } }
      topic_edges = posts_by_slug.flat_map do |slug, post|
        (post.data["categories"] - BROAD_TOPICS).map { |topic| { "source" => slug, "target" => "topic:#{topic}", "kind" => "topic" } }
      end

      { "nodes" => topic_nodes + article_nodes, "edges" => topic_edges + link_edges }
    end

    # The neighbouring track steps already have their own links under the article.
    def attach_related_posts(posts)
      posts.each do |post|
        categories = ContentIntelligence.normalized(post.data["categories"])
        tags = ContentIntelligence.normalized(post.data["tags"])
        path_id = post.data.dig("learning_path", "id")
        neighbours = %w[previous_post next_post].map { |key| post.data.dig("learning_path", key) }

        ranked = posts.filter_map do |candidate|
          next if candidate == post || neighbours.include?(candidate)

          candidate_categories = ContentIntelligence.normalized(candidate.data["categories"])
          candidate_tags = ContentIntelligence.normalized(candidate.data["tags"])
          category_overlap = (categories & candidate_categories).length
          tag_overlap = (tags & candidate_tags).length
          same_path = path_id && candidate.data.dig("learning_path", "id") == path_id
          score = (category_overlap * 4) + (tag_overlap * 2) + (same_path ? 6 : 0)
          next if score.zero?

          [candidate, score]
        end

        post.data["related_posts"] = ranked
          .sort_by { |candidate, score| [-score, -candidate.date.to_i] }
          .first(3)
          .map(&:first)
      end
    end
  end

  def raw_markdown(post, site)
    source_path = site.in_source_dir(post.relative_path)
    source = File.read(source_path)
    body = source.split(/^---\s*$\n/, 3).fetch(2, source).sub(/\A\s+/, "")
    categories = Array(post.data["categories"]).join(", ")
    tags = Array(post.data["tags"]).join(", ")
    canonical = "#{site.config["url"]}#{site.config["baseurl"]}#{post.url}"

    <<~MARKDOWN
      # #{post.data["title"]}

      - Canonical URL: #{canonical}
      - Published: #{post.date.strftime("%Y-%m-%d")}
      - Categories: #{categories}
      - Tags: #{tags}

      #{body}
    MARKDOWN
  end

  Jekyll::Hooks.register :site, :post_write do |site|
    uk_full_document = [
      "# #{site.config["title"]} - Full article corpus",
      "",
      "> #{site.config["description"].to_s.strip}",
      "",
      "Canonical site: #{site.config["url"]}#{site.config["baseurl"]}",
      ""
    ]

    en_full_document = [
      "# #{site.config["title"]} - Full English article corpus",
      "",
      "> Practical engineering notes about .NET, architecture, cloud platforms, performance, and AI engineering.",
      "",
      "Canonical site: #{site.config["url"]}#{site.config["baseurl"]}/en/",
      ""
    ]

    document_sets = [
      [site.posts.docs, "posts", uk_full_document],
      [site.collections.fetch("posts_en").docs.sort_by(&:date).reverse, "en/posts", en_full_document]
    ]

    document_sets.each do |posts, prefix, corpus|
      posts.each do |post|
        slug = ContentIntelligence.slug_for(post)
        markdown = ContentIntelligence.raw_markdown(post, site)
        destination = File.join(site.dest, prefix, slug, "index.md")
        FileUtils.mkdir_p(File.dirname(destination))
        ContentIntelligence.write_utf8(destination, markdown)
        corpus << markdown
        corpus << "\n---\n"
      end
    end

    ContentIntelligence.write_utf8(File.join(site.dest, "llms-full.txt"), uk_full_document.join("\n"))
    FileUtils.mkdir_p(File.join(site.dest, "en"))
    ContentIntelligence.write_utf8(File.join(site.dest, "en", "llms-full.txt"), en_full_document.join("\n"))
    ContentIntelligence.ensure_utf8_bom(File.join(site.dest, "llms.txt"))
    ContentIntelligence.ensure_utf8_bom(File.join(site.dest, "en", "llms.txt"))
  end
end
