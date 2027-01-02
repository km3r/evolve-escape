"""The content review page: fingerprints that match the game's, ratings from the page and from the game, and the HTTP part.
Uses the real content, but a temp folder for ratings and sessions."""
import http.client
import json
import shutil
import sys
import threading
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import play_map  # noqa: E402
import ratings as rt  # noqa: E402
import review_server as app  # noqa: E402
from content import Content, StyleMap  # noqa: E402
from pieces import Pieces, content_fingerprint, piece_fingerprint  # noqa: E402

GUN = "weapon/railgun"


@pytest.fixture(scope="module")
def pieces():
    return Pieces()


@pytest.fixture
def store(tmp_path, pieces):
    return rt.Ratings(tmp_path / "ratings", tmp_path / "sessions", lambda: pieces, lambda: "0.1.1+3.abc1234")


def session(store, name, *lines):
    d = store.sessions / name
    d.mkdir(parents=True, exist_ok=True)
    with open(d / "log.jsonl", "a", encoding="utf-8") as f:
        f.writelines((x if isinstance(x, str) else json.dumps(x)) + "\n" for x in lines)


def rate(pieces, answers, slot=0, at=1.5, **context):
    return {"kind": "rate", "utc": "2027-01-02T10:00:00.123Z", "at": at, "run": 1, "slot": slot, "answers": answers,
            "context": {"build": "0.1.1", "content": "AAAABBBBCCCCDDDD", "scenario": "playtest/x", **{"piece:" + p: pieces.prints[p] for p in answers if p in pieces.prints}, **context}}


def shown(store, piece):
    return next(x for g in store.state()["groups"] for x in g["pieces"] if x["id"] == piece)["state"]


def test_piece_fingerprint_is_the_games(tmp_path):
    d = tmp_path / "base" / "weapons"                            # the example and the value of ReviewScenarioTests (C#)
    d.mkdir(parents=True)
    (d / "zap.json").write_text('{"id":"weapon/zap","notes":"a","stats":{"damage":4.50,"range":3},"autoPart":"weapon/zap-arc","tags":["mode:auto"],"display":"Zäp"}', encoding="utf-8")
    (d / "zap-arc.json").write_text('{"id":"weapon/zap-arc","part":true,"stats":{"damage":1}}', encoding="utf-8")
    assert piece_fingerprint(tmp_path, "weapon/zap") == "11D880B9B043E93C"
    assert piece_fingerprint(tmp_path, "style/aimed/hard") is None
    assert piece_fingerprint(tmp_path, "weapon/../../x") is None


def test_content_fingerprint_ignores_line_endings_and_sees_every_file(tmp_path):
    (tmp_path / "base").mkdir()
    (tmp_path / "manifest.json").write_text('{"packs":["base"]}')
    f = tmp_path / "base" / "a.json"
    f.write_bytes(b"{\n}")
    one = content_fingerprint(tmp_path)
    f.write_bytes(b"{\r\n}")
    assert content_fingerprint(tmp_path) == one
    (tmp_path / "base" / "b.json").write_bytes(b"{}")
    assert content_fingerprint(tmp_path) != one


def test_the_map_covers_everything_and_the_document_is_current():
    assert StyleMap(Content()).problems() == []
    assert play_map.main(check=True) == 0


def test_every_piece_has_a_job_numbers_a_picture_and_a_scenario(pieces):
    for g in pieces.groups():
        for x in g["pieces"]:
            assert x["job"] and x["numbers"] and x["play"], x["id"]
            assert x["play"]["minutes"] <= 5
            assert x["picture"] or g["id"] == "style", x["id"]
    assert {g["id"]: len(g["pieces"]) for g in pieces.groups()}["weapon"] == len(pieces.content.of("weapon"))


def test_likely_duplicates_go_both_ways_and_stay_within_a_kind(pieces):
    assert "mutation/vigor-serum" in [a["id"] for a in pieces.alike["item/overflow-valve"]]
    assert "item/overflow-valve" in [a["id"] for a in pieces.alike["mutation/vigor-serum"]]
    for a, others in pieces.alike.items():
        assert all(pieces.content.pieces[o["id"]] == "weapon" for o in others) or pieces.content.pieces[a] != "weapon"


def test_a_page_rating_keeps_version_content_and_piece_and_a_second_tap_corrects_it(store, pieces):
    store.save({"id": GUN, "rating": 2})
    store.save({"id": GUN, "rating": 4})
    [r] = shown(store, GUN)["ratings"]
    assert (r["rating"], r["version"], r["content"], r["piece"], r["changed"]) == (4, "0.1.1+3.abc1234", pieces.fingerprint, pieces.prints[GUN], False)
    store.get_version = lambda: "0.2.0"
    store.cache = None
    store.save({"id": GUN, "rating": "?"})                       # another version: the old rating stays
    assert [x["rating"] for x in shown(store, GUN)["ratings"]] == [None, 4]
    store.save({"id": GUN, "rating": None})
    assert [x["rating"] for x in shown(store, GUN)["ratings"]] == [4]
    assert len((store.folder / "log.jsonl").read_text(encoding="utf-8").splitlines()) == 4


def test_a_rating_from_before_a_change_says_so(store, pieces):
    line = rate(pieces, {GUN: "5"})
    line["context"]["piece:" + GUN] = "0" * 16
    session(store, "a", line)
    assert shown(store, GUN)["ratings"][0]["changed"]


