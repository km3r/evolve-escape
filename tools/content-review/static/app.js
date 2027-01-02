"use strict";
// One list per group: #weapon, #fusion … Every change goes to localStorage first and leaves it once the server confirms it.

const $ = id => document.getElementById(id);
const VERDICTS = { keep: "Keep", fix: "Fix", replace: "Replace", cut: "Cut" };
const FILTERS = { all: "All", rate: "Not rated", decide: "No verdict", doubt: "Doubtful" };
let data = null, group = "weapon", filter = "all", jump = null;

function el(tag, props = {}, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) {
    if (v == null || v === false) continue;
    if (k.startsWith("on")) e.addEventListener(k.slice(2), v);
    else if (k === "class") e.className = v;
    else if (k in e) e[k] = v;
    else e.setAttribute(k, v);
  }
  e.append(...kids.flat(2).filter(k => k != null && k !== false && k !== ""));
  return e;
}

// ---------------------------------------------------------------- saving

const PREFIX = "content-review:";
const pending = new Map();                 // piece ID -> {rating?, verdict?, note?}
let failure = null, sending = null, timer = 0, delay = 2000, stored = true;
try {
  for (const k of Object.keys(localStorage)) if (k.startsWith(PREFIX)) pending.set(k.slice(PREFIX.length), JSON.parse(localStorage[k]));
} catch { stored = false; }

function keep(id) {
  try {
    if (pending.has(id)) localStorage[PREFIX + id] = JSON.stringify(pending.get(id));
    else localStorage.removeItem(PREFIX + id);
    stored = true;
  } catch { stored = false; }
}

async function call(url, body) {
  const stop = new AbortController(), t = setTimeout(() => stop.abort(), 15000);
  try {
    const res = await fetch(url, body && { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal: stop.signal });
    const got = await res.json().catch(() => ({}));
    if (!res.ok) throw Object.assign(new Error(got.error || `the server answered ${res.status}`), { refused: res.status < 500 && res.status !== 408 && !!got.error });
    return got;
  } catch (e) {
    if (e.name === "AbortError" || e instanceof TypeError) throw new Error("the PC can't be reached");
    throw e;
  } finally { clearTimeout(t); }
}

function change(x, fields, wait = 0) {
  pending.set(x.id, { ...pending.get(x.id), ...fields });
  keep(x.id);
  if (!("note" in fields)) refresh(x);
  clearTimeout(timer);
  timer = setTimeout(flush, wait);
}

function flush() { return sending ??= send().finally(() => { sending = null; paintAlert(); paintTop(); }); }
async function send() {
  const refused = new Set();
  failure = null;
  while (true) {
    const id = [...pending.keys()].find(k => !refused.has(k));
    if (!id) return;
    const sent = pending.get(id);
    try {
      const { state } = await call("/api/save", { id, ...sent });
      const x = find(id);
      if (x) x.state = state;
      if (pending.get(id) === sent) pending.delete(id);          // changed meanwhile: goes round again
      keep(id);
      delay = 2000;
      if (x && !(document.activeElement?.matches("textarea") && document.activeElement.closest(".card")?.id === id)) refresh(x);   // never under someone typing
    } catch (e) {
      failure = e;
      if (e.refused) { refused.add(id); continue; }
      timer = setTimeout(flush, delay);
      delay = Math.min(delay * 2, 30000);
      return;
    }
  }
}

function paintAlert() {
  const box = $("alert");
  box.hidden = !failure || !pending.size;
  if (box.hidden) return;
  const names = [...pending.keys()].map(id => find(id)?.name ?? id).join(", ");
  box.replaceChildren(el("strong", {}, `Not saved yet: ${names}. ${failure.message}.`),
    el("div", { class: "small" }, stored ? "Kept on this device." : "Keep this page open: this browser can't store it."),
    el("button", { onclick: () => { delay = 2000; flush(); } }, "Try again now"), " ",
    failure.refused && el("button", { onclick: () => { const all = [...pending.keys()]; pending.clear(); all.forEach(keep); failure = null; paintAlert(); paint(); } }, "Discard"));
}

// ---------------------------------------------------------------- what a piece has

const find = id => data?.groups.flatMap(g => g.pieces).find(x => x.id === id);

