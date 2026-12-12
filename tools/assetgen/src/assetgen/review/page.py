"""The static review page (review.html) in a round's working folder: the sheets, one card per item with its lint
results and waivers inline, verdict buttons and a note per item. It builds the reply text for
`assetgen review record` (copy it, or save it as reply.txt). Works offline: no server, no external files.
"""

from __future__ import annotations

import html as html_lib
import json

CSS = """
body{font:14px/1.4 system-ui,sans-serif;background:#1d2026;color:#e8e8e8;margin:0;padding:16px 24px}
h1{font-size:20px;margin:0 0 4px} h2{font-size:16px;margin:24px 0 8px;border-bottom:1px solid #444}
.sheets img{max-width:100%;display:block;margin:6px 0 14px;border:1px solid #333}
.sheets details{margin:4px 0}
.card{display:flex;gap:14px;background:#272b33;border-radius:6px;padding:10px;margin:8px 0}
.card img{height:110px;background:#5d6168;border-radius:4px}
.card .body{flex:1;min-width:0}
.id{font-weight:600;font-family:ui-monospace,monospace}
.lint{margin:4px 0;padding-left:18px;font-size:13px}
.fail{color:#ff6b6b}.warn{color:#ffd45e}.waived{color:#7fc8ff}.ok{color:#7be08a}.dim{color:#b9bdc4}
.verdicts label{margin-right:12px;cursor:pointer}
.note{width:100%;box-sizing:border-box;background:#1d2026;color:#eee;border:1px solid #555;padding:4px;margin-top:4px}
textarea{width:100%;height:180px;background:#111;color:#eee;font-family:ui-monospace,monospace}
button{background:#3d6fd6;color:#fff;border:0;border-radius:4px;padding:6px 12px;margin:4px 6px 4px 0;cursor:pointer}
.group{color:#ffb86b;font-size:13px;margin-top:14px}
"""

JS = """
const ITEMS = __ITEMS__;
const ROUND = __ROUND__;
function reply(){
  const lines = [];
  for (const it of ITEMS){
    const v = document.querySelector(`input[name="v-${it.n}"]:checked`);
    if (!v) continue;
    const note = document.getElementById(`note-${it.n}`).value.trim().replace(/[\\n;]/g, ' ');
    lines.push(`${it.id}: ${v.value}` + (note ? ` - ${note}` : ''));
  }
  document.getElementById('reply').value = lines.join('\\n');
  const left = ITEMS.length - lines.length;
  document.getElementById('left').textContent = left ? `${left} item(s) without a verdict` : 'every item has a verdict';
}
function all(v){ for (const it of ITEMS){ const r = document.querySelector(`input[name="v-${it.n}"][value="${v}"]`); if (r) r.checked = true; } reply(); }
function copyReply(){ reply(); navigator.clipboard.writeText(document.getElementById('reply').value); }
function saveReply(){
  reply();
  const blob = new Blob([document.getElementById('reply').value + '\\n'], {type: 'text/plain'});
  const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = 'reply.txt'; a.click();
}
document.addEventListener('change', reply); document.addEventListener('input', reply);
"""


def _e(s) -> str:
    return html_lib.escape(str(s if s is not None else ""))


def _lint_list(rows: list[dict]) -> str:
    if not rows:
        return '<ul class="lint"><li class="ok">every lint passes</li></ul>'
    out = []
    for r in rows:
        w = r.get("waiver")
        extra = (f' <span class="dim">[waiver: {_e(w.get("reason"))} · approved by: {_e(w.get("approvedBy"))}]</span>'
                 if w else "")
        out.append(f'<li class="{_e(r["status"])}">{_e(r["status"])} <b>{_e(r["lint"])}</b>: {_e(r["message"])}{extra}</li>')
    return '<ul class="lint">' + "".join(out) + "</ul>"


def _verdict_inputs(n: int, choices: list[str]) -> str:
    return '<div class="verdicts">' + "".join(
        f'<label><input type="radio" name="v-{n}" value="{c}"> {c}</label>' for c in choices) + "</div>"


