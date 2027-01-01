// Article graph: articles and topics as nodes, drawn as SVG so every article stays a real link.
(() => {
  const figure = document.querySelector("[data-graph]");
  const source = document.querySelector("[data-graph-source]");
  if (!figure || !source) return;

  const svg = figure.querySelector("[data-graph-canvas]");
  const info = document.querySelector("[data-graph-info]");
  const isEnglish = document.documentElement.lang === "en";
  const text = isEnglish
    ? { minutes: "min read", links: "connections", articles: "articles", touchHint: "Tap a dot to see its connections, tap again to open the article." }
    : { minutes: "хв читання", links: "зв'язків", articles: "статей", touchHint: "Торкніться точки, щоб побачити її зв'язки. Ще один дотик відкриє статтю." };
  if (matchMedia("(hover: none)").matches) info.textContent = text.touchHint;
  const hint = info.textContent;
  const SVG = "http://www.w3.org/2000/svg";
  const create = (name, className, parent) => {
    const element = document.createElementNS(SVG, name);
    if (className) element.setAttribute("class", className);
    parent.append(element);
    return element;
  };

  const { nodes, edges } = JSON.parse(source.textContent);
  const byId = new Map(nodes.map((node) => [node.id, node]));
  nodes.forEach((node) => { node.neighbours = new Set(); });
  edges.forEach((edge) => {
    edge.a = byId.get(edge.source);
    edge.b = byId.get(edge.target);
    edge.a.neighbours.add(edge.b);
    edge.b.neighbours.add(edge.a);
  });
  const shortTitle = (title) => {
    const head = title.split(/: | - /)[0];
    return head.length > 30 ? `${head.slice(0, 28).trimEnd()}…` : head;
  };

  // ---- drawing
  const edgeLayer = create("g", "", svg);
  const nodeLayer = create("g", "", svg);
  const labelLayer = create("g", "", svg);
  edges.forEach((edge) => { edge.line = create("line", `graph-edge is-${edge.kind}`, edgeLayer); });
  nodes.forEach((node) => {
    const topic = node.kind === "topic";
    node.radius = topic ? 11 : 5 + Math.min(5, node.neighbours.size * 0.7);
    node.element = create(topic ? "g" : "a", `graph-node is-${node.kind}`, nodeLayer);
    node.element.setAttribute("aria-label", node.title);
    if (topic) {
      node.element.setAttribute("role", "button");
      node.element.setAttribute("tabindex", "0");
      node.element.setAttribute("aria-pressed", "false");
    } else {
      node.element.setAttribute("href", node.url);
      node.element.setAttribute("draggable", "false");
    }
    create("circle", "graph-hit", node.element).setAttribute("r", Math.max(16, node.radius + 6));
    create("circle", "graph-dot", node.element).setAttribute("r", node.radius);
    node.label = create("text", `graph-label is-${node.kind}`, labelLayer);
    node.label.textContent = topic ? node.title : shortTitle(node.title);
    node.label.setAttribute("aria-hidden", "true");
  });

  // ---- layout: free Fruchterman-Reingold, then stretched to fill the visible box
  let width = 0;
  let height = 0;
  const pad = { x: 0, top: 28, bottom: 44 };
  const clampNode = (node) => {
    node.x = Math.min(width - pad.x, Math.max(pad.x, node.x));
    node.y = Math.min(height - pad.bottom, Math.max(pad.top, node.y));
  };
  const seed = () => {
    const topics = nodes.filter((node) => node.kind === "topic");
    topics.forEach((node, index) => {
      const angle = (index / topics.length) * Math.PI * 2;
      node.x = width / 2 + Math.cos(angle) * width * 0.3;
      node.y = height / 2 + Math.sin(angle) * height * 0.3;
    });
    nodes.filter((node) => node.kind !== "topic").forEach((node, index) => {
      const near = [...node.neighbours].filter((other) => other.kind === "topic");
      const mean = (axis, fallback) => (near.length ? near.reduce((sum, other) => sum + other[axis], 0) / near.length : fallback);
      const angle = index * 2.39996;
      node.x = mean("x", width / 2) + Math.cos(angle) * 40;
      node.y = mean("y", height / 2) + Math.sin(angle) * 40;
    });
  };
  const step = (heat) => {
    const ideal = Math.sqrt((width * height) / nodes.length) * 0.72;
    nodes.forEach((node) => {
      node.dx = (width / 2 - node.x) * 0.12 * (height / width);
      node.dy = (height / 2 - node.y) * 0.12;
    });
    for (let i = 0; i < nodes.length; i += 1) {
      for (let j = i + 1; j < nodes.length; j += 1) {
        const a = nodes[i];
        const b = nodes[j];
        const x = a.x - b.x || 0.1;
        const y = a.y - b.y || 0.1;
        const force = (ideal * ideal) / (x * x + y * y);
        a.dx += x * force; a.dy += y * force;
        b.dx -= x * force; b.dy -= y * force;
      }
    }
    edges.forEach(({ a, b, kind }) => {
      const x = a.x - b.x;
      const y = a.y - b.y;
      const force = (Math.hypot(x, y) / ideal) * (kind === "link" ? 0.55 : 0.4);
      a.dx -= x * force; a.dy -= y * force;
      b.dx += x * force; b.dy += y * force;
    });
    nodes.forEach((node) => {
      const length = Math.hypot(node.dx, node.dy) || 1;
      const move = Math.min(length, heat);
      node.x += (node.dx / length) * move;
      node.y += (node.dy / length) * move;
    });
  };
  // Push apart dots whose labels would sit on top of each other.
  const separate = () => {
    const gapX = width > 700 ? 150 : 34;
    const gapY = width > 700 ? 38 : 30;
    for (let pass = 0; pass < 200; pass += 1) {
      for (let i = 0; i < nodes.length; i += 1) {
        for (let j = i + 1; j < nodes.length; j += 1) {
          const a = nodes[i];
          const b = nodes[j];
          const overlapX = gapX - Math.abs(a.x - b.x);
          const overlapY = gapY - Math.abs(a.y - b.y);
          if (overlapX <= 0 || overlapY <= 0) continue;
          const axis = overlapX / gapX < overlapY / gapY ? "x" : "y";
          const push = (axis === "x" ? overlapX : overlapY) * 0.25 * (a[axis] < b[axis] ? -1 : 1);
          a[axis] += push;
          b[axis] -= push;
        }
      }
      nodes.forEach(clampNode);
    }
  };
  const settle = () => {
    for (let i = 0; i < 400; i += 1) step(Math.max(0.5, (1 - i / 400) * width * 0.06));
    pad.x = width > 700 ? 90 : 24;
    const fit = (axis, from, to) => {
      const values = nodes.map((node) => node[axis]);
      const low = Math.min(...values);
      const span = Math.max(...values) - low || 1;
      nodes.forEach((node) => { node[axis] = from + ((node[axis] - low) / span) * (to - from); });
    };
    fit("x", pad.x, width - pad.x);
    fit("y", pad.top, height - pad.bottom);
    separate();
  };

  // ---- view: zoom spreads positions while dots and labels keep their size
  const view = { scale: 1, x: 0, y: 0 };
  let active = null;
  let pinnedTopic = null;
  const draw = () => {
    nodes.forEach((node) => {
      node.sx = node.x * view.scale + view.x;
      node.sy = node.y * view.scale + view.y;
      node.element.setAttribute("transform", `translate(${node.sx.toFixed(1)} ${node.sy.toFixed(1)})`);
      node.label.setAttribute("x", node.sx.toFixed(1));
      node.label.setAttribute("y", (node.sy + node.radius + 15).toFixed(1));
    });
    edges.forEach(({ a, b, line }) => {
      line.setAttribute("x1", a.sx.toFixed(1)); line.setAttribute("y1", a.sy.toFixed(1));
      line.setAttribute("x2", b.sx.toFixed(1)); line.setAttribute("y2", b.sy.toFixed(1));
    });
    placeLabels();
  };
  // Labels that would overlap are left out; zooming in makes room for them.
  const placeLabels = () => {
    const taken = [];
    const priority = (node) => (node === active ? 1000 : 0) + (active?.neighbours.has(node) ? 500 : 0) + (node.kind === "topic" ? 100 : 0) + node.neighbours.size;
    [...nodes].sort((a, b) => priority(b) - priority(a)).forEach((node) => {
      node.labelWidth ||= node.label.getComputedTextLength();
      const box = { left: node.sx - node.labelWidth / 2 - 4, right: node.sx + node.labelWidth / 2 + 4, top: node.sy + node.radius + 2, bottom: node.sy + node.radius + 20 };
      const related = !active || node === active || active.neighbours.has(node);
      const clash = (other) => box.left < other.right && box.right > other.left && box.top < other.bottom && box.bottom > other.top;
      const offDots = node.kind === "topic" || node === active || !nodes.some((other) => other !== node && clash({ left: other.sx - other.radius, right: other.sx + other.radius, top: other.sy - other.radius, bottom: other.sy + other.radius }));
      const inside = node === active || (box.left > 0 && box.right < width && box.bottom < height);
      const show = related && inside && offDots && !taken.some(clash);
      if (show) taken.push(box);
      node.label.classList.toggle("is-hidden", !show);
    });
  };

  const setActive = (node) => {
    active = node || pinnedTopic;
    figure.classList.toggle("has-active", Boolean(active));
    nodes.forEach((other) => {
      const lit = other === active || Boolean(active?.neighbours.has(other));
      other.element.classList.toggle("is-lit", lit);
      other.label.classList.toggle("is-lit", lit);
    });
    edges.forEach((edge) => edge.line.classList.toggle("is-lit", Boolean(active) && (edge.a === active || edge.b === active)));
    if (!active) {
      info.textContent = hint;
    } else {
      const title = document.createElement(active.kind === "topic" ? "strong" : "a");
      title.textContent = active.title;
      if (active.url) title.href = active.url;
      const detail = active.kind === "topic"
        ? `${text.articles}: ${active.neighbours.size}`
        : `${active.minutes} ${text.minutes}, ${text.links}: ${active.neighbours.size}`;
      info.replaceChildren(title, ` ${detail}`);
    }
    placeLabels();
  };

  // ---- pointer and keyboard
  const clampView = () => {
    view.x = Math.min(0, Math.max(width * (1 - view.scale), view.x));
    view.y = Math.min(0, Math.max(height * (1 - view.scale), view.y));
  };
  const zoom = (factor, x = width / 2, y = height / 2) => {
    const scale = Math.min(4, Math.max(1, view.scale * factor));
    view.x = x - ((x - view.x) / view.scale) * scale;
    view.y = y - ((y - view.y) / view.scale) * scale;
    view.scale = scale;
    clampView();
    figure.classList.toggle("is-zoomed", scale > 1);
    draw();
  };
  const togglePin = (node) => {
    pinnedTopic = pinnedTopic === node ? null : node;
    nodes.forEach((other) => {
      if (other.kind === "topic") other.element.setAttribute("aria-pressed", String(other === pinnedTopic));
    });
    setActive(pinnedTopic);
  };

  let drag = null;
  let dragged = false;
  const nodeAt = (target) => nodes.find((node) => node.element.contains(target));

  svg.addEventListener("pointerdown", (event) => {
    dragged = false;
    if (event.button) return;
    const node = nodeAt(event.target);
    // On touch screens a finger on the graph scrolls the page until it is zoomed in.
    if (event.pointerType === "touch" && view.scale === 1) return;
    drag = { id: event.pointerId, node: event.pointerType === "touch" ? null : node, x: event.clientX, y: event.clientY };
  });
  window.addEventListener("pointermove", (event) => {
    if (!drag || event.pointerId !== drag.id) return;
    const dx = event.clientX - drag.x;
    const dy = event.clientY - drag.y;
    if (!dragged && Math.hypot(dx, dy) < 5) return;
    dragged = true;
    figure.classList.add("is-dragging");
    drag.x = event.clientX;
    drag.y = event.clientY;
    if (drag.node) {
      // Connected dots follow a little, so the links are easy to trace.
      [drag.node, ...drag.node.neighbours].forEach((node) => {
        const pull = (node === drag.node ? 1 : 0.25) / view.scale;
        node.x += dx * pull;
        node.y += dy * pull;
        clampNode(node);
      });
    } else {
      view.x += dx;
      view.y += dy;
      clampView();
    }
    draw();
  });
  const endDrag = () => {
    drag = null;
    figure.classList.remove("is-dragging");
  };
  window.addEventListener("pointerup", endDrag);
  window.addEventListener("pointercancel", endDrag);
  svg.addEventListener("dragstart", (event) => event.preventDefault());

  let lastPointer = "mouse";
  svg.addEventListener("pointerdown", (event) => { lastPointer = event.pointerType; }, true);
  svg.addEventListener("click", (event) => {
    const node = nodeAt(event.target);
    if (dragged) {
      event.preventDefault();
      dragged = false;
      return;
    }
    if (!node) {
      pinnedTopic = null;
      setActive(null);
    } else if (node.kind === "topic") {
      togglePin(node);
    } else if (lastPointer === "touch" && event.detail && active !== node) {
      // There is no hover on touch: the first tap shows the title, the second opens it.
      event.preventDefault();
      setActive(node);
    }
  });
  nodes.forEach((node) => {
    node.element.addEventListener("pointerenter", (event) => {
      if (event.pointerType !== "touch" && !drag) setActive(node);
    });
    node.element.addEventListener("pointerleave", (event) => {
      if (event.pointerType !== "touch" && !drag) setActive(null);
    });
    node.element.addEventListener("focus", () => {
      if (node.element.matches(":focus-visible")) setActive(node);
    });
    node.element.addEventListener("blur", () => setActive(null));
  });
  svg.addEventListener("keydown", (event) => {
    const node = nodeAt(event.target);
    if (node?.kind === "topic" && (event.key === "Enter" || event.key === " ")) {
      event.preventDefault();
      togglePin(node);
    }
    if (event.key === "Escape") {
      pinnedTopic = null;
      setActive(null);
    }
  });
  // Plain scrolling belongs to the page; pinch and Ctrl/Cmd + wheel zoom the graph.
  svg.addEventListener("wheel", (event) => {
    if (!event.ctrlKey && !event.metaKey) return;
    event.preventDefault();
    const box = svg.getBoundingClientRect();
    zoom(Math.exp(-event.deltaY * 0.01), event.clientX - box.left, event.clientY - box.top);
  }, { passive: false });
  figure.querySelectorAll("[data-graph-zoom]").forEach((button) => {
    button.addEventListener("click", () => zoom(Number(button.dataset.graphZoom)));
  });

  new ResizeObserver(() => {
    const box = svg.getBoundingClientRect();
    if (!box.width || (box.width === width && box.height === height)) return;
    width = box.width;
    height = box.height;
    svg.setAttribute("viewBox", `0 0 ${width} ${height}`);
    Object.assign(view, { scale: 1, x: 0, y: 0 });
    figure.classList.remove("is-zoomed");
    seed();
    settle();
    draw();
  }).observe(svg);
  document.fonts?.ready.then(() => {
    nodes.forEach((node) => { node.labelWidth = 0; });
    if (width) draw();
  });
})();
