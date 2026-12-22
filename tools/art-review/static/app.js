"use strict";
// Pages: #/ rounds, #/r/<round> one round, #/r/<round>/a/<asset> one asset, #/r/<round>/v/<group|asset id> zoom viewer.
// Every change is written to localStorage first and leaves it only once the server confirms it.

const $ = id => document.getElementById(id);
const app = $("app");
const VERDICTS = { accept: "Accept", revise: "Revise", reject: "Reject" };
let rounds = [], maxNote = 2000, scrolls = {}, lastHash = null, repaint = () => {};

function el(tag, props = {}, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) {
    if (v == null || v === false) continue;
    if (k.startsWith("on")) e.addEventListener(k.slice(2), v);
    else if (k === "class") e.className = v;
    else if (k in e && k !== "list") e[k] = v;
    else e.setAttribute(k, v);
  }
  e.append(...kids.flat(2).filter(k => k != null && k !== false));
  return e;
}
const show = (...kids) => app.replaceChildren(...kids.flat(2).filter(k => k != null && k !== false));
const go = hash => { location.hash = hash; };
const roundUrl = (r, rest = "") => `#/r/${encodeURIComponent(r.id)}${rest}`;
const plural = (n, word) => `${n} ${word}${n === 1 ? "" : "s"}`;

// ---------------------------------------------------------------- saving

const PREFIX = "art-review:";
const pending = new Map();            // "<round>|<asset>" -> {verdict?, note?}
let saving = false, failure = null, retryTimer = 0, retryDelay = 2000, savedAt = {}, storageOk = true;

try {
  for (const k of Object.keys(localStorage)) if (k.startsWith(PREFIX)) pending.set(k.slice(PREFIX.length), JSON.parse(localStorage[k]));
} catch { storageOk = false; }

function keep(key) {
  try {
    if (pending.has(key)) localStorage[PREFIX + key] = JSON.stringify(pending.get(key));
    else localStorage.removeItem(PREFIX + key);
    storageOk = true;
  } catch { storageOk = false; }
}

async function post(url, body) {
  const stop = new AbortController();
  const timer = setTimeout(() => stop.abort(), 12000);
  let res;
  try {
    res = await fetch(url, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal: stop.signal });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw Object.assign(new Error(data.error || (res.status >= 502 ? "the review app on the PC isn't answering" : `the server answered ${res.status}`)), { refused: res.status < 500 && res.status !== 408 && !!data.error });
    return data;
  } catch (e) {
    if (e.name === "AbortError" || e instanceof TypeError) throw new Error("the PC can't be reached");
    throw e;
  } finally { clearTimeout(timer); }
}

const keyOf = (r, a) => `${r.id}|${a.id}`;
function entry(r, a) {
  return { verdict: null, note: "", bulk: false, ...r.state.assets[a.id], ...pending.get(keyOf(r, a)) };
}

function change(r, a, fields, wait = 0) {
  const key = keyOf(r, a);
  pending.set(key, { ...pending.get(key), ...fields });
  keep(key);
  repaint();
  clearTimeout(change.timer);
  change.timer = setTimeout(flush, wait);
}

let flushing = null;
function flush() { return flushing ??= send().finally(() => { flushing = null; repaint(); paintAlert(); }); }
async function send() {
  clearTimeout(change.timer); clearTimeout(retryTimer);
  const refused = new Set();
  failure = null;
  while (true) {
    const key = [...pending.keys()].find(k => !refused.has(k));
    if (!key) break;
    const sent = pending.get(key), [round, asset] = key.split("|");
    saving = true; repaint();
    try {
      const { state } = await post("/api/save", { round, asset, ...sent });
      const r = rounds.find(x => x.id === round);
      if (r) r.state = state;
      if (pending.get(key) === sent) pending.delete(key);       // changed meanwhile: goes round again with the new value
      keep(key);
      savedAt[key] = new Date();
      retryDelay = 2000;
    } catch (e) {
      failure = { message: e.message, refused: !!e.refused };
      if (e.refused) { refused.add(key); continue; }
      retryTimer = setTimeout(flush, retryDelay);
      retryDelay = Math.min(retryDelay * 2, 30000);
      break;
    } finally { saving = false; }
  }
}

