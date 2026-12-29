// Small helpers that Blazor cannot do by itself: colors, text size, and scroll positions.
window.gm = {
  look(dark, scale) { const r = document.documentElement; r.dataset.theme = dark ? "dark" : "light"; r.style.fontSize = 16 * scale + "px"; },
  panelTop() { document.querySelector(".panel-body")?.scrollTo(0, 0); },
  last: "",
  // A new message at the top of a long page would otherwise go unnoticed.
  seeMessage(text) { const m = document.querySelector("#page .message:not(.notice)"); if (m && text !== gm.last) m.scrollIntoView({ block: "nearest" }); gm.last = text; }
};
// After a search, the keyboard of the phone would cover the result.
document.addEventListener("keydown", e => { if (e.key === "Enter" && e.target.enterKeyHint === "search") e.target.blur(); });
(() => {
  // Back returns to the place where the learner was; a new page starts at its top.
  const places = {}; let key = "";
  const keyOf = m => m.dataset.key + (m.querySelector(".up") ? "|" + (m.querySelector("h1")?.textContent ?? "") : "");
  document.addEventListener("scroll", e => { if (e.target.id === "page" && keyOf(e.target) === key) places[key] = e.target.scrollTop; }, true);
  new MutationObserver(() => { const m = document.getElementById("page"); if (!m) return; const k = keyOf(m); if (k === key) return; key = k; gm.last = ""; m.scrollTop = places[k] ?? 0; })
    .observe(document.documentElement, { subtree: true, childList: true, attributes: true, attributeFilter: ["data-key"] });
})();