def test_ratings_from_the_game_come_in_once_and_survive_the_session_folder(store, pieces):
    session(store, "2027-01-02_100000", rate(pieces, {GUN: "4", "item/autopilot": "?"}), rate(pieces, {GUN: "1"}, slot=1, tuned="yes"),
            '{"kind":"rate", torn', {"kind": "pulse", "answers": {GUN: "3"}}, rate(pieces, {"weapon/../x": "4", "style/aimed/hard": "3", GUN: "9"}, at=9.0))
    got = shown(store, GUN)["ratings"]
    assert sorted((r["player"], r["rating"], bool(r.get("tuned"))) for r in got) == [(1, 4, False), (2, 1, True)]
    assert all(r["version"] == "0.1.1" and r["by"] == "game" for r in got)
    assert shown(store, "item/autopilot")["ratings"][0]["rating"] is None
    assert shown(store, "style/aimed/hard")["ratings"][0]["rating"] == 3
    shutil.rmtree(store.sessions)
    assert len(shown(store, GUN)["ratings"]) == 2
    session(store, "later", rate(pieces, {GUN: "3"}))
    assert len(shown(store, GUN)["ratings"]) == 3
    store.save({"id": GUN, "rating": 5})                         # the page never replaces what was given in the game
    assert len(shown(store, GUN)["ratings"]) == 4


def test_verdicts_and_notes(store):
    store.save({"id": GUN, "verdict": "fix", "note": "Zu langsam – Ä"})
    s = shown(store, GUN)
    assert (s["verdict"]["verdict"], s["verdict"]["version"], s["note"]) == ("fix", "0.1.1+3.abc1234", "Zu langsam – Ä")
    store.save({"id": GUN, "verdict": None})
    assert shown(store, GUN)["verdict"] is None and shown(store, GUN)["note"]


@pytest.mark.parametrize("bad", [{"id": "weapon/nope", "rating": 3}, {"id": "weapon/arc-saw-bolt", "rating": 3}, {"id": GUN}, {"id": GUN, "rating": 6}, {"id": GUN, "rating": True},
                                 {"id": GUN, "verdict": "love"}, {"id": GUN, "note": 3}, {"id": GUN, "note": "x" * 2001}, {"id": "style/aimed/hard", "verdict": "keep"}, {"rating": 3}])
def test_bad_changes_are_refused_and_change_nothing(store, bad):
    with pytest.raises(rt.Refused):
        store.save(bad)
    assert not store.path.exists()


def test_an_unreadable_ratings_file_is_never_overwritten(store):
    store.folder.mkdir(parents=True)
    store.path.write_text("{broken", encoding="utf-8")
    with pytest.raises(ValueError):
        store.save({"id": GUN, "rating": 3})
    assert store.path.read_text(encoding="utf-8") == "{broken"


def test_measures_show_when_the_file_is_there(tmp_path):
    f = tmp_path / "m.json"
    p = Pieces(measures=f)
    s = rt.Ratings(tmp_path / "r", tmp_path / "s", lambda: p, lambda: "x")
    assert s.state()["measures"] is None
    f.write_text(json.dumps({"version": "0.1.1", "content": "A", "report": "docs/x.md", "pieces": {GUN: {"value": {"hard": 12}, "duplicates": ["weapon/revolver"]}}}), encoding="utf-8")
    state = s.state()
    assert state["measures"]["report"] == "docs/x.md"
    assert next(x for x in state["groups"][0]["pieces"] if x["id"] == GUN)["measured"]["duplicates"] == ["weapon/revolver"]


def test_what_bots_cannot_judge_says_so():
    p = Pieces()
    assert "melee" in p.caution("weapon/bone-saw") and "teammates" not in p.caution("weapon/bone-saw")
    assert "teammates" in p.caution("item/shared-battery")
    assert "teammates" in p.caution("character/medic-specimen")
    assert p.caution(GUN) == ""


def test_the_real_measures_are_for_pieces_that_exist():
    p = Pieces()
    assert set(p.measures()["pieces"]) <= set(p.content.pieces)


def test_over_http(store):
    srv = app.Server(0, store, ["https://box.example.ts.net:8450"], app.Handler)
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    port = srv.server_address[1]

    def ask(method, path, body=None, **headers):
        c = http.client.HTTPConnection("127.0.0.1", port, timeout=20)
        c.request(method, path, json.dumps(body) if body is not None else None, {"Content-Type": "application/json", "Origin": f"http://127.0.0.1:{port}", **headers})
        r = c.getresponse()
        return r.status, r.getheader("Content-Type"), r.read()
    try:
        assert ask("GET", "/")[0] == 200
        assert json.loads(ask("GET", "/api/state")[2])["groups"][0]["id"] == "weapon"
        assert ask("GET", "/img/item/autopilot")[1] == "image/svg+xml"
        for path in ("/img/item/nope", "/img/../content.py", "/img/%2e%2e/content.py", "/ratings.json"):
            assert ask("GET", path)[0] == 404
        status, _, body = ask("POST", "/api/save", {"id": GUN, "rating": 4})
        assert status == 200 and json.loads(body)["state"]["ratings"][0]["rating"] == 4
        assert ask("POST", "/api/save", {"id": GUN, "rating": 4}, Origin="https://evil.example")[0] == 403
        assert ask("POST", "/api/finish", {})[0] == 404
        assert ask("GET", "/", Host="evil.example")[0] == 403
    finally:
        srv.shutdown()