def html(manifest: dict, st: dict) -> str:
    m = manifest
    f = m["files"]
    sheets = [("Colour lineup (game camera, one scale)", f["colour"]), ("Silhouettes", f["silhouette"]),
              ("Greyscale", f["grey"]), ("Squint", f["squint"])]
    if "crowd" in f:
        sheets = [("4P max-zoom crowd shot", f["crowd"]), ("Crowd, greyscale", f["crowdGrey"]),
                  ("Crowd, squint", f["crowdSquint"])] + sheets
    parts = [f"<!DOCTYPE html><html><head><meta charset='utf-8'><title>Art review {_e(m['round'])}</title>",
             f"<style>{CSS}</style></head><body>",
             f"<h1>Art review {_e(m['round'])} · {_e(m['date'])}</h1>",
             f"<div class='dim'>batch {_e(m['batch'])} · golden set: {_e(', '.join(m['golden']))} · crowd shot: "
             f"{_e(m['crowd'])}</div>"]
    for note in m.get("notes", []):
        parts.append(f"<div class='warn'>{_e(note)}</div>")
    parts.append("<h2>Sheets</h2><div class='sheets'>")
    for k, (title, name) in enumerate(sheets):
        parts.append(f"<details{' open' if k < 2 else ''}><summary>{_e(title)}</summary>"
                     f"<a href='{_e(name)}'><img src='{_e(name)}' alt='{_e(title)}'></a></details>")
    parts.append("</div>")

    js_items = []
    assets = [i for i in m["items"] if i["kind"] == "asset"]
    waivers = [i for i in m["items"] if i["kind"] == "waiver"]
    n = 0
    if assets:
        parts.append("<h2>Assets</h2>")
        for i in assets:
            parts.append(f"<div class='card'><img src='{_e(i['tile'])}' alt=''><div class='body'>"
                         f"<div><span class='id'>{_e(i['id'])}</span> <span class='dim'>{_e(i['class'])} · "
                         f"{_e(i['path'])} · {_e(i.get('version'))}</span></div>{_lint_list(i['lint'])}"
                         f"{_verdict_inputs(n, ['accept', 'reject', 'revise', 'waive'])}"
                         f"<input class='note' id='note-{n}' placeholder='note (what to change, or why it is fine)'>"
                         "</div></div>")
            js_items.append({"n": n, "id": i["id"]})
            n += 1
    if waivers:
        parts.append(f"<h2>Lint waivers waiting for review ({len(waivers)})</h2>"
                     "<div class='dim'>accept = the exception is approved · reject = the asset (or the data) must be "
                     "fixed; the lint fails it again · revise = stays pending, with your note</div>")
        last_reason = None
        for i in sorted(waivers, key=lambda w: (str(w["reason"]), w["id"])):
            if i["reason"] != last_reason:
                parts.append(f"<div class='group'>{_e(i['reason'])}</div>")
                last_reason = i["reason"]
            tiles = "".join(f"<img src='{_e(t)}' alt=''>" for t in i["tiles"][:4])
            found = "".join(f"<li class='waived'><b>{_e(x['asset'])}</b>: {_e(x['message'])}</li>" for x in i["findings"])
            parts.append(f"<div class='card'>{tiles}<div class='body'><div><span class='id'>{_e(i['id'])}</span> "
                         f"<span class='dim'>{_e(i['approvedBy'])} · {_e(i['date'])}</span></div>"
                         f"<ul class='lint'>{found or '<li class=dim>matches no asset in this batch</li>'}</ul>"
                         f"{_verdict_inputs(n, ['accept', 'reject', 'revise'])}"
                         f"<input class='note' id='note-{n}' placeholder='note'></div></div>")
            js_items.append({"n": n, "id": i["id"]})
            n += 1
    parts.append("<h2>Reply</h2><div><button onclick=\"all('accept')\">Accept all</button>"
                 "<button onclick=\"all('reject')\">Reject all</button>"
                 "<button onclick='copyReply()'>Copy reply</button><button onclick='saveReply()'>Save reply.txt</button>"
                 "<span id='left' class='dim'></span></div>"
                 "<textarea id='reply' placeholder='verdicts appear here; you can also type a reply such as: "
                 "accept all except wpn_bone-saw: blade too thin'></textarea>"
                 f"<div class='dim'>Then: <code>uv run assetgen review record {_e(m['round'])} --reply-file reply.txt</code> "
                 "(or paste the text to the agent). A typed reply works too: <code>accept all except X, Y</code>, "
                 "<code>reject X: note</code>, <code>X: revise - note</code>.</div>")
    js = JS.replace("__ITEMS__", json.dumps(js_items)).replace("__ROUND__", json.dumps(m["round"]))
    parts.append(f"<script>{js}</script></body></html>")
    return "\n".join(parts)
