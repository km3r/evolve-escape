# Audio direction (Biome 1 slice)

Status: Proposed
Owner: audio-designer
Last updated: 2026-11-20

The sound plan for the first playable: what the lab sounds like, which events make a sound, what wins when hundreds of sounds compete, and how 1–4 players share one mix. Values (volumes, priorities, voice caps) live in `game/content/base/presentation/feedback.json`. This doc gives intent and ranges. Music is out of scope for the slice (TBD: music doc after the couch playtest).

## 1. Palette: a lab that is falling apart

Escaped test subjects in a failing research facility. Everything should sound **made, electrical and a bit broken**: no orchestral hits, no fantasy magic.

| Family | Sound | Used for |
|---|---|---|
| Lab machinery | Servo whine, latch clunk, hydraulic hiss, bit-crushed beeps | Doors, implants, Lockdown AI, sentries, UI |
| Alarms | Two-tone siren, klaxon whoop, beep triplets | Wave start, telegraphs, warnings, boss phases |
| Organic | Wet pops, bloops, hiss, crackle | Serums, bio weapons, kills, statuses |
| Energy | Zaps, rising charge, buzz | Shock/tech weapons, reactions, Railgun |
| Glass and ice | Bright triangle chimes, shatter noise | Cryo, Shatter, Brittle |
| Reward chimes | Short major arpeggios (triangle wave) | Level-up, revive, wave clear, buys |

Rules:
- **Danger rises, reward resolves.** Telegraphs sweep upward or repeat (the threat is coming); rewards are short major chords that land.
- **Bit-crush means machine.** The Lockdown AI and anything digital gets the crush grit; the Warden Unit is heavier and analogue (saw + clank).
- **Short.** Gameplay sounds are 15–400 ms; only boss and run moments go to ~1.5 s.

## 2. What each event class sounds like

Every sound answers an **event key**. A key falls back by trimming its last `/segment` (`shot/weapon/new-gun` → `shot`), so new content always gets at least the generic sound, never silence by accident.

| # | Class | Keys | Sound | Notes |
|---|---|---|---|---|
| 2.1 | Weapon fire | `shot/<weaponId>` (22) | By family: firearms = filtered noise crack + click; tech = square zaps and blips; melee = buzz/whoosh; bio = hiss and puffs | Railgun is the loudest shot (aimed, slow, heavy) |
| 2.2 | Hits and kills | `hit`, `hit/heavy`, `kill`, `kill/<enemyId>` | Hit: 30 ms tick. Heavy (hand-aimed, ≥ 20 dmg, same rule as hit-stop): thump. Kill: squelch pop; bloater wet pop, brute thud, drones fizzle | Lowest priority; ducked when busy |
| 2.3 | Elements | `reaction/<id>` (6), `status/<id>` (6), `frozen`, `stunned` | Reactions are the loudest player-caused sounds (shatter = glass, overload = electric boom, combust = whump…). Status *onsets* get a short tick | DoT ticks (`statusTick`) are silent on purpose |
| 2.4 | Player | `dash`, `playerHurt`, `playerOut`, `revive`, `reviveStart`, `aim/hand`, `aim/fallback`, `mechanic/*` | Hurt: harsh square drop. Out: long falling saw. Revive: rising three-note chime | Aim-state clicks are very quiet and rate-limited |
| 2.5 | Enemies and bosses | `telegraph/<enemyId>[/<shape>]`, `impact/<enemyId>`, `bossSpawn/…`, `bossPhase/…`, `bossVulnerable/…`, `kill/<bossId>` | One distinct tell per enemy type; each boss has a tell per telegraph shape (line, circle, arc, fan), a landing thud, a phase alarm and a "shield down" chime | Ordinary attacks land as the player-hurt sound (no impact sound) |
| 2.6 | Run and objectives | `waveStart[/<waveType>]`, `waveEnd`, `runWon`, `runLost`, `levelUp`, `pickup`, `healPickup`, `door/*`, `escape/exit`, `gas/*`, `zone/*`, `target/marked` | Siren at wave start (Escape adds a door clunk, Hold a zone hum), all-clear chime at the end; doors hiss open and clunk shut; Hold zones chime at each quarter | |
| 2.7 | Break and menus | `action/<verb>`, `action/pick/<stat\|mutation/serum\|mutation/implant\|item>`, `fused`, `fed`, `trade/*`, `chargeBuy/*`, `ui/*` | Buy = ka-ching, sell = falling ka-ching, reroll = shuffle, serum = liquid bloop, implant = servo + latch, fusion = the biggest break sound. Menus: navigate tick, confirm up, back down, refused = low buzz | One sound per press: an action's own sound replaces the menu confirm |

