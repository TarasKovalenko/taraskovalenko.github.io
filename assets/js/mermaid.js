const blocks = [...document.querySelectorAll(".article-content pre > code.language-mermaid")];

if (blocks.length) {
  const isEnglish = document.documentElement.lang === "en";
  const labels = isEnglish ? {
    diagram: "Diagram",
    loading: "Rendering diagram...",
    source: "Show Mermaid source",
    error: "Unable to render the diagram.",
    errorHint: "The Mermaid source is available below."
  } : {
    diagram: "Діаграма",
    loading: "Будуємо діаграму...",
    source: "Показати Mermaid-код",
    error: "Не вдалося побудувати діаграму.",
    errorHint: "Mermaid-код доступний нижче."
  };

  const diagrams = blocks.map((code, index) => {
    const source = code.textContent.trim();
    const figure = document.createElement("figure");
    figure.className = "mermaid-figure";
    figure.setAttribute("aria-label", `${labels.diagram} ${index + 1}`);

    const viewport = document.createElement("div");
    viewport.className = "mermaid-viewport";
    viewport.innerHTML = `<p class="mermaid-status">${labels.loading}</p>`;

    const details = document.createElement("details");
    details.className = "mermaid-source";
    const summary = document.createElement("summary");
    summary.textContent = labels.source;
    const sourceBlock = document.createElement("pre");
    const sourceCode = document.createElement("code");
    sourceCode.textContent = source;
    sourceBlock.append(sourceCode);
    details.append(summary, sourceBlock);

    figure.append(viewport, details);
    code.parentElement.replaceWith(figure);

    return { figure, source, viewport };
  });

  let mermaid;
  let generation = 0;

  const showError = (diagram) => {
    diagram.figure.classList.add("has-error");
    diagram.viewport.innerHTML = `<p class="mermaid-status"><strong>${labels.error}</strong><br>${labels.errorHint}</p>`;
  };

  // Mind maps colour each branch from a generated rainbow that the theme variables can't
  // fully control, so the branches share one tint and only the root carries the accent.
  const mindmapCss = (dark) => {
    const colors = dark
      ? { node: "#2a2446", border: "#7d6ac4", text: "#e9e7ef", root: "#a48cff", rootText: "#19171f" }
      : { node: "#efeafd", border: "#8a72e0", text: "#1e1c24", root: "#512bd4", rootText: "#ffffff" };
    const shapes = (scope) => ["rect", "path", "circle", "polygon"].map((shape) => `${scope} ${shape}`).join(", ");
    return `
      ${shapes(".mindmap-node")} { fill: ${colors.node} !important; stroke: ${colors.border} !important; stroke-width: 1px !important; }
      .mindmap-node text { fill: ${colors.text} !important; }
      .mindmap-node span { color: ${colors.text} !important; }
      .mindmap-node line { stroke-width: 0 !important; }
      [class*="section-edge"] { stroke: ${colors.border} !important; }
      ${shapes(".mindmap-node.section-root")} { fill: ${colors.root} !important; }
      .mindmap-node.section-root text { fill: ${colors.rootText} !important; }
      .mindmap-node.section-root span { color: ${colors.rootText} !important; }
    `;
  };

  const render = async () => {
    if (!mermaid) return;
    generation += 1;
    const dark = document.documentElement.dataset.theme === "dark";
    mermaid.initialize({
      startOnLoad: false,
      securityLevel: "strict",
      theme: "base",
      fontFamily: '"Onest", system-ui, sans-serif',
      // Same colours as _sass/_tokens.scss. Mermaid needs literal values to derive shades.
      themeVariables: dark ? {
        darkMode: true,
        background: "#1f1d26",
        primaryColor: "#2a2446",
        primaryTextColor: "#e9e7ef",
        primaryBorderColor: "#7d6ac4",
        lineColor: "#a29fad",
        textColor: "#e9e7ef",
        secondaryColor: "#2c2a33",
        tertiaryColor: "#221f29",
        edgeLabelBackground: "#1f1d26",
        noteBkgColor: "#2c2a33",
        noteBorderColor: "#3d3a45",
        noteTextColor: "#e9e7ef"
      } : {
        background: "#ffffff",
        primaryColor: "#efeafd",
        primaryTextColor: "#1e1c24",
        primaryBorderColor: "#8a72e0",
        lineColor: "#5c5966",
        textColor: "#1e1c24",
        secondaryColor: "#f3f2f6",
        tertiaryColor: "#f7f8fa",
        edgeLabelBackground: "#ffffff",
        noteBkgColor: "#f3f2f6",
        noteBorderColor: "#cdcad4",
        noteTextColor: "#1e1c24"
      },
      themeCSS: mindmapCss(dark),
      flowchart: { htmlLabels: true, curve: "basis", useMaxWidth: true },
      sequence: { useMaxWidth: true, wrap: true },
      mindmap: { useMaxWidth: true }
    });

    await Promise.all(diagrams.map(async (diagram, index) => {
      try {
        diagram.figure.classList.remove("has-error");
        const result = await mermaid.render(`tk-mermaid-${generation}-${index}`, diagram.source);
        diagram.viewport.innerHTML = result.svg;
        result.bindFunctions?.(diagram.viewport);
        const svg = diagram.viewport.querySelector("svg");
        svg?.setAttribute("role", "img");
        svg?.setAttribute("aria-label", `${labels.diagram} ${index + 1}`);
      } catch {
        showError(diagram);
      }
    }));
  };

  try {
    ({ default: mermaid } = await import("https://cdn.jsdelivr.net/npm/mermaid@11.16.0/dist/mermaid.esm.min.mjs"));
    await render();
  } catch {
    diagrams.forEach(showError);
  }

  document.addEventListener("tk-theme-change", render);
}
