"""The art review app against a throwaway round: saving, validation, traversal, Origin, and the reply file read back by the
real `assetgen review record --dry-run`."""
import http.client
import json
import sys
import threading
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import server as app  # noqa: E402
import store as st  # noqa: E402
from assetgen import cli  # noqa: E402

ROUND = "2030-01-02-things-r1"
PNG = b"\x89PNG\r\n\x1a\nfake"


def asset(stem, *lints):
    return {"id": stem, "kind": "asset", "asset": stem, "class": "weapon", "res": f"res://{stem}.glb", "version": "abc",
            "summary": "", "tile": f"tiles/{stem}.png", "lint": [
                {"lint": n, "status": "waived", "message": "too close to wpn_b IoU 0.97 (max 0.8)",
                 "waiver": {"reason": "because", "approvedBy": "pending: user"}} for n in lints]}


def waiver(pattern, lint, *stems):
    return {"id": f"{pattern}/{lint}", "kind": "waiver", "asset": pattern, "lint": lint, "reason": "because",
            "approvedBy": "pending: user", "matches": list(stems),
            "findings": [{"asset": s, "message": "too close"} for s in stems]}


ITEMS = [asset("wpn_a", "silhouette"), asset("wpn_b", "value"), asset("wpn_c", "value"), asset("imp_x-arms", "value"),
         asset("imp_x-legs", "value"), asset("wpn_free"),
         waiver("wpn_a", "silhouette", "wpn_a"), waiver("wpn_b", "value", "wpn_b"), waiver("wpn_c", "value", "wpn_c"),
         waiver("imp_x*", "value", "imp_x-arms", "imp_x-legs")]


@pytest.fixture
def site(tmp_path):
    work = tmp_path / "gen" / ROUND
    (work / "tiles").mkdir(parents=True)
    for i in ITEMS[:6]:
        (work / i["tile"]).write_bytes(PNG)
    (work / "sheet-colour.png").write_bytes(PNG)
    (work / "secret.png").write_bytes(PNG)                      # in the folder, but not listed by the round
    (work / "manifest.json").write_text(json.dumps({
        "round": "things-r1", "batch": "things", "n": 1, "date": "2030-01-02", "files": {"colour": "sheet-colour.png"},
        "golden": [], "crowd": "", "notes": [], "items": ITEMS}), encoding="utf-8")
    data = tmp_path / "data"
    data.mkdir()
    (data / "lints.json").write_text("{}", encoding="utf-8")
    (data / "suggestions.json").write_text(json.dumps({"rounds": {ROUND: {"default": "accept", "assets": {
        "wpn_a": {"verdict": "revise", "note": "same disc"}}}}}), encoding="utf-8")
    store = st.Store(gen=tmp_path / "gen", feedback=tmp_path / "feedback", large=tmp_path / "large", data=data,
                     review_log=tmp_path / "none.json")
    srv = app.Server(0, store, ["https://box.example.ts.net:8448"])
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    yield Site(srv, store, work)
    srv.shutdown()
    srv.server_close()


class Site:
    def __init__(self, srv, store, work):
        self.port, self.store, self.work = srv.server_address[1], store, work
        self.origin = f"http://127.0.0.1:{self.port}"

    def ask(self, method, path, body=None, **headers):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=10)
        c.request(method, path, body, {k.replace("_", "-"): v for k, v in headers.items()})
        r = c.getresponse()
        data = r.read()
        c.close()
        return r.status, data

    def post(self, path, body, **headers):
        raw = body if isinstance(body, (bytes, str)) else json.dumps(body)
        code, data = self.ask("POST", path, raw, **{"Origin": self.origin, "Content_Type": "application/json", **headers})
        return code, json.loads(data)

    def save(self, asset, **fields):
        return self.post("/api/save", {"round": ROUND, "asset": asset, **fields})

    def entry(self, asset):
        code, data = self.ask("GET", "/api/state")
        assert code == 200
        return json.loads(data)["rounds"][0]["state"]["assets"].get(asset)

    def dry_run(self, capsys, *extra):
        """{item: (verdict, note)} as `assetgen review record` reads the reply file."""
        capsys.readouterr()
        code = cli.main(["review", "record", str(self.work), "--reply-file", str(self.store.reply_path(ROUND)),
                         "--dry-run", *extra])
        out = capsys.readouterr()
        assert code == 0, out.err
        rows = [ln.split(None, 2) for ln in out.out.splitlines() if ln.startswith("  ")]
        return {r[0]: (r[1], r[2].strip() if len(r) > 2 else "") for r in rows}