function paintAlert() {
  const box = $("alert");
  box.hidden = !failure || !pending.size;
  if (box.hidden) return;
  box.replaceChildren(...[
    el("strong", {}, `${plural(pending.size, "change")} NOT saved: ${failure.message}.`),
    el("div", { class: "small" }, (storageOk ? "Kept on this device." : "Keep this page open: this browser can't store it.") + (failure.refused ? "" : " Trying again by itself.")),
    el("button", { onclick: () => { retryDelay = 2000; flush(); } }, "Try again now"),
    failure.refused ? [" ", el("button", { onclick: discard }, "Discard")] : []].flat());
}

async function discard() {
  const names = [...pending.keys()].map(k => k.split("|")[1]);
  if (!await ask(`Throw away the unsaved changes on ${names.join(", ")}?`, "Discard")) return;
  for (const key of [...pending.keys()]) { pending.delete(key); keep(key); }
  failure = null; paintAlert(); route();
}

// Round actions wait for the saves before them, so the server never decides on old data.
async function action(url, body) {
  clearTimeout(change.timer);
  while (pending.size) {
    await flush();
    if (failure) return tell(`Not done: some changes aren't saved yet (${failure.message}).`);
  }
  try {
    const { state } = await post(url, body);
    rounds.find(r => r.id === body.round).state = state;
  } catch (e) { await tell(`Not done: ${e.message}.`); await load(); }
  route();
}

function ask(text, yes, cancel = "Cancel") {
  const d = $("ask");
  $("ask-text").textContent = text;
  $("ask-yes").textContent = yes;
  $("ask-no").textContent = cancel || "";
  $("ask-no").hidden = !cancel;
  return new Promise(done => {
    let answer = false;
    $("ask-yes").onclick = () => { answer = true; d.close(); };
    $("ask-no").onclick = () => d.close();
    d.onclose = () => done(answer);
    d.showModal();
  });
}
const tell = text => ask(text, "OK", null);

// ---------------------------------------------------------------- shared bits

function counts(r) {
  const needed = r.assets.filter(a => a.needed), extra = r.assets.filter(a => !a.needed);
  const done = list => list.filter(a => entry(r, a).verdict).length;
  return { of: needed.length, done: done(needed), extra: extra.length, extraDone: done(extra) };
}
function progress(r) {
  const c = counts(r);
  return [el("progress", { max: c.of || 1, value: c.of ? c.done : 1, "aria-label": "decided" }),
    el("div", { class: "dim small" }, `${c.done} of ${c.of} decided` + (c.extra ? ` · ${c.extraDone} of ${c.extra} optional` : ""))];
}
function badge(r) {
  if (r.recorded) return el("span", { class: "badge" }, "Recorded");
  return r.state.finished ? el("span", { class: "badge done" }, "Finished") : null;
}
const picUrl = a => a.picture && (a.picture.large || a.picture.tile);
const thumb = a => picUrl(a) ? el("img", { class: "thumb", loading: "lazy", src: picUrl(a), alt: "" }) : el("div", { class: "thumb" });

// ---------------------------------------------------------------- pages

function roundsPage() {
  document.title = "Evolve art review";
  const open = rounds.filter(r => !r.recorded);
  const all = open.length && open.every(r => r.state.finished);
  show(
    el("h1", {}, "Evolve art review"),
    el("p", { class: "dim" }, all ? "Every round is finished. Tell Claude, and it will record your verdicts."
      : "Pick a round, decide on each asset, then finish the round. Verdicts save as you tap."),
    ...rounds.map(r => el("a", { class: "card", href: roundUrl(r) },
      el("div", { class: "row between" }, el("h3", {}, r.title), badge(r)),
      progress(r), el("div", { class: "dim small" }, `${r.round} · ${r.date}`))),
    rounds.length ? null : el("p", {}, "No review rounds yet. They are made with “assetgen review sheet”."));
}