// The rating the page shows: the one being saved, else the newest.
function rating(x) {
  const p = pending.get(x.id);
  if (p && "rating" in p) return p.rating === null ? undefined : { rating: p.rating === "?" ? null : p.rating, by: "page", version: data.version };
  return x.state.ratings[0];
}
const verdict = x => "verdict" in (pending.get(x.id) ?? {}) ? pending.get(x.id).verdict : x.state.verdict?.verdict ?? null;
const note = x => pending.get(x.id)?.note ?? x.state.note;

const doubtful = x => { const r = rating(x); return !!r && (r.rating === null || r.rating <= 2) || x.alike.length > 0 || (x.measured?.duplicates ?? []).length > 0; };
const SHOW = { all: () => true, rate: x => !rating(x), decide: x => x.verdict && !verdict(x), doubt: doubtful };

// ---------------------------------------------------------------- painting

function paintTop() {
  if (!data) return;
  $("groups").replaceChildren(...data.groups.map(g => {
    const done = g.pieces.filter(x => x.verdict ? verdict(x) : rating(x)).length;
    return el("button", { "aria-pressed": String(g.id === group), onclick: () => { location.hash = g.id; } }, `${g.name} ${done}/${g.pieces.length}`);
  }));
  const now = data.groups.find(g => g.id === group);
  $("filters").replaceChildren(...Object.entries(FILTERS).filter(([f]) => f !== "decide" || now.pieces[0].verdict).map(([f, name]) =>
    el("button", { "aria-pressed": String(f === filter), onclick: () => { filter = f; paint(); } }, `${name} ${now.pieces.filter(SHOW[f]).length}`)));
}

function when(iso) {
  const d = new Date(iso);
  return isNaN(d) ? "" : d.toLocaleDateString(undefined, { day: "numeric", month: "short" });
}
const shown = r => r.rating === null ? "couldn't tell" : `${r.rating} of 5`;
const given = r => [shown(r), r.player ? `player ${r.player}, in the game` : "on this page", when(r.at), `version ${r.version}`, r.tuned && "with tuned numbers", r.changed && "before the piece changed"].filter(Boolean).join(" · ");

function measured(x) {
  const m = x.measured;
  if (!m) return el("p", { class: "dim" }, data.measures ? "Not measured." : "Measured value: not available yet.");
  const steps = { hard: "Easy to Hard", a1: "Ascension 1–2", a3: "Ascension 3+" };
  const wins = x.id.startsWith("character/"), number = v => (wins || v <= 0 ? "" : "+") + String(v).replace("-", "−") + "%";
  return el("div", {}, el("p", {}, "Measured with bots: " + Object.entries(steps).filter(([k]) => m.value?.[k] != null).map(([k, n]) => `${n} ${number(m.value[k])}`).join(" · ")),
    m.note && el("p", { class: "small dim" }, m.note, wins ? "" : " A value smaller than its ± is no clear effect."),
    x.caution && el("p", { class: "small warn" }, x.caution));
}

function alike(x) {
  const ids = new Set(x.alike.map(a => a.id)), more = (x.measured?.duplicates ?? []).filter(id => !ids.has(id) && find(id));
  if (!x.alike.length && !more.length) return null;
  return el("div", { class: "block" }, el("div", { class: "dim small" }, "Might do the same job"),
    x.alike.map(a => el("div", {}, el("button", { class: "link", onclick: () => goTo(a.id) }, a.name),
      el("div", { class: "small dim" }, `Both: ${a.same.join(", ")}.`, a.differs.length ? ` Only ${a.name}: ${a.differs.join(", ")}.` : ""))),
    more.map(id => el("div", {}, el("button", { class: "link", onclick: () => goTo(id) }, find(id).name), el("div", { class: "small dim" }, "Measured alike in bot runs."))));
}

