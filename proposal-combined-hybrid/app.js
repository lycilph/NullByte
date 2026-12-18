/* Combined hybrid — shared mockup behaviour: helpers, theme, drawer, tabs, toast, Ctrl+K palette. */
(function () {
  "use strict";
  var root = document.documentElement;
  function $(s, r) { return (r || document).querySelector(s); }
  function $all(s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); }
  function esc(s) { return String(s == null ? "" : s).replace(/[&<>"]/g, function (c) { return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]; }); }
  function hl(obj) {
    return esc(JSON.stringify(obj, null, 2))
      .replace(/"([^"]+)":/g, '<span class="k">"$1"</span>:')
      .replace(/: "([^"]*)"/g, ': <span class="s">"$1"</span>')
      .replace(/: ([0-9.]+)/g, ': <span class="n">$1</span>')
      .replace(/: (true|false)/g, ': <span class="b">$1</span>');
  }
  window.$ = $; window.$all = $all; window.esc = esc; window.hlJSON = hl;

  /* Theme toggle (B): CSS variables flip via [data-theme] ~ WPF DynamicResource dictionaries. */
  var themeBtn = document.getElementById("themeBtn");
  function setTheme(t) { root.setAttribute("data-theme", t); if (themeBtn) themeBtn.textContent = t === "light" ? "🌙 Dark" : "☀ Light"; }
  if (themeBtn) themeBtn.addEventListener("click", function () { setTheme(root.getAttribute("data-theme") === "light" ? "dark" : "light"); });

  /* Toast */
  var toastEl = document.getElementById("toast"), toastTimer = null;
  window.toast = function (msg) {
    if (!toastEl) { toastEl = document.createElement("div"); toastEl.id = "toast"; toastEl.className = "toast"; document.body.appendChild(toastEl); }
    toastEl.innerHTML = msg; toastEl.classList.add("show");
    clearTimeout(toastTimer); toastTimer = setTimeout(function () { toastEl.classList.remove("show"); }, 4200);
  };

  /* Drawer collapse (head click toggles; explicit Hide button inside stops propagation) */
  $all(".drawer-head").forEach(function (h) {
    h.addEventListener("click", function () { var d = h.parentElement; if (d) d.classList.toggle("closed"); });
  });
  $all("[data-drawer-close]").forEach(function (b) {
    b.addEventListener("click", function (e) { e.stopPropagation(); var d = b.closest(".drawer"); if (d) d.classList.add("closed"); });
  });

  /* Generic tab groups: buttons [data-tab-target] inside [data-tabs] toggle panels by id. */
  $all("[data-tabs]").forEach(function (group) {
    $all("button[data-tab-target]", group).forEach(function (btn) {
      btn.addEventListener("click", function () {
        $all("button[data-tab-target]", group).forEach(function (x) { x.classList.remove("on"); });
        btn.classList.add("on");
        var wrap = group.parentElement;
        $all("[data-tab-panel]", wrap).forEach(function (p) { p.hidden = p.getAttribute("data-tab-panel") !== btn.getAttribute("data-tab-target"); });
      });
    });
  });

  /* Ctrl+K palette: jump to page / live draft items. */
  var ITEMS = [
    { label: "Concept — how B + A + C compose", hint: "page", url: "index.html" },
    { label: "Workspace — catalog, detail, Problems", hint: "page", url: "workspace.html" },
    { label: "Graph — editable Atlas view", hint: "page", url: "graph.html" },
    { label: "Wizard — add server + connection", hint: "page", url: "wizard-server.html" },
    { label: "Wizard — add narrative event (live preview)", hint: "page", url: "wizard-event.html" },
    { label: "Overview — per-file health & coverage", hint: "page", url: "overview.html" },
    { label: "Publish — gate, impact, diffs", hint: "page", url: "publish.html" },
    { label: "NEW server tidelane-exchange (draft)", hint: "network.json", url: "workspace.html" },
    { label: "NEW milestone expansion.market.first-tidelane-hack", hint: "progression.json", url: "workspace.html" },
    { label: "NEW event system.tidelane-first-hack — {host} fault", hint: "events.json · NB5xxx", url: "wizard-event.html" },
    { label: "Server harbor (real)", hint: "network.json", url: "workspace.html" },
    { label: "Capability network.scan (real)", hint: "progression.json", url: "workspace.html" }
  ];
  var pal = document.getElementById("palette"), palInput = document.getElementById("palInput"), palList = document.getElementById("palList");
  var palIdx = 0, palVisible = ITEMS.slice();
  function renderPal(q) {
    palVisible = ITEMS.filter(function (i) { return !q || (i.label + " " + i.hint).toLowerCase().indexOf(q.toLowerCase()) >= 0; });
    palIdx = 0;
    if (!palList) return;
    palList.innerHTML = palVisible.length ? palVisible.map(function (i, n) {
      return '<div class="pal-item' + (n === 0 ? " on" : "") + '" data-i="' + n + '"><span>' + esc(i.label) + '</span><span class="muted small">' + esc(i.hint) + "</span></div>";
    }).join("") : '<div class="pal-item muted">No matches</div>';
    $all(".pal-item[data-i]", palList).forEach(function (el) { el.addEventListener("click", function () { go(palVisible[+el.getAttribute("data-i")]); }); });
  }
  function go(i) { if (i) window.location.href = i.url; }
  function openPal() { if (!pal) return; pal.classList.add("open"); palInput.value = ""; renderPal(""); setTimeout(function () { palInput.focus(); }, 30); }
  function closePal() { if (pal) pal.classList.remove("open"); }
  var palBtn = document.getElementById("palBtn");
  if (palBtn) palBtn.addEventListener("click", openPal);
  if (pal) {
    pal.addEventListener("click", function (e) { if (e.target === pal) closePal(); });
    palInput.addEventListener("input", function () { renderPal(palInput.value); });
    palInput.addEventListener("keydown", function (e) {
      var items = $all(".pal-item[data-i]", palList);
      if (e.key === "ArrowDown" || e.key === "ArrowUp") { e.preventDefault(); palIdx = Math.max(0, Math.min(items.length - 1, palIdx + (e.key === "ArrowDown" ? 1 : -1))); items.forEach(function (el, n) { el.classList.toggle("on", n === palIdx); }); }
      else if (e.key === "Enter") go(palVisible[palIdx]);
      else if (e.key === "Escape") closePal();
    });
  }
  document.addEventListener("keydown", function (e) {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") { e.preventDefault(); openPal(); }
    if (e.key === "Escape") closePal();
  });
})();