function roundPage(r) {
  document.title = `${r.title} · art review`;
  const undecided = r.assets.filter(a => !entry(r, a).verdict);
  const next = undecided.find(a => a.needed) || undecided[0];
  const fillable = undecided.filter(a => a.suggestion);
  const finished = r.state.finished;

  async function acceptRest() {
    const odd = fillable.filter(a => a.suggestion.verdict !== "accept");
    const accepts = fillable.length - odd.length;
    const lines = [accepts ? `Accept ${plural(accepts, "asset")}.` : "", ...odd.map(a => `${VERDICTS[a.suggestion.verdict]} ${a.name}${a.suggestion.note ? `: “${entry(r, a).note || a.suggestion.note}”` : ""}.`)];
    if (await ask(`${lines.filter(Boolean).join("\n")}\n\nOnly assets without a verdict are filled in. You can undo this.`, "Fill them in"))
      action("/api/accept-rest", { round: r.id, assets: fillable.map(a => a.id) });
  }
  async function finish() {
    const left = undecided.filter(a => a.needed);
    const text = left.length ? `${plural(left.length, "asset")} still without a verdict: ${left.map(a => a.name).join(", ")}.\n\nFinish anyway? They stay open for a later review.`
      : "Finish this round?\n\nYour verdicts are written down for Claude to record. You can reopen it.";
    if (await ask(text, left.length ? "Finish anyway" : "Finish round")) action("/api/finish", { round: r.id, allowUndecided: left.length > 0 });
  }

  show(
    el("a", { class: "back", href: "#/" }, "‹ All rounds"),
    el("div", { class: "row between" }, el("h1", {}, r.title), badge(r)),
    ...progress(r),
    finished ? el("div", { class: "card" }, el("strong", {}, "This round is finished."),
      el("p", { class: "dim small" }, "Tell Claude when you're done, and it will record these verdicts. Reopen the round to change one."),
      el("button", { class: "wide", onclick: () => action("/api/reopen", { round: r.id }) }, "Reopen round"))
      : el("div", {},
        next ? el("button", { class: "primary wide", onclick: () => go(roundUrl(r, `/a/${next.id}`)) }, undecided.length === r.assets.length ? "Start reviewing" : `Continue: ${next.name}`) : null,
        fillable.length ? el("button", { class: "wide", onclick: acceptRest }, `Accept the rest as suggested (${fillable.length})`) : null,
        r.state.canUndo ? el("button", { class: "wide", onclick: () => action("/api/undo-rest", { round: r.id }) }, "Undo “accept the rest”") : null,
        el("button", { class: undecided.some(a => a.needed) ? "wide" : "wide primary", disabled: undecided.length === r.assets.length, onclick: finish }, "Finish round")),
    r.sheets.length ? el("h2", {}, "All together") : null,
    el("div", { class: "sheets" }, r.sheets.map(g => el("a", { href: roundUrl(r, `/v/${g.id}`) }, el("img", { src: g.views[0].url, alt: "" }), g.title))),
    el("h2", {}, plural(r.assets.length, "asset")),
    ...r.assets.map(a => {
      const e = entry(r, a);
      const about = a.failing.length ? [...new Set(a.failing.map(f => f.title))].join(", ") : (a.needed ? "Changed, take a look" : "Nothing to sign, shown for context");
      return el("a", { class: "item", href: roundUrl(r, `/a/${a.id}`) }, thumb(a),
        el("div", {}, el("div", {}, a.name), el("div", { class: "dim small" }, about),
          e.note ? el("div", { class: "small" }, `“${e.note.length > 90 ? e.note.slice(0, 90) + "…" : e.note}”`) : null),
        el("span", { class: `badge ${e.verdict || ""}` }, VERDICTS[e.verdict] || (a.needed ? (a.suggestion && a.suggestion.verdict !== "accept" ? `${VERDICTS[a.suggestion.verdict]}?` : "Open") : "Optional")));
    }));
}

function compare(a, others) {
  const shown = [a, ...others].filter(x => x.picture && x.picture.large);
  if (shown.length < 2) return null;
  const widest = Math.max(...shown.map(x => Math.max(x.picture.units, x.picture.units * x.picture.h / x.picture.w * 1.5)));
  const pane = (x, cls) => {
    const img = el("img", { src: x.picture.large, alt: "" });
    img.style.width = `${x.picture.units / widest * 100}%`;
    return el("div", { class: `pane ${cls}` }, img);
  };
  return el("div", { class: "compare" }, shown.map((x, i) => el("figure", {}, pane(x, ""), pane(x, "silhouette"),
    el("figcaption", {}, i ? `${x.name}: ${x.overlap}% the same outline` : `${x.name} (this one)`))));
}