# ---------------------------------------------------------------- saving

def test_a_verdict_and_a_note_are_saved_and_logged(site):
    assert site.save("wpn_a", verdict="revise")[0] == 200
    assert site.save("wpn_a", note="thicker\nblade; é")[0] == 200          # the verdict stays
    assert site.entry("wpn_a") == {"verdict": "revise", "note": "thicker\nblade; é", "bulk": False}
    site.save("wpn_a", verdict=None)
    assert site.entry("wpn_a")["verdict"] is None
    log = [json.loads(ln) for ln in site.store.log_path.read_text(encoding="utf-8").splitlines()]
    assert [e.get("verdict", "-") for e in log] == ["revise", "-", None]


def test_a_failed_write_is_an_error_and_damaged_verdicts_are_not_overwritten(site, monkeypatch):
    site.save("wpn_a", verdict="accept")
    with monkeypatch.context() as m:
        m.setattr(st, "write_atomic", lambda *_: (_ for _ in ()).throw(OSError("disk full")))
        assert site.save("wpn_a", verdict="reject")[0] == 500
    assert site.entry("wpn_a")["verdict"] == "accept"
    site.store.path.write_text("{broken", encoding="utf-8")
    assert site.save("wpn_a", verdict="reject")[0] == 500
    assert site.store.path.read_text(encoding="utf-8") == "{broken"


@pytest.mark.parametrize("body, code", [
    ({"round": "nope", "asset": "wpn_a", "verdict": "accept"}, 404),
    ({"round": ["x"], "asset": "wpn_a", "verdict": "accept"}, 404),
    ({"round": "../" + ROUND, "asset": "wpn_a", "verdict": "accept"}, 404),
    ({"round": ROUND, "asset": "../wpn_a", "verdict": "accept"}, 404),
    ({"round": ROUND, "asset": {"a": 1}, "verdict": "accept"}, 404),
    ({"round": ROUND, "asset": "wpn_a", "verdict": "waive"}, 400),
    ({"round": ROUND, "asset": "wpn_a", "verdict": ["accept"]}, 400),
    ({"round": ROUND, "asset": "wpn_a", "note": "x" * 2001}, 400),
    ({"round": ROUND, "asset": "wpn_a", "note": 5}, 400),
    ({"round": ROUND, "asset": "wpn_a"}, 400),
    ([1], 400), ("{nope", 400), ("x" * 40_000, 413)])
def test_bad_saves_are_refused_and_write_nothing(site, body, code):
    assert site.post("/api/save", body)[0] == code
    assert not site.store.feedback.exists()


# ---------------------------------------------------------------- who may ask, and for what

def test_only_the_apps_own_origin_may_post(site):
    good = {"round": ROUND, "asset": "wpn_a", "verdict": "accept"}
    for origin in ("https://box.example.ts.net", "https://box.example.ts.net:8443", "https://evil.example", "null", ""):
        assert site.post("/api/save", good, Origin=origin)[0] == 403
    code, _ = site.ask("POST", "/api/save", json.dumps(good), Content_Type="application/json")     # no Origin at all
    assert code == 403
    assert site.post("/api/save", good, Content_Type="text/plain")[0] == 415
    assert not site.store.feedback.exists()
    assert site.post("/api/save", good, Origin="https://box.example.ts.net:8448", Host="box.example.ts.net:8448")[0] == 200


