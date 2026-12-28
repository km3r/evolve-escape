"""Shared shot definitions for the trailer capture (see README.md)."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GAME = ROOT / "game"
DEFAULTS = json.loads((GAME / "content/base/presentation/defaults.json").read_text(encoding="utf-8"))
BENCH = DEFAULTS["bench"]


def build_lines(players=4, weapons=True, implants=True, serums=True, items=True, extra=()):
    """Console lines that give every slot the bench's late-game build (data: presentation/defaults.json "bench")."""
    lines = []
    for p in range(1, players + 1):
        if weapons:
            lines += [f"give weapon {w} {p}" for w in BENCH["builds"][p - 1]]
        if implants:
            lines += [f"give mutation {m} {p}" for m in BENCH["implants"][p - 1]]
        if serums:
            lines += [f"give mutation {m} {p}" for m in BENCH["serums"]]
        if items:
            lines += [f"give item {i} {p}" for i in BENCH["items"]]
    return lines + list(extra)


def ring(enemy, count, at, radius=11.0):
    """`spawn` lines that drop `count` of an enemy in four groups around the arena middle."""
    per = max(1, count // 4)
    spots = [(-radius, radius * 0.55), (radius, -radius * 0.55), (radius, radius * 0.55), (-radius, -radius * 0.55)]
    return [(at + i * 0.4, f"spawn {enemy} {per} {x:g} {y:g}") for i, (x, y) in enumerate(spots)]


GOD = ["god all on"]

TOUGH = ["tune enemyHp 3"]  # live tuning knob: crowds live long enough to read on camera

# Each shot: the run and scene (console lines), when to start keeping footage (`start`, game seconds) and for how long.
SHOTS = {
    "hero": dict(note="the main menu's live close-up fight (menu hidden): opener and end-card backdrop", menu=True,
                 start=1, seconds=24),
    "strains": dict(note="1P break picks: strain set bonuses spelled out on the card", run="run/biome-1", players=1,
                    start=0.5, seconds=6, characters=["character/baseline"],
                    console=GOD + ["give mutation mutation/discharge-coil 1", "run goto 3", "give xp 900 1", "wave win"],
                    ui_keys=["1:wait:3 right wait:2 right"]),
    "hook": dict(note="busy 4P Survive wave, late-game builds", run="run/biome-1", start=4, seconds=14,
                 console=GOD + build_lines() + ["run goto 3"] + TOUGH,
                 console_at=ring("crawler", 48, 0.5) + ring("lunger", 12, 2) + ring("spitter", 8, 4) + ring("crawler", 48, 6)
                 + ring("brute", 4, 8) + ring("crawler", 48, 10) + ring("lunger", 8, 12)),
    "hold": dict(note="4P Hold wave: zones split the team, the shared camera opens up", run="run/biome-1", start=5, seconds=12,
                 console=GOD + build_lines() + ["run goto 5"] + TOUGH,
                 console_at=ring("crawler", 40, 1) + ring("lunger", 8, 4) + ring("crawler", 40, 8) + ring("brute", 4, 11)),
    "solo": dict(note="1P close-up with a late-game build", run="run/biome-1", players=1, start=2, seconds=10,
                 extra=["--camera-size", "11"], characters=["character/baseline"],
                 weapons=["weapon/tesla-coil", "weapon/railgun", "weapon/bone-saw", "weapon/incinerator"],
                 console=GOD + ["run goto 3", "tune enemyHp 2"],
                 console_at=ring("crawler", 32, 0.5, 8) + ring("lunger", 4, 3, 8) + ring("crawler", 32, 6, 8)),
    "shop1": dict(note="1P break, shop tab: browse, then buy", run="run/biome-1", players=1, start=0.5, seconds=10,
                  characters=["character/baseline"],
                  console=GOD + ["give weapon weapon/tesla-coil 1", "give weapon weapon/flare-pistol 1", "give currency 400 1",
                                 "run goto 4", "wave win"],
                  ui_keys=["1:RB wait:1.5 right wait:0.8 right wait:0.8 A wait:1.2 right wait:0.8 A"],
                  preview=[1, 2, 3, 4, 5, 6, 7, 8]),
    "picks1": dict(note="1P break, mutation picks: implants go on the body, serums stack", run="run/biome-1", players=1,
                   start=0.5, seconds=10, characters=["character/baseline"],
                   console=GOD + ["run goto 3", "give xp 900 1", "wave win"],
                   ui_keys=["1:wait:1.5 right wait:0.8 A wait:1.2 A wait:1.2 right wait:0.6 A wait:1.2 A"],
                   preview=[1, 2, 3, 4, 5, 6, 7, 8]),
    "fuse1": dict(note="1P break, build tab: Railgun + Tesla Coil fuse into the Evolved Coilgun", run="run/biome-1", players=1,
                  start=0.5, seconds=10, characters=["character/baseline"],
                  console=GOD + ["give weapon weapon/railgun 1 2", "give weapon weapon/tesla-coil 1 2", "give currency 500 1",
                                 "run goto 3", "wave win"],
                  ui_keys=["1:RB RB wait:1.5 right wait:1 A wait:2 hold:A"],
                  preview=[2, 3, 4, 5, 6, 7, 8, 9]),
    "escape": dict(note="Freight Dock escape: gas and bulkhead doors", run="run/biome-1", start=4, seconds=11,
                   console=GOD + build_lines() + ["run goto 6"] + TOUGH),
    "labs": dict(note="Biome 2 Hold: hatching nodes, sinking floor", run="run/labs", start=4, seconds=11,
                 console=GOD + build_lines() + ["run goto 5"] + TOUGH),
    "warden": dict(note="Warden mini-boss", run="run/biome-1", start=3, seconds=14,
                   console=GOD + ["run goto 4"], console_at=[(9, "boss phase 2")]),
    "lockdown": dict(note="Lockdown AI biome boss", run="run/biome-1", start=3, seconds=16,
                     console=GOD + ["run goto 7"], console_at=[(8, "boss phase 2"), (14, "boss phase 3")]),
    "specimen": dict(note="Biome 2 boss, Specimen Zero", run="run/labs", start=3, seconds=12,
                     console=GOD + ["run goto 7"]),
    "revive": dict(note="4P: two players go down, bots revive them on the marker", run="run/biome-1", start=2, seconds=12,
                   console=["god 1 on", "god 3 on", "charges 4"] + build_lines() + ["run goto 2"],
                   console_at=[(3, "out 2"), (7, "out 4")]),
}