function findingCard(a, f, showCompare) {
  return el("section", { class: "card" },
    el("h3", {}, f.title),
    el("p", {}, f.plain),
    f.lookalikes && showCompare ? [compare(a, f.lookalikes), el("p", { class: "dim small" }, "Drawn at the same scale.")] : null,
    f.status === "fail" ? el("p", {}, el("strong", {}, "This rule fails and has no waiver.")) : null,
    f.reason ? el("p", {}, el("span", { class: "dim" }, f.pending ? "Why it was let through: " : "Already approved: "), f.reason) : null,
    f.suggest ? el("p", {}, el("span", { class: "dim" }, "Recommendation: "), f.suggest) : null,
    f.sharedBy > 1 ? el("p", { class: "dim small" }, `${f.sharedBy} assets share this waiver. It is only signed off if you accept all of them; if they differ it stays open.`) : null,
    el("p", { class: "dim small" }, `Rule “${f.lint}”: ${f.raw}`));
}

function assetPage(r, a) {
  document.title = `${a.name} · art review`;
  const at = r.assets.indexOf(a), key = keyOf(r, a), finished = !!r.state.finished;
  const to = i => location.replace(roundUrl(r, `/a/${r.assets[i].id}`));
  let look = "";
  const picture = el("button", { class: "picture", "aria-label": `Zoom in on ${a.name}`, onclick: () => go(roundUrl(r, `/v/${a.id}`)) },
    picUrl(a) ? el("img", { src: picUrl(a), alt: a.name }) : "No picture");
  const looks = [["", "Colour"], ["grey", "Grey"], ...(a.picture && a.picture.large ? [["silhouette", "Silhouette"]] : [])];
  const tabs = el("div", { class: "tabs" }, looks.map(([id, label]) => el("button", { "data-look": id, onclick: () => { look = id; paint(); } }, label)));

  const s = a.suggestion, twin = s && s.verdict !== "accept" && a.failing.find(f => f.lookalikes);
  const useIt = el("button", { class: "wide", onclick: () => { note.value = note.value || s.note || ""; change(r, a, { verdict: s.verdict, note: note.value }); } }, `Use this: ${s ? VERDICTS[s.verdict].toLowerCase() : ""} with that note`);
  const suggestion = s ? el("section", { class: `card suggest ${s.verdict}` },
    el("h3", {}, `Suggested: ${VERDICTS[s.verdict].toLowerCase()}`),
    s.why ? el("p", {}, s.why) : null,
    twin ? [compare(a, twin.lookalikes), el("p", { class: "dim small" }, "Drawn at the same scale.")] : null,
    s.verdict !== "accept" && s.note ? el("p", {}, el("span", { class: "dim" }, "Suggested note: "), `“${s.note}”`) : null,
    s.verdict !== "accept" && !finished ? useIt : null) : null;

  const note = el("textarea", { id: "note", maxLength: maxNote, value: entry(r, a).note, disabled: finished, placeholder: "What should change, or anything else",
    oninput: () => change(r, a, { note: note.value }, 700), onblur: () => { if (pending.has(key)) flush(); } });
  const buttons = Object.entries(VERDICTS).map(([v, label]) => el("button", { class: v, disabled: finished, onclick: () => change(r, a, { verdict: v }) }, label));
  const status = el("div", { class: "status", role: "status" });
  const clear = el("button", { onclick: () => change(r, a, { verdict: null }) }, "Clear verdict");

  function paint() {
    const e = entry(r, a);
    buttons.forEach(b => b.setAttribute("aria-pressed", b.classList.contains(e.verdict)));
    clear.hidden = !e.verdict || finished;
    picture.className = `picture ${look}`;
    for (const t of tabs.children) t.setAttribute("aria-pressed", t.dataset.look === look);
    const waiting = pending.has(key);
    status.className = "status " + (waiting ? (failure && !saving ? "failed" : "") : savedAt[key] || e.verdict ? "saved" : "");
    status.textContent = finished ? "Round finished" : waiting ? (failure && !saving ? "NOT SAVED" : "Saving…") : savedAt[key] || e.verdict || e.note ? "✓ Saved" : "No verdict yet";
  }
  repaint = paint;

  app.className = "asset";
  show(
    el("a", { class: "back", href: roundUrl(r) }, `‹ ${r.title}`),
    el("div", { class: "row between" }, el("h1", {}, a.name), el("span", { class: "dim small" }, `${at + 1} of ${r.assets.length}`)),
    el("div", { class: "dim small" }, a.id),
    picture, tabs,
    el("p", { class: "dim small" }, a.picture && a.picture.large ? "Tap the picture to zoom. The game engine drew it, from the game camera's angle." : "Tap the picture to zoom. This is the review tool's rough picture: ragged edges where parts meet can come from the tool, not the model."),
    a.needed ? null : el("section", { class: "card" }, el("h3", {}, "Shown for context"), el("p", {}, "No rule needs your sign-off here. A verdict is optional.")),
    suggestion,
    a.failing.length ? el("h2", {}, a.failing.length === 1 ? "The rule it breaks" : `The ${a.failing.length} rules it breaks`) : null,
    a.failing.map(f => findingCard(a, f, f !== twin)),
    a.warnings.length ? el("details", {}, el("summary", {}, `${plural(a.warnings.length, "minor warning")}, nothing to sign`),
      a.warnings.map(f => el("p", { class: "small" }, el("strong", {}, `${f.title}. `), f.plain))) : null,
    el("label", { htmlFor: "note" }, "Notes"), note, clear,
    finished ? el("p", { class: "dim" }, "Reopen the round to change this.") : null,
    el("div", { class: "dock" }, el("div", {}, el("div", { class: "verdicts" }, buttons),
      el("div", { class: "row nav" }, el("button", { disabled: at === 0, onclick: () => to(at - 1) }, "‹ Prev"), status,
        at + 1 < r.assets.length ? el("button", { onclick: () => to(at + 1) }, "Next ›") : el("button", { onclick: () => go(roundUrl(r)) }, "Done")))));
  paint();
}