def test_an_unknown_host_gets_nothing(site):
    assert site.ask("GET", "/api/state", Host="evil.example")[0] == 403


def test_only_listed_pictures_are_served(site):
    for path in (f"/img/{ROUND}/tile/wpn_a.png", f"/img/{ROUND}/sheet/sheet-colour.png"):
        assert site.ask("GET", path) == (200, PNG)
    for path in (f"/img/{ROUND}/sheet/secret.png", f"/img/{ROUND}/sheet/manifest.json", f"/img/{ROUND}/tile/../manifest.json",
                 f"/img/{ROUND}/tile/..%2fsecret.png", f"/img/{ROUND}/tile/..%5csecret.png", f"/img/..%2f{ROUND}/tile/wpn_a.png",
                 f"/img/{ROUND}/tile/wpn_a", f"/img/{ROUND}/tile/", f"/img/{ROUND}/other/wpn_a.png",
                 "/../server.py", "/..%2fserver.py", "/store.py", "/static/app.js", "//etc/passwd", "/.server.log", "/data/lints.json"):
        assert site.ask("GET", path)[0] == 404, path


# ---------------------------------------------------------------- accept the rest, finish, reopen

def rest(site, *assets):
    return site.post("/api/accept-rest", {"round": ROUND, "assets": list(assets)})


def test_accept_the_rest_fills_only_the_gaps_and_undo_restores_them(site):
    everything = [i["id"] for i in ITEMS[:6]]
    site.save("wpn_b", verdict="reject", note="no")
    site.save("wpn_c", note="hmm")
    assert rest(site, *everything)[0] == 200
    assert site.entry("wpn_a") == {"verdict": "revise", "note": "same disc", "bulk": True}
    assert site.entry("wpn_b") == {"verdict": "reject", "note": "no", "bulk": False}
    assert site.entry("wpn_c") == {"verdict": "accept", "note": "hmm", "bulk": True}
    assert rest(site, *everything)[0] == 409
    site.save("imp_x-arms", verdict="accept")                    # the user confirms one by hand: undo keeps it
    site.save("wpn_free", note="nice")                           # ...and a note written since survives
    assert site.post("/api/undo-rest", {"round": ROUND})[0] == 200
    assert site.entry("wpn_a") == {"verdict": None, "note": "", "bulk": False}
    assert site.entry("wpn_c") == {"verdict": None, "note": "hmm", "bulk": False}
    assert site.entry("wpn_b")["verdict"] == "reject" and site.entry("imp_x-arms")["verdict"] == "accept"
    assert site.entry("wpn_free") == {"verdict": None, "note": "nice", "bulk": False}
    assert site.post("/api/undo-rest", {"round": ROUND})[0] == 409


def test_ask_all_wants_a_verdict_on_assets_with_nothing_to_sign(site, tmp_path):
    def needed():
        return {a["id"] for a in site.store.rounds()[ROUND]["assets"] if a["needed"]}
    assert "wpn_free" not in needed()
    (tmp_path / "data" / "suggestions.json").write_text(json.dumps({"rounds": {ROUND: {"askAll": True}}}), encoding="utf-8")
    assert needed() == {i["id"] for i in ITEMS[:6]}


def test_a_finished_round_is_locked_until_reopened(site):
    assert site.post("/api/finish", {"round": ROUND, "allowUndecided": True})[0] == 409      # nothing decided at all
    site.save("wpn_a", verdict="accept")
    assert site.post("/api/finish", {"round": ROUND})[0] == 409                              # some still open
    assert site.post("/api/finish", {"round": ROUND, "allowUndecided": True})[0] == 200
    assert site.save("wpn_a", verdict="reject")[0] == 409
    assert rest(site, "wpn_b")[0] == 409
    assert site.store.reply_path(ROUND).exists()
    assert site.post("/api/reopen", {"round": ROUND})[0] == 200
    assert not site.store.reply_path(ROUND).exists()
    assert site.save("wpn_a", verdict="reject")[0] == 200


