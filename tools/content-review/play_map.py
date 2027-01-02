"""Write docs/design/play-style-map.md from data/play-styles.json and the content, or check it.

    python tools/content-review/play_map.py            write the generated part of the document
    python tools/content-review/play_map.py --check    exit 1 if a piece is missing or the document is out of date
"""
import sys

from content import REPO, Content, StyleMap

DOC = REPO / "docs" / "design" / "play-style-map.md"
START, END = "<!-- generated: play_map.py -->", "<!-- end generated -->"
WORDS = {"ok": "", "thin": "**thin**", "empty": "**empty**", "crowded": "**crowded**"}


def names(c, pieces):
    return ", ".join(c.name(p).replace('Subject 01 "Baseline"', "Baseline") for p in pieces)


def render(c, m):
    out = ["## The map", "",
           "Number of pieces each part of the ladder **adds** to a style. A style keeps what it had before.", "",
           "| Style | Starts | " + " | ".join(s["name"] for s in m.stages) + " |",
           "|---|---|" + "---|" * len(m.stages)]
    for s in m.styles:
        who = len({x for x, _ in s["starts"]})
        cells = []
        for st in m.stages:
            word = WORDS[s["verdict"][st["id"]][0]]
            cells.append(f"{len(m.cell(s, st['id']))}{' ' + word if word else ''}")
        out.append(f"| {s['name']} | {len(s['starts'])} by {who} character{'s' if who > 1 else ''} | " + " | ".join(cells) + " |")
    out += ["", "## Empty, thin and crowded cells", ""]
    empty = [f"{s['name']}, {st['name']}" for s in m.styles for st in m.stages if s["verdict"][st["id"]][0] == "empty"]
    out += [f"Empty: {'; '.join(empty) if empty else 'none'}.", "", "| Cell | | Does it matter? |", "|---|---|---|"]
    for word in ("empty", "thin", "crowded"):
        for s in m.styles:
            for st in m.stages:
                v = s["verdict"][st["id"]]
                if v[0] == word:
                    out.append(f"| {s['name']}, {st['name']} | {word} | {v[1]} |")
    out += ["", "## Every cell", ""]
    for s in m.styles:
        out += [f"### {s['name']}", "", s["idea"], "", "| | Starts and weapons | Key pieces | Pay-off |", "|---|---|---|---|"]
        for i, st in enumerate(m.stages):
            weapons = names(c, m.cell(s, st["id"], "weapon", "fusion"))
            keys = m.cell(s, st["id"], "item", "serum", "implant")
            if i == 0:
                starts = {}
                for who, w in s["starts"]:
                    starts.setdefault(who, []).append(c.name(w))
                first = "; ".join(f"{names(c, [who])} ({' or '.join(ws)})" for who, ws in starts.items())
                weapons = f"**Starts:** {first}<br>**Weapons:** {weapons}"
            key = []
            for kind, label in (("item", "Items"), ("serum", "Serums"), ("implant", "Implants")):
                got = [p for p in keys if c.pieces[p] == kind]
                if got:
                    key.append((f"**{label}:** " if st["id"] != "hard" else "") + names(c, got))
            out.append(f"| **{st['name']}** | {weapons or 'nothing new'} | {'<br>'.join(key) or 'nothing new'} | {s['payoff'][st['id']]} |")
        out.append("")
    out += ["## Homeless pieces", "", "They fit no single style above. Listed by what they have in common.", "", "| Theme | Pieces | Is that fine? |", "|---|---|---|"]
    out += [f"| {h['theme']} | {names(c, h['pieces'])} | {h['note']} |" for h in m.homeless]
    out += ["", "## Characters", "", "| Character | Styles |", "|---|---|"]
    for who in c.of("character"):
        out.append(f"| {names(c, [who])} | {', '.join(s['name'] for s in m.styles_of(who))} |")
    return "\n".join(out) + "\n"


def main(check):
    c = Content()
    m = StyleMap(c)
    problems = m.problems()
    if not problems:
        text = DOC.read_text(encoding="utf-8")
        head, rest = text.split(START)
        new = f"{head}{START}\n{render(c, m)}{END}{rest.split(END)[1]}"
        if check and new != text:
            problems.append("docs/design/play-style-map.md is out of date: run python tools/content-review/play_map.py")
        elif new != text:
            with open(DOC, "w", encoding="utf-8", newline="\n") as f:
                f.write(new)
    for p in problems:
        print(p)
    print(f"{len(c.pieces)} pieces, {len(m.styles)} styles: {'FAIL' if problems else 'ok'}")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main("--check" in sys.argv[1:]))