// ---------------------------------------------------------------- the zoom viewer

function viewer(r, id) {
  const group = r.sheets.find(g => g.id === id), a = r.assets.find(x => x.id === id);
  if (!group && !(a && picUrl(a))) return go(roundUrl(r));
  const views = group ? group.views : [{ id: "colour", label: a.name, url: picUrl(a) }];
  document.title = `${group ? group.title : a.name} · art review`;
  const img = el("img", { alt: group ? group.title : a.name, draggable: false });
  const stage = el("div", { class: `stage ${group ? "" : "floor"}` }, img);
  let s = 1, x = 0, y = 0, fit = 1, size = "";

  const draw = () => {
    const W = stage.clientWidth, H = stage.clientHeight, w = img.naturalWidth * s, h = img.naturalHeight * s;
    x = w <= W ? (W - w) / 2 : Math.min(0, Math.max(W - w, x));
    y = h <= H ? (H - h) / 2 : Math.min(0, Math.max(H - h, y));
    img.style.width = `${w}px`;
    img.style.transform = `translate(${x}px, ${y}px)`;
  };
  const zoomTo = (z, cx = stage.clientWidth / 2, cy = stage.clientHeight / 2) => {
    z = Math.min(Math.max(z, fit), Math.max(8, fit * 8));
    x = cx - (cx - x) * z / s; y = cy - (cy - y) * z / s; s = z;
    draw();
  };
  const reset = () => { fit = Math.min(stage.clientWidth / img.naturalWidth, stage.clientHeight / img.naturalHeight); s = fit; draw(); };
  img.onload = () => {                                       // same-size views (grey, squint...) keep the zoom and place
    const now = `${img.naturalWidth}x${img.naturalHeight}`;
    if (now !== size) { size = now; reset(); } else draw();
  };

  const fingers = new Map();
  let lastTap = 0, moved = 0;
  const at = e => { const b = stage.getBoundingClientRect(); return { x: e.clientX - b.left, y: e.clientY - b.top }; };
  const spread = () => { const [p, q] = [...fingers.values()]; return { d: Math.hypot(p.x - q.x, p.y - q.y) || 1, x: (p.x + q.x) / 2, y: (p.y + q.y) / 2 }; };
  stage.onpointerdown = e => { stage.setPointerCapture(e.pointerId); if (!fingers.size) moved = 0; fingers.set(e.pointerId, at(e)); if (fingers.size > 1) moved = 99; };
  stage.onpointermove = e => {
    if (!fingers.has(e.pointerId)) return;
    const from = fingers.get(e.pointerId), to = at(e);
    if (fingers.size === 1) { moved += Math.hypot(to.x - from.x, to.y - from.y); x += to.x - from.x; y += to.y - from.y; fingers.set(e.pointerId, to); draw(); }
    else if (fingers.size === 2) {
      const before = spread(); fingers.set(e.pointerId, to); const after = spread();
      x += after.x - before.x; y += after.y - before.y;
      zoomTo(s * after.d / before.d, after.x, after.y);
    }
  };
  stage.onpointerup = stage.onpointercancel = e => {
    const p = at(e);
    if (!fingers.delete(e.pointerId) || fingers.size || moved > 12 || e.type !== "pointerup") return;
    if (e.timeStamp - lastTap < 320) { lastTap = 0; s > fit * 1.05 ? reset() : zoomTo(fit * 3, p.x, p.y); } else lastTap = e.timeStamp;
  };
  stage.addEventListener("wheel", e => { e.preventDefault(); const p = at(e); zoomTo(s * Math.exp(-e.deltaY / 400), p.x, p.y); }, { passive: false });

  const tabs = el("div", { class: "tabs" }, views.map(v => el("button", { onclick: () => pick(v) }, v.label)));
  function pick(v) { img.src = v.url; views.forEach((o, i) => tabs.children[i].setAttribute("aria-pressed", o === v)); }
  const close = () => location.replace(a ? roundUrl(r, `/a/${a.id}`) : roundUrl(r));
  show(el("div", { class: "viewer" },
    el("div", { class: "top row between" }, el("strong", {}, group ? group.title : a.name), el("button", { onclick: () => cameFrom ? history.back() : close() }, "Close")),
    stage,
    el("div", { class: "bottom" }, views.length > 1 ? tabs : null,
      el("div", { class: "row zoom nav" }, el("button", { "aria-label": "Zoom out", onclick: () => zoomTo(s / 1.6) }, "−"), el("button", { onclick: reset }, "Fit"),
        el("button", { "aria-label": "Zoom in", onclick: () => zoomTo(s * 1.6) }, "+"), el("span", { class: "dim small" }, "Pinch, drag or double-tap")))));
  const cameFrom = lastHash !== null;
  pick(views[0]);
  const watch = new ResizeObserver(() => { if (!stage.isConnected) return watch.disconnect(); if (img.naturalWidth) reset(); });
  watch.observe(stage);
}