function card(x) {
  const r = rating(x), v = verdict(x), rs = x.state.ratings;
  const pick = value => change(x, { rating: r && (r.rating ?? "?") === value && r.by === "page" && r.version === data.version && !r.changed ? null : value });   // the same tap again takes it back
  return el("article", { class: "card", id: x.id },
    el("div", { class: "top" },
      x.picture && el("img", { class: x.glyph ? "pic glyph" : "pic", src: x.picture, alt: "", loading: "lazy" }),
      el("div", {}, el("h2", {}, x.name), v && el("span", { class: `badge ${v}` }, VERDICTS[v]), el("p", {}, x.job))),
    x.text && el("p", { class: "small dim" }, `In the game: ${x.text}`),
    el("dl", {}, x.numbers.map(([k, val]) => [el("dt", {}, k), el("dd", {}, val)]), x.styles.length ? [el("dt", {}, "Styles"), el("dd", {}, x.styles.join(", "))] : []),
    x.verdict && measured(x),
    alike(x),
    x.play && el("div", { class: "block" }, el("span", { class: "dim" }, "Play it: "), `Scenarios › ${x.play.group} › ${x.play.title}, wave ${x.play.wave} (${x.play.minutes} min)`),
    el("div", { class: "ask" }, el("strong", {}, "How does it feel?"), el("span", { class: "small dim" }, "1 bad · 5 great")),
    el("div", { class: "choice", role: "group", "aria-label": `Feel of ${x.name}` }, [1, 2, 3, 4, 5, "?"].map(n =>
      el("button", { "aria-pressed": String(!!r && (r.rating ?? "?") === n), "aria-label": n === "?" ? "Couldn't tell" : `${n} of 5`, onclick: () => pick(n) }, String(n)))),
    rs.length > 0 && el("p", { class: rs[0].changed ? "small warn" : "small dim" }, given(rs[0])),
    rs.length > 1 && el("details", {}, el("summary", {}, `${rs.length - 1} earlier`), el("ul", { class: "past" }, rs.slice(1).map(y => el("li", {}, given(y))))),
    x.verdict && [el("div", { class: "ask" }, el("strong", {}, "Verdict")),
      el("div", { class: "choice", role: "group", "aria-label": `Verdict on ${x.name}` }, Object.entries(VERDICTS).map(([k, name]) =>
        el("button", { class: k, "aria-pressed": String(v === k), onclick: () => change(x, { verdict: v === k ? null : k }) }, name))),
      x.state.verdict?.changed && el("p", { class: "small warn" }, `Given for version ${x.state.verdict.version}, before the piece changed`)],
    el("textarea", { rows: 1, maxLength: data.maxNote, value: note(x), placeholder: v === "fix" ? "What is wrong with it?" : v ? "Why?" : "Note", "aria-label": `Note on ${x.name}`,
      oninput: e => change(x, { note: e.target.value }, 900), onblur: () => flush() }));
}

function refresh(x) {
  const old = document.getElementById(x.id);
  if (old) old.replaceWith(card(x));
  paintTop();
}

function paint() {
  paintTop();
  const words = $("search").value.trim().toLowerCase();
  const list = data.groups.find(g => g.id === group).pieces.filter(x => SHOW[filter](x) && (!words || `${x.name} ${x.job} ${x.styles.join(" ")}`.toLowerCase().includes(words)));
  $("app").replaceChildren(
    el("p", { class: "small dim" }, `Numbers and ratings on this page are for version ${data.version}, content ${data.content.slice(0, 8)}. Ratings you give in the game show up here with the version you played.`),
    list.length ? el("div", { id: "cards" }, list.map(card)) : el("p", {}, filter === "all" ? "Nothing matches." : "None left in this list."));
  if (jump) {
    const c = document.getElementById(jump);
    jump = null;
    if (c) { c.scrollIntoView(); c.classList.add("flash"); return; }
  }
}

function goTo(id) {
  const g = data.groups.find(g => g.pieces.some(x => x.id === id));
  jump = id; filter = "all"; $("search").value = "";
  if (g.id === group) paint(); else location.hash = g.id;
}

function route() {
  const id = location.hash.slice(1);
  if (data.groups.some(g => g.id === id)) group = id;
  if (!jump) scrollTo(0, 0);
  paint();
}

async function load() {
  try {
    data = await call("/api/state");
    route();
    if (pending.size) flush();
  } catch (e) {
    $("app").replaceChildren(el("p", {}, `Could not load: ${e.message}.`), el("button", { onclick: load }, "Try again"));
  }
}

addEventListener("hashchange", route);
$("search").addEventListener("input", paint);
// Back from the game or another app: show ratings given meanwhile, unless something is being typed or saved.
async function reload() {
  if (document.hidden || !data || pending.size || document.activeElement?.matches("textarea, input")) return;
  const y = scrollY;
  try { data = await call("/api/state"); paint(); scrollTo(0, y); } catch { /* the next save says so */ }
}
document.addEventListener("visibilitychange", reload);
addEventListener("focus", reload);              // the game ran in a window over this one
load();