Derived events (not raised by the sim) are found by comparing world state between steps: wave start, revive, boss spawn/phase/vulnerable, door/gas/zone/target changes, status onsets and boss impacts.

## 3. Mix priorities

Tiers, highest first. When the voice pool (24) is full, a higher-priority sound steals the lowest-priority voice below it. Each group also has a **group cap** so one class can't fill the mix.

| Tier | Group | Priority | Group cap | Why |
|---|---|---|---|---|
| 1 | `telegraph` | 100 | 6 | Pillar: every attack is readable. Always audible, never ducked |
| 2 | `danger` (player hurt, out, warnings) | 95 | 4 | "I'm being hit" must cut through everything except the tell that caused it |
| 3 | `boss` | 90 | 4 | Phase changes and vulnerable windows are co-op calls |
| 4 | `objective` | 80 | 4 | Wave and objective state |
| 5 | `reaction` | 70 | 4 | Payoff for co-op element combos |
| 6 | `player` (dash, heavy hit, mechanics) | 60 | 4 | Your own actions |
| 7 | `break` | 55 | 4 | Shop; little competes there |
| 8 | `kill` | 40 | 4 | Ducked |
| 9 | `shot` | 30 | 8 | Ducked; pitch jitter ±5% |
| 10 | `status` | 25 | 3 | Ducked |
| 11 | `pickup` | 20 | 2 | |
| 12 | `hit` | 10 | 3 | Ducked; pitch jitter ±8% |
| — | `ui` | — | own 4 voices | Never paused, never stolen by gameplay |

**Ducking:** duckable groups (shots, hits, kills, statuses) play 4 dB quieter when more than 10 voices are busy **or** while a priority ≥ 90 sound (telegraph, player hurt, boss) is playing.

## 4. Voice limits and 1–4 players

| Rule | Value | Why |
|---|---|---|
| Voices | 24 gameplay + 4 UI | A full 4P wave stays under it after caps |
| Per cue, per player | Shots 1, hits 2, kills 2 | One player's SMG can't drown another's Railgun (M1 playtest C8) |
| Min gap per cue | Shots 2 frames, hits 3, statuses 6, objective 10 | Same-frame bursts (an AoE hitting 30 enemies) become one sound |
| Group caps don't scale with player count | — | 4P is busier, not louder: each player's share of the shot voices shrinks |
| Telegraphs don't scale either | 3 per enemy type, 6 total | Four players don't need four copies of the same tell |
| Player hurt | 3 voices, 6-frame gap | The per-player hurt flash says *who*; the sound says *someone* |

| Players | What changes |
|---|---|
| 1 | Everything at its own volume; second wind uses the revive chime |
| 2 | Shots share 8 voices (~4 each at most); revive marker sounds start |
| 3–4 | Shot and hit caps bite: you hear roughly one shot per weapon per player; telegraphs and hurt stay on top |

Shared screen: no stereo panning yet (all mono, centred). See Q-143.

## 5. Sources (placeholder pass)

All slice sounds are **procedural**: each cue in `feedback.json` has a small synth recipe (oscillator or noise, pitch sweep, envelope, optional filter, vibrato, bit-crush, repeats and layers), rendered once at load by `SfxSynth` (engine-free, deterministic). No files, no licences, no GPU jobs. A cue can name a `file` (`res://…`) later and the recipe becomes its fallback. Audition every sound outside the game with `evolve-runner sfx --out <dir>`. Later sources: Q-145.