// ---------------------------------------------------------------- routing and loading

function route() {
  const hash = location.hash || "#/";
  const [, kind, round, page, id] = hash.split("/").map(decodeURIComponent);
  const r = kind === "r" && rounds.find(x => x.id === round);
  const a = r && page === "a" && r.assets.find(x => x.id === id);
  app.className = "";
  repaint = () => {};
  if (a) assetPage(r, a);
  else if (r && page === "v") viewer(r, id);
  else if (r) roundPage(r);
  else roundsPage();
  if (hash !== lastHash) scrollTo(0, scrolls[hash] && !(a && lastHash && !lastHash.includes("/v/")) ? scrolls[hash] : 0);
  lastHash = hash;
}
addEventListener("scroll", () => { if (lastHash && lastHash === (location.hash || "#/")) scrolls[lastHash] = scrollY; }, { passive: true });
addEventListener("hashchange", () => { if (pending.size) flush(); route(); });

async function load() {
  const res = await fetch("/api/state");
  if (!res.ok) throw new Error((await res.json().catch(() => ({}))).error || res.status);
  const data = await res.json();
  rounds = data.rounds; maxNote = data.maxNote;
}
async function start() {
  history.scrollRestoration = "manual";
  try { await load(); } catch (e) {
    show(el("h1", {}, "Can't load the review"), el("p", {}, `The PC can't be reached or the app isn't running (${e.message}).`), el("button", { class: "primary", onclick: () => location.reload() }, "Try again"));
    return;
  }
  route();
  if (pending.size) flush();
}
addEventListener("online", () => { if (pending.size) flush(); });
document.addEventListener("visibilitychange", async () => {
  if (document.hidden) { if (pending.size) flush(); return; }
  if (!rounds.length) return;
  if (pending.size) await flush();
  if (app.querySelector(".viewer") || document.activeElement?.id === "note") return;       // never redraw under the keyboard or a zoom
  try { await load(); route(); } catch { /* the next save will say so */ }
});
start();