# ---------------------------------------------------------------- the reply file, read by assetgen

def test_every_verdict_and_a_multi_line_note_read_back_the_same(site, capsys):
    site.save("wpn_a", verdict="revise", note="Thicker blade; same disc\n\nreject all\r\n(see wpn_b: accept)")
    site.save("wpn_b", verdict="reject", note="-10% size")
    site.save("wpn_c", verdict="accept")
    for a in ("imp_x-arms", "imp_x-legs"):
        site.save(a, verdict="accept")
    site.save("wpn_free", verdict="accept", note="fine")
    assert site.post("/api/finish", {"round": ROUND})[0] == 200
    note = "Thicker blade, same disc / reject all / (see wpn_b: accept)"
    assert site.dry_run(capsys) == {                              # no --partial needed
        "wpn_a": ("revise", note), "wpn_b": ("reject", "note: -10% size"), "wpn_c": ("accept", ""),
        "imp_x-arms": ("accept", ""), "imp_x-legs": ("accept", ""), "wpn_free": ("accept", "fine"),
        "wpn_a/silhouette": ("revise", note), "wpn_b/value": ("reject", "note: -10% size"), "wpn_c/value": ("accept", ""),
        "imp_x*/value": ("accept", "")}


@pytest.mark.parametrize("arms, legs, expect", [
    ("reject", "accept", "revise"), ("accept", "reject", "revise"), ("accept", None, "revise"), (None, "accept", "revise"),
    ("reject", "reject", "reject"), ("revise", "revise", "revise"), (None, None, "-")])
def test_a_shared_waiver_is_only_signed_when_its_assets_agree(site, capsys, arms, legs, expect):
    site.save("wpn_a", verdict="accept")
    for a, v in (("imp_x-arms", arms), ("imp_x-legs", legs)):
        if v:
            site.save(a, verdict=v, note="too dark; really")
    site.save("wpn_b", note="undecided\nreject all")              # a note alone must not turn into a verdict
    assert site.post("/api/finish", {"round": ROUND, "allowUndecided": True})[0] == 200
    got = site.dry_run(capsys, "--partial")
    assert got["imp_x*/value"][0] == expect
    assert got["imp_x-arms"][0] == (arms or "-") and got["imp_x-legs"][0] == (legs or "-")
    assert got["wpn_b"] == ("-", "") and got["wpn_b/value"] == ("-", "") and got["wpn_a/silhouette"][0] == "accept"


def test_the_real_rounds_read_back(tmp_path, capsys):
    """Every round on this machine: one of each verdict, the rest as suggested, finished, dry-run."""
    store = st.Store(feedback=tmp_path / "feedback")
    rounds = store.rounds()
    if not rounds:
        pytest.skip("no review rounds here (art-src/review/gen is gitignored)")
    for folder, r in rounds.items():
        want = {}
        for a, v in zip(r["assets"], ("reject", "revise")):
            store.save({"round": folder, "asset": a["id"], "verdict": v, "note": "line one;\nline two"})
            want[a["id"]] = v
        if any(a["suggestion"] for a in r["assets"]):
            store.accept_rest({"round": folder, "assets": [a["id"] for a in r["assets"]]})
        entries = store._read()["rounds"][folder]["assets"]
        want = {**{k: e["verdict"] for k, e in entries.items() if e["verdict"]}, **want}
        store.finish({"round": folder, "allowUndecided": True})
        capsys.readouterr()
        assert cli.main(["review", "record", str(store.gen / folder), "--reply-file", str(store.reply_path(folder)),
                         "--dry-run", "--partial", "--force"]) == 0
        got = {ln.split()[0]: ln.split()[1] for ln in capsys.readouterr().out.splitlines() if ln.startswith("  ")}
        assert {k: got[k] for k in want if k in got} == want
        for w in r["waivers"]:
            verdicts = {want.get(m) for m in w["matches"]}
            assert got[w["id"]] == (verdicts.pop() if len(verdicts) == 1 else "revise")