## 6. Checks

- `SoundCoverage` lists every event key the content can raise (all weapons, enemies, bosses, reactions, statuses, wave types, break actions, sim event types) and flags keys with no sound, keys that should have their own cue, and cues no event reaches (typos). It runs in a unit test (zero tolerance), in the headless self-test and in `validate` (warnings).
- A unit test checks every `SimEventType` has a key, so a new event type can't ship silent.
- The sim hash is the same with sound on or off.

## 7. What to listen for in the couch playtest

1. Can you hear an attack coming before you see it (brute growl, lunger whine, sniper tone, the boss tells)?
2. In a 4P fight, does "I got hit" cut through the gunfire?
3. Do reactions feel like a payoff, and can you tell shatter from overload by ear?
4. Is any sound grating after 30 minutes (SMG, hit ticks, pickup blips)?
5. Do the menu and shop sounds feel responsive, or cluttered with four players browsing at once?

## Review notes

- 2026-12-11 (N1 Issue 5, implementation): boss phase alarms now answer the `cue/boss-phase` sim cue, so the §2.5 keys `bossPhase/<bossId>` are now `cue/boss-phase/<bossId>` (same sounds, same moment). Any sim cue in `registries/cues.json` is a sound key (`<cue ID>`, refined by `/<subject enemy ID>`); `cue/cover-broke` is mapped silent for now. The owner may want to update the §2.5 table.
- 2026-12-25 (Biome 2 polish, implementation): music exists now, so "Music is out of scope" and §3 want an update. Built: Music, Effects and Interface buses with a slider each (Q-146 (a), new Settings page SOUND); per-biome tracks in `presentation/music.json`; the music drops 7 dB while any priority ≥ 90 sound plays (the same rule as the duckable groups), sits 5 dB lower in breaks and 7 dB lower at results. The numbers are first guesses nobody has listened to.
- 2026-12-25 (user: "sound effects were already getting too busy in biome 1"; implementation, for the owner to fold into §2–§4). Measured with the new `evolve-runner sfx --mix` (bots play Biome 1 through the same mix rules):
  - **Before:** 20–25 sounds a second solo, 42–51 with four players. About three quarters were the players' own shots and hit ticks; warnings and hurt sounds were 1–2.
  - **New rule: you hear what you aim.** Hits by weapons that fire themselves are silent (`hit/auto`), and those weapons are 4 dB quieter. Hand-aimed shots, hits and heavy hits stay.
  - **The ear gets used to it.** A sound that keeps repeating from one player sinks by up to 9 dB and plays at most 3 times a second; after 1.5 s of quiet it is back (`repeatDb`, `repeatPlays`, `repeatRecoverFrames`, `repeatGapFrames` on a group). Shots and reactions use it. Slow weapons are never affected.
  - Fewer kills, status onsets, coins, aim clicks, implant pulses and combo chimes at once.
  - **After:** 12–14 a second solo, 23–27 with four players. Warnings, hurt and boss sounds are untouched, so they stand out more.
  - From the 2026-11-24 sound review, never done until now: heavy hit is a low thud ("too poppy and similar to enemy deaths"), Coilgun 4 dB quieter ("too loud"), Cryo Grenade a hollow tube thump ("wrong feel").
  - Nobody has listened to it in the game yet.
- 2026-12-26 (user, after playing the calmer mix: "Lost a little punch but better than before"; implementation, for the owner to fold in). Punch is back as weight, not as more sounds: kills +2 dB with a low knock under them, heavy hits +3 dB and longer, hand-aimed hits +3 dB, and hand-aimed weapons sink 5 dB when they repeat, not 9 (new `repeatDb` on a cue). Measured with `sfx --mix`: the same number of sounds per second in every wave (1P 8–14, 4P 16–27); kills are 5 dB louder in the mix, players' own sounds 4 dB. Not heard by anyone yet.
