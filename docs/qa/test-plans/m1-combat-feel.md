# Test plan: M1 Combat feel

Owner: qa-lead · Spec: `docs/plan/issues/m1-combat-feel.md` (Issues 2–23), `docs/plan/first-playable-prd.md`, `docs/design/combat-and-controls.md`, `docs/design/enemies.md`, `docs/design/weapons.md`, `docs/design/interactions.md` (§2, §3, §4.1–4.5, §5.1, §5.5–5.8), `docs/design/difficulty.md`, `docs/design/coop.md`, slice specs in `docs/design/content/{weapons,enemies,mechanics,characters}/` (27, Proposed) · Last updated: 2026-11-04 · Verdict: Not run

**Scope:** solo build; every system also runs with 1–4 slots (bots fill the rest). **Out of scope:** revives, second wind, shop, bosses (a boss-flagged fixture enemy stands in for resist rules), difficulty tiers (Normal only).
**Verify codes:** U = xUnit sim test · H = headless runner (bots, scenario, golden) · V = data validation · S = engine self-test · B = bench · M = manual (console + overlay).
**Numbers:** tests read expected values from data (ADR-0003), not from this plan. Where a spec gives a range, the case checks the data value and the range bound.
**Exit (Ready):** U/H/V/S cases green in CI; no open S1/S2; matrix rows R1, R4, R7, R13, R17 passed by hand; charters C1–C6 run with findings filed.

## Spec gaps found
**Update 2026-11-04:** G01, G03–G13, G16–G20 and G22–G25 are resolved as Proposed rules in their owners' docs (pointers below; affected cases now state the expected result). G14, G15 and G21 are alignment work in the parent session; G26 is a plan-text FYI. No gap needed a user decision. Cases still read numbers from data.

Status after re-reading `interactions.md` (incl. §8 sim tests S-1–S-3 and §9 slice registry) at plan time. Resolved since the specs were written (no action): freeze at `freezeAt` 5 + global re-freeze lockout (§4.4), Shatter condition (§4.4), enemy move-speed pool (§5.1), zone ticks as roots (§3), deployable caps + owner-out + wave end (§5.6), summon/aura/mine heat (§5.6), shield absorb step 8 (§2), boss/elite resist alignment incl. Frosted (§5.8), follow-up applications (chains, spreads) `canReact: false` and ≤ 1 blast per victim per reaction type per 0.5 s (§4.3), interrupt rule (§6), Threat DR on `targeted` attacks only (§6), slot vs instance debuffs (§5.5), fusion of filled elements (§6).

| ID | Gap | Resolution (Proposed, 2026-11-04) | Where | Cases |
|---|---|---|---|---|
| G01 | Reaction priority with 3 statuses | **Resolved:** one reaction per application; lowest data `priority` not on cooldown (Shatter 1, Overload 2, Combust 3, Thermal shock 4, Conduct 5, Frostbite 6); third status stays; reactions checked on application only | `interactions.md` §4.8 | 40, 42, 84 |
| G02 | ~~Combust per-victim cap~~ | Resolved earlier (§4.3). Left: S-1 pass bar in C2 | `interactions.md` §4.3 | 44, C2 |
| G03 | Burn model | **Resolved:** snapshot, `dotFraction` 0.10 (0.08–0.12) × applying hit after step 4; ticks take steps 6 + 8, no crit, no min-1; corrode same model (0.04, assumption) | `interactions.md` §4.6, §2 step 7 | 38, 50, 56 |
| G04 | Stack at cap | **Resolved:** damaging statuses replace the weakest stack if strictly stronger (owner moves); chill/jolt refresh only | `interactions.md` §4.7 | 38, 87 |
| G05 | Vent pending vs dash shed | **Resolved:** vent latches the first tick heat hits 100%; nothing cancels it; starts when warning and dash are both over | `interactions.md` §5.11 | 69, 90 |
| G06 | Always-on cycles | **Resolved:** a continuous cycle (saw revolution, aura pulse) heats only if it hits ≥ 1 enemy; fired cycles always heat | `interactions.md` §5.11 | 67, 91 |
| G07 | Vent −50% move vs dash | **Resolved:** dash ignores the move-speed pool; full distance in a vent | `combat-and-controls.md` Dash; `interactions.md` §5.11 | 90 |
| G08 | Aim-state transition timing | **Resolved:** remaining cooldown rescales by the rate ratio (× 0.45 into by-hand, ÷ 0.45 out); grace ending mid-charge loses the charge and the weapon fires a ready fallback shot | `combat-and-controls.md` Aiming | 13–15, 49 |
| G09 | "Trigger fires" states | **Resolved:** RT + stick = aiming; RT + idle = focus; stick without RT = fallback (dim aim line); release = grace → fallback | `combat-and-controls.md` Aiming | 17 |
| G10 | One slot, two aim sources | **Resolved:** unjoined devices never drive a slot; one device per slot (Deck = one, trackpad mouse belongs to it if no KBM player); last deliberate aim input wins, same frame → mouse; cursor within 0.5 u holds the last direction. TBD tech: Steam Input trackpad | `combat-and-controls.md` Mixed KBM + pads | 16, R4, R10, R13, R20 |
| G11 | Enemy bullets vs i-frames | **Resolved:** pass through, never hit that player afterwards; multi-frame hits checked per active frame | `combat-and-controls.md` Dash | 08, 27 |
| G12 | Contact damage | **Resolved:** per-enemy delay shared across players (30 f, data); player-side contact grace 10 f (contact only) | `combat-and-controls.md` Enemy damage rules | 04, 05, 89 |
| G13 | "On screen" | **Resolved:** centre ≥ 1 u inside the sim camera frame (`onScreenInset`); same test for telegraph start and death-fuse fizzle; shapes may extend past the frame | `combat-and-controls.md` Enemy damage rules | 23, 96 |
| G14 | Home for shared enemy rules | Alignment (parent session, `enemies.md`) | `enemies.md` | 22–31 |
| G15 | Burst grace 12–30 f | Number (parent session, `enemies.md`) | `enemies.md` | 25, 64, C6 |
| G16 | Bone Saw hit rule | **Resolved:** each part hits an enemy at most once per cycle (per saw per revolution); Issue 15 text is stale (plan owner) | `combat-and-controls.md` Weapon hit rules | 53 |
| G17 | Heavy-attack flag | **Resolved:** attack field `heavy`; lint recovery ≥ 30 f; Brute sweep, Lunger lunge, Sniper shot heavy | `combat-and-controls.md` Enemy damage rules | 21 |
| G18 | Wave end mid-effect | **Resolved:** projectiles, deployables, zones, husks, DoTs despawn with no effect; event queue (incl. carry-over) cleared and logged; dash, vent, heat, grace reset; summons despawn | `core-loop.md` What stops at wave end | 79 |
| G19 | Same-tick order | **Resolved:** end of tick: objective → wipe → hard limit; a wave met on the wipe tick succeeds | `core-loop.md` Same-tick order | 80 |
| G20 | Out with 2–4 slots before M5 | **Resolved:** Q-011 without the revive: out until wave end, back at 50%, everyone out = run over, camera frames alive players | `coop.md` Out before revives exist | 06, R7, R9, R13, R16 |
| G21 | Threat DR alignment | Alignment (parent session, `characters.md`); combined clamp now set: `playerDrCap` 0.65, dodge separate | `interactions.md` §5.10 | 66 |
| G22 | Reaction and status numbers | **Resolved** (ranges + proposals; data holds values): Shatter, Combust, Thermal shock, Conduct (works with no jolt chain), Overload, Frostbite (patch ticks are roots, coeff 0, don't react; 2 per player), jolt chain, corrode shred, `slowPerStack` 0.07 | `interactions.md` §4.9, §4.3 | 37, 40–46 |
| G23 | Survive spawn rules | **Resolved:** at the cap spending pauses (one purchase held, rest dropped, no catch-up); husks don't count, rising Sentries do; per-type caps + tokens in enemy data; min distance 8 u + 30 f in-frame marker; elite 4% at ×3 threat; elite HP ×2.25 | `difficulty.md` Spawn rules | 72–74, 93 |
| G24 | Dropping a weapon | **Resolved:** summons despawn, auras stop, placed deployables/zones/DoT persist and credit by owner + weapon ID (never slot index) | `interactions.md` §5.6 | 95 |
| G25 | Dash input during cooldown | **Resolved:** buffered in the last 6 f of cooldown, earlier presses dropped | `combat-and-controls.md` Dash | 10 |
| G26 | Plan text out of date | FYI to the plan owner (Issue 19 vent; also Issue 15 Bone Saw, G16) | `docs/plan/` | 53, 68 |

Also set: combined player damage reduction (`interactions.md` §5.10: armor × Threat DR ≤ 0.65, dodge separate, min 1) → TP-m1-66.

## Functional cases
### A. Combat world, slots (Issues 2, 5: done; regression baseline)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-01 | `arena/cellblock-a`; a broken copy with an obstacle over the boundary, a spawn inside a wall, w < 0 | load good arena; `validate --content <broken>` | world uses arena size/obstacles/spawns; camera wall holds; broken copy lists **every** error (file, field, reason), exit 2 | U, V | |
| TP-m1-02 | test arena with an L-wall; seeded scene 300 enemies + 2,000 projectiles | crawler behind wall chases; run grid vs brute force; bench crowd | reaches player in bounded time, never overlaps an obstacle on any tick; grid hit set == brute force; sim < 0.3 ms/tick | U, B | |
| TP-m1-03 | 4 weapons, different rates | fire 10 s; `give weapon` a 5th; inspect a hit | each weapon's count ±1; 5th fails with a message, state hash unchanged; breakdown, proc log and kill credit name the weapon | U, M | |

### B. Player HP, contact, out (Issue 3)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-04 | god off; seeded; armor + dodge set; regen > 0 | 1 Crawler overlaps 120 f; then god on vs Brute, Bloater, Sniper, acid strip; then idle | contact once per repeat delay, armor/dodge applied, combined DR ≤ 0.65 (§5.10); god = 0 from every source; regen climbs to max, never over | U | |
| TP-m1-05 | 8 Crawlers overlapping | hold 120 f | one contact hit per 10 f (player-side grace), so 12 hits in 120 f; each Crawler's 30 f delay is shared across players; ignored contacts don't consume a delay (G12) | U | |
| TP-m1-06 | solo, god off | reach 0 HP; press A, then Enter | out → run-over screen; restart with a **new seed** without restarting the game; bot runner records "failed" + death frame; replay reproduces the death frame and hash | U, H, M | |
| TP-m1-07 | 1 human + 3 bots | take damage in each slot | greybox HP widget per corner panel updates the same frame; readable at max zoom (screenshot) | M, S | |

### C. Dash, hit vs zone (Issue 4)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-08 | scripted hits at dash frames 0–10 | dash; land one hit per run | frames 1–8 (data) deal 0; frame 9+ deals damage; contact still overlapping after i-frames hits at once (ignored hits don't consume the repeat delay); an enemy bullet overlapping during i-frames passes through, is not destroyed, never hits that player later but can hit another (G11) | U | |
| TP-m1-09 | debug acid strip 1 u wide; standing case | dash across; stand inside 120 f | crossing = exactly 1 entry tick; standing = entry + every 30 f; i-frames never block zones | U | |
| TP-m1-10 | wall ahead; max zoom with bots spread; dash-cooldown stat changed | dash into wall / camera edge; press dash during cooldown; fire during dash | stops at wall/edge, i-frames run full length; cooldown follows stat (base 90 f); a press in the last 6 f of cooldown dashes on the first ready frame, earlier presses dropped (G25); dash distance unchanged by slows; weapons keep firing, aimed keep current aim | U, M | |
| TP-m1-11 | content with a damage source lacking `damageKind` | validate | error names the source | V | |

### D. Aiming states (Issue 6)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-12 | Flare Pistol; deadzone 0.25 | stick 0.24 / 0.26 for 10 s each; per-player deadzone 0.35 | 0.24 = idle → fallback; 0.26 = aiming, 100% shots (±1) toward stick; setting applies per slot only | U | |
| TP-m1-13 | aiming | release stick; flick through centre in < 12 f | full rate in last direction through grace frame 12, fallback from 13 (data); flick drops no shots; on each state change the remaining cooldown rescales × 0.45 / ÷ 0.45 (G08) | U | |
| TP-m1-14 | stick idle, RT held | hold 10 s; release | full rate in last aimed direction for as long as held; release → grace → fallback | U | |
| TP-m1-15 | all 5 aimed weapons; enemies in and out of range | idle 10 s | 45% rate (±1); nearest enemy in range and on screen; shots carry "no unique effects": no mark, charge, pierce, pools, core; **element status still applies**; nothing in range = no fire | U | |
| TP-m1-16 | KBM | move mouse without LMB; hold LMB; release | no LMB = fallback; LMB = aim at cursor ground point, clamped to screen; cursor within 0.5 u of the character keeps the last direction (G10); release → 12 f grace → fallback; M0 input tests still pass | U, M | |
| TP-m1-17 | pad, "trigger fires" on (default off verified first) | stick past deadzone, no RT; RT + stick; release RT | stick without RT = fallback (dim aim line); RT + stick = aiming; RT + idle stick = focus; release RT → grace → fallback (G09) | U | |
| TP-m1-18 | moving dummies; Off/Low/Default/High; Acid/Incinerator data `aimAssist: false` | aim 2° off target | Off raw; Low ±4° half bend; Default ±8° full bend onto target nearest the line; High ±14° + prefers hit targets; only in range + on screen; never on KBM; cones get no assist | U, M | |
| TP-m1-19 | bots; screenshots | bot run with aimed weapons; watch indicator | bots aim at nearest (report % frames aiming); indicator bright in aiming/grace/focus, dim in fallback; owner-color ≈2 u line | H, M | |

### E. Enemies and telegraphs (Issues 7–10)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-20 | behaviour registry; fixture behaviour that breaks its contract | run contract tests | all registered behaviours pass; the fixture fails | U | |
| TP-m1-21 | data: one attack with 20 f wind-up; heavy attacks | validate | 20 f rejected (floor 24); attacks with `heavy: true` and recovery < 30 f rejected (G17) | V | |
| TP-m1-22 | N seeds × 8 enemies × normal and hasted elite | property test | every non-contact attack: telegraph visible ≥ max(24, data) frames before its first damage frame; hasted frames == base | H | |
| TP-m1-23 | enemy just outside the frame; one already winding up when panned off | wait / pan | no new wind-up starts unless the centre is ≥ 1 u inside the sim frame (G13); a running one finishes | U | |
| TP-m1-24 | Lunger | trigger; add a wall mid-line | 36 f line 5 × 0.9 u, direction locked frame 0; dash follows the drawn line exactly (geometry equal), stops at obstacle; 30 f recovery | U, M | |
| TP-m1-25 | Bloater | kill at 3 u; touch it; freeze during fuse; kill 6 at once | 30 f fuse, r 2.5 circle; hits players inside only, never enemies; committed (freeze/knockback don't stop it); husk untargetable, not solid; one burst per grace window | U | |
| TP-m1-26 | Brute | trigger; stand at 241° and at 3.1 u; knock toward wall | 42 f, facing locked at frame 0; 120° r 3 arc hits only inside; 1 u knockback stops at wall/edge; 40 f recovery with no move or attack | U | |
| TP-m1-27 | Guard ×20; pillars | strafe; hide; bench | 30 f glow, line tracks 0–23 then locks 6 f; 3 rounds 6 f apart on the locked line; 8–10 u/s; stop at walls; fade 14 u; fires only on screen + LOS ≤ 10 u; ≤ 3 winding up per player; bullets render 1:1; 20 Guards in bench budget | U, S, B | |
| TP-m1-28 | Sniper drone; wall | break LOS at frame 30; at frame 65; two drones on 1 player | 72 f (60 + 12); LOS break in 0–59 cancels, 30 f re-aim, full restart; in flash fires on locked line into wall; ≥ 1 u inside frame to start; 1 laser per player | U | |
| TP-m1-29 | Sentry spawns from budget | watch spawn and cycle; knockback it | spawns in frame, ≥ 8 u from players, ≥ 3 u from edge; 60 f rise, no attack; 30 f spin-up; turn ≤ 60°/s on every tick; displace immune | U | |
| TP-m1-30 | Shield projector + Brute (elite) + 10 Crawlers; 2nd projector | shoot bubbles; kill projector; pull a target 9 u away 60 f | ≤ 6 bubbled within 5 u, priority elite > max HP > nearest, never self/projector/boss; HP 40% of scaled max (10–80); absorb at step 8 in breakdown; projector death = bubbles gone same tick; leash drop; 300 f re-shield lockout; projectors don't stack | U | |
| TP-m1-31 | Lunger, Brute, Guard, Sniper, Sentry mid-wind-up | freeze; stun; knock 0.6 u; knock 0.3 u; chill | freeze/stun/≥ 0.5 u cancels (6 f fade, no flash, fizzle cue), 30 f re-arm, restart from frame 0; < 0.5 u continues; chill never changes a shown wind-up | U | |

### F. Statuses (Issue 11)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-32 | weapons with `statusStacks`, `statusEvery` 3, coefficient 0, burn DoT | hit; let DoT tick | element status from registry; stacks = data + flat bonus, clamped; every 3rd hit only; coeff 0 applies nothing; DoT ticks never apply or react | U | |
| TP-m1-33 | chill source | stack to `freezeAt` (5, data); keep chilling | freeze for data frames; no move, attack, contact; animation stops (per-instance time); more chill never extends; thaw empties chill; frozen Crawlers don't block players | U, M | |
| TP-m1-34 | 4 Cryo Failure bots on one Crawler | 60 s | after each freeze: lockout max(`refreezeMinFrames`, last freeze); chill held at `freezeAt − 1`; first hit after lockout freezes; uptime ≤ 50% | U, H | |
| TP-m1-35 | normal vs elite; Cryo Failure causer; pool > 100% via fixture | freeze each | elite ×0.5 after pool; Cryo Failure +30%; pool clamps at +100%; "causer" = applier of the crossing stack | U | |
| TP-m1-36 | armored Crawler; corrode from P1 + P2 | stack corrode 5 | one slot, shred per stack × stacks; armor (base + trait) floor 0; overlay shows armor drop | U | |
| TP-m1-37 | 3 enemies in chain range; one frozen neighbour | jolt the first | chain jumps at depth +1, coeff ×0.5, apply jolt but **no Shatter** on the frozen neighbour (`canReact: false`) | U | |
| TP-m1-38 | burn from P1 and P2 (bots) | kill with DoT | per-stack DPS = `dotFraction` × applying hit after step 4 (G03); ticks take armor/vuln at tick time, no crit, no min-1; at 5 stacks a stronger hit replaces the weakest stack and takes ownership (G04); credit to the owner with most damage in the killing tick, ties newest | U | |
| TP-m1-39 | fixture `enemy:boss` | chill to `freezeAt`; stun | never freezes → Frosted (slow ≥ −30%, 90 f, counts as frozen for Shatter, then lockout); no stun (≤ 6 f flinch, timers unchanged) | U | |

### G. Reactions and cascade (Issues 12–13)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-40 | 6 parameterised pairs; P1 applies A, P2 applies B | apply | right reaction; consumes **all** stacks of both; credit + `on-reaction` to P2; "ally applied" bonus sees P1 as stack owner | U | |
| TP-m1-41 | same target; second pair at 29 f and 30 f; a different type at 10 f | apply | same type blocked < 0.5 s (B just adds its status), allowed at the boundary as defined; different type never blocked; cooldown shared across players | U | |
| TP-m1-42 | chill `freezeAt − 1` + jolt; then one more chill; frozen + Shock | apply | 3 + jolt coexist, no reaction; freeze start with jolt held → Shatter; Shatter ends freeze, chill 0, starts lockout; no Shatter during lockout | U | |
| TP-m1-43 | triggering hit known after step 4; armored, shielded target | trigger each reaction | damage = data fraction × hit (step 4) → steps 6–8; triggering player's stats; never crits; shield drains first | U | |
| TP-m1-44 | pack of 20 corroded + burning | Combust | explosion + burn spread at depth +2; spread burn never reacts; each victim takes ≤ 1 Combust blast per 0.5 s; depth 3 and budget hold; no self-trigger | U | |
| TP-m1-45 | shielded pack + projector; elite; boss fixture | Overload a pack member; Overload the projector | stun (elite ×0.5, boss none + burst only); bubble stripped + lockout; Overload on projector collapses all its bubbles; Thermal shock / Conduct checked in 40 | U | |
| TP-m1-46 | Frostbite next to the hostile acid strip | trigger; walk players through | patch slows + corrodes enemies only, never players; soft friendly edge vs hard hostile edge (grayscale screenshot); patch ticks are roots with coeff 0 and never trigger a reaction (G22); 2 patches per player, oldest ends | U, M | |
| TP-m1-47 | scene with > 2,000 follow-ups in 1 tick; > 20,000 pending | step ticks | FIFO carry-over finishes over next ticks; at queue cap depth-3 dropped first, then depth-2, logged; hash identical across 2 runs; proc log shows applier, trigger, credit, depth, carry-over | U, H, M | |
| TP-m1-48 | add-on fixture: test element + reaction row | run fixture wave | new reaction works with data only; golden-hash scenario includes a reaction | U, H | |

### H. Weapons (Issues 14–17)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-49 | Railgun; 7 Crawlers in a line | aimed charge; release mid-charge past grace; fallback | 40 f charge + sight line → beam pierces data N; 3 f hit-stop each (caps); charge lost if grace ends mid-charge, then a ready uncharged fallback shot (G08); fallback instant uncharged 133 f, first enemy, no hit-stop/sight line | U | |
| TP-m1-50 | 2 Flare Pistols (P1, P2) on a Brute; fallback | aimed hits; switch target | burn every hit; mark aimed only, +20–25%, 240 f refresh, 1 target per copy (moves), strongest-only across players, pool ≤ +60%; stays after owner out | U | |
| TP-m1-51 | Cryo Grenade; wall between player and pack | aim over wall; stick 0.25 / 1.0; fallback | 30 f flight ignores walls; lands at aim point 3–9 u; core +1 chill aimed only; friendly marker 30 f; fallback LOS-only, 147 f, no core | U, M | |
| TP-m1-52 | Cattle Prod | enemy at reach + 0.1; enemy enters reach; dash | hits only the chosen target within reach, on frame 3; no whiffs; first strike ≤ 3 f after entry; reach from current position; jolt per hit | U | |
| TP-m1-53 | Bone Saw T1, T3; attack speed max | enemy in band 2 s | each saw hits an enemy at most once per revolution (G16); T3 3 saws; spin ≤ 2.5 rev/s; passes cover; out = saws gone | U | |
| TP-m1-54 | Spore Pod ×2 copies | fire 10 s into a pack | lob to target position at fire time; friendly cloud ticks enemies only (entry + 30 f), one timer per enemy per copy; 4th cloud replaces oldest (3/copy); corrode per tick | U | |
| TP-m1-55 | Acid Sprayer; corridor | spray 90 f; fallback | 6 f pulses, cone and pierce per data, wall cuts cone; pool per 30 f of continuous aimed spray, 3/copy; fallback 13 f thin stream, first enemy, no pools, corrode still | U | |
| TP-m1-56 | Incinerator; 10-enemy pack | sweep | hit set == cone geometry (property), pierce per data, burn per pulse cap 5; fallback narrow jet | U | |
| TP-m1-57 | Attack Drone ×4 + fixture summon source | fight; set owner out (bot) | 1 per copy, leash 4 u, nearest to drone; cap 6 (weapon drones kept, oldest mutation summon refreshed); kills credit owner; live owner stats; out → 300 f grace → dormant | U | |
| TP-m1-58 | Tesla Coil T1; 6 enemies in radius; a wall | pulse 2 s | every 30 f, N nearest (ties by entity ID), never more than N; walls block arcs; jolt per arc; stops at once when owner out | U | |
| TP-m1-59 | Cryo Mine Layer ×2 copies | kite a Crawler line 20 s | lead point, ≥ 1.5 u spacing; 30 f arm (no trigger); 0.8 u trigger by enemies only; 6 f fuse; triggers once; 2 chill; 900 f life; 4/copy and 8/player → oldest detonates in place (root event, credited); owner out → armed + credited; wave end → gone, no burst | U | |
| TP-m1-60 | 12 weapons across 3 loadouts; 50 seeds | bot runs | per-weapon damage and kill credit sum to totals; aimed vs fallback eDPS logged for `/balance-pass`; no exceptions | H | |

### I. Elite traits (Issue 21)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-61 | fixture trait file; seeded | spawn elites; compare other RNG streams | fixture trait works with no code change; one trait per elite; only `EliteTraits` stream draws; invalid rolls reroll (explosive on Bloater, hasted on Sentry); `spawn <enemy> <n> elite <trait>` works | U | |
| TP-m1-62 | armored Crawler, Brute | breakdown; shred fully | +armor per data, reduction = a/(a+15), total ≤ cap; shred takes total to floor 0; plate overlay = current/max | U, M | |
| TP-m1-63 | hasted Lunger, Brute; chill | measure speed; chill 3 | + data % in the move pool; ≤ 0.9 × player base (5.4 u/s), ≥ 0.5 × base; chill subtracts in the pool; wind-ups, cooldowns, lunge speed unchanged | U | |
| TP-m1-64 | explosive Crawler, Brute | kill at range; kill off screen; kill as wave ends | husk; 30 f ring then burst (2.5 / 3.0 u), players only, committed; off-screen death fizzles; wave end during fuse = no burst; credit/XP at death | U | |

### J. Characters (Issues 18–20)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-65 | fixture character (bans a family); broken copy (bad stat ref) | validate; open select; `give` a banned weapon | appears in select with no code change; pad + keyboard navigation; role/rule from data; ban refused with message, state unchanged; broken file errors; bot run per character completes | V, U, H, M | |
| TP-m1-66 | Baseline, Bulwark | inspect stats; take hits in solo | Baseline = registry defaults + SMG; Bulwark armor/Threat/−speed applied; Threat DR order dodge → armor → DR → min 1, clamp 30%, only on `targeted` attacks (Bloater/explosive bursts and zones unreduced, solo too); armor × DR ≤ `playerDrCap` 0.65, dodge separate, min 1 (`interactions.md` §5.10) | U | |
| TP-m1-67 | Overclocked; 1 then 4 weapons; Tesla with 6 targets | fire 5 s each | heat per cycle = `heatPerWeaponSecond` ÷ base rate (same heat/s per weapon); drone shot, aura pulse, pod lob, mine placed count; a saw revolution or coil pulse that hits nothing adds none (G06); ticks, bursts, chains, reactions, extra targets add none; bonus linear to 90%, flat 90–100% | U | |
| TP-m1-68 | heat 79% | fire to 100% fast | warning flash + tick from 80%; vent starts ≥ 30 f after warning (holds at 100%); length ≤ 45 f; all cycles stop (incl. drones, auras); placed mines, clouds, DoTs keep working; −50% move; dash works | U, M | |
| TP-m1-69 | heat 100%, dashing | let dash end; after vent fire hard | vent latched at 100%, starts when the dash ends even if the shed took heat below 100% (G05); after vent heat 20–35%; ≤ 90% for 300 f; 60 f idle → decay; dash sheds per data; heat 0 at wave end, gauge hidden in break | U | |
| TP-m1-70 | Cryo Failure: SMG, Bone Saw, Railgun, Drone, Mine Layer, Cattle Prod | inspect; fire | element-less → `element:cryo` (fill rank 1); native keep theirs; drones and mines of filled weapons carry Cryo; projectile core and shape Cryo (screenshot) | U, M | |
| TP-m1-71 | Cryo Failure; Grenade core; Mine | hit | +1 chill per Cryo application (native and filled), clamped to 5; +30% freeze when its stack crosses; −damage lowers reactions it triggers | U | |

### K. Survive wave (Issue 22)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-72 | Survive data; 1P | run a wave; log spend per second | spend tracks the curve within one enemy's threat cost over the 40–55 s timer; objective timer at top; wave ends at 0 | U, M | |
| TP-m1-73 | `--players 1..4` | run; sample every tick | alive never > 120 / 160 / 200 / 240; budget × 1.0 / 1.6 / 2.1 / 2.6, HP × 1.0–1.3, elite chance × from **run count**, unchanged when a bot is out | H | |
| TP-m1-74 | 4 bots spread at max zoom | 50 seeds | spawns only in spawn zones, ≥ 8 u from every alive player (G23), never in walls or on players; in-frame spawns show the 30 f marker | H | |
| TP-m1-75 | — | `run --seeds 50 --players 1` and `--players 4` | complete, no exceptions; summaries incl. threat spawned over time, deaths, queue peak | H | |

### L. Hit feedback (Issue 23)
| ID | Preconditions | Steps | Expected | Verify | Result |
|---|---|---|---|---|---|
| TP-m1-76 | feedback on vs off | same replay | identical sim hash | H, S | |
| TP-m1-77 | crowd scene; 4 bot Railguns | charged hits into 300 | hit-stop freezes only the hit entity's visuals, 0–3 f, ≤ 1 per entity per 20 f, ≤ 8 frozen at once | S | |
| TP-m1-78 | 4P crowd wave | play / watch | damage numbers merge > 10/s per player; hurt flash; player trauma ≤ 0.3, reduce slider works; every event maps to a cue by ID, greybox fallback for a missing file; telegraph cues audible in a crowded mix | M, S | |

## Edge cases
| ID | Case | Expected | Verify | Result |
|---|---|---|---|---|
| TP-m1-79 | **Wave end mid-effect:** grenade in flight, clouds/pools/Frostbite live, mines armed, husk mid-fuse, follow-ups carried over, DoTs, Overclocked mid-vent, dash mid-i-frames | deployables, zones, husks, projectiles in flight and DoTs gone with no effect; event queue incl. carry-over cleared and logged; summons despawn; dash/vent/grace reset (G18); no events reference despawned entities; no exception; heat 0 | U | |
| TP-m1-80 | **Same tick:** lethal hit on the last player as the timer hits 0 | wave succeeds (objective checked before the wipe, G19); out players return at wave end; same on replay | U | |
| TP-m1-81 | **Pause** during a telegraph, i-frames, grace, vent warning, fuse, reaction carry-over | no frame counter advances; resume continues the exact frame; stick held past deadzone on unpause = aiming, no grace used | U, M | |
| TP-m1-82 | **Death mid-effect (solo):** out while DoTs, mines and a queue carry-over are pending; restart | run-over screen; restart leaks nothing: new run's hash == the same seed from a cold start | U, H | |
| TP-m1-83 | **Freeze during wind-up** for every enemy; freeze during Bloater/explosive fuse; during Sniper flash; during Brute active frames | cancel + 30 f re-arm; fuses continue (committed); flash cancelled; active sweep stops | U | |
| TP-m1-84 | **3 statuses:** enemy with chill 3 + jolt gets burn; with burn + corrode (Combust on cd) gets Cryo | first: **Overload** (chill 3 stays); second: **Thermal shock** (corrode stays) (G01 priority); replay-identical | U | |
| TP-m1-85 | **Explosive elite killed by a reaction** (Shatter, Combust spread at depth 2) in a packed crowd | same 30 f fuse; credit to the reaction trigger; burst outside the cascade (no depth/budget); burst grace limits bursts per player | U | |
| TP-m1-86 | **Shield absorbs a status hit:** a full bubble takes a chill/jolt hit; a 1-damage hit; reaction damage; DoT | statuses and `on-hit` still apply; min-1 never pushes through a full bubble (step 8 after clamp); reaction and DoT drain the bubble; Overload strips it | U | |
| TP-m1-87 | **Stack and pool caps:** 4 players × corrode on one target; 2 Flares + fixture vuln source; Thermal shock on an armored elite with 5 corrode | slot ≤ 5, stronger snapshot replaces the weakest (G04); vulnerability ≤ +60%; armor ≥ 0, damage never above unarmored | U | |
| TP-m1-88 | **Cryo stack clamp:** Cryo Failure Grenade core (1 + 1 + 1) then a Mine (2 + 1) | clamp at 5; one freeze; lockout as normal | U | |
| TP-m1-89 | **Camera wall pin:** 4 bots at max zoom, 200 Crawlers + hasted/explosive elites, one bot hugging the wall | dash along the wall works; Brute knockback stops at wall; Sniper hovers inside frame and is hittable; pinned bot takes ≤ 1 contact hit per 10 f (G12) | H, M | |
| TP-m1-90 | **Dash during vent;** vent warning during a dash; dash at 100% heat | dash in vent has full distance (G07); vent never starts mid-dash; dash at 100% only delays the latched vent to the dash end (G05) | U | |
| TP-m1-91 | **Zero values:** no enemy on screen; attack speed −100%; coefficient 0; `statusEvery` 0; `deployableCap` 0 | autos hold fire (Mine waits; Bone Saw spins but adds no heat, G06); rate clamped; coeff 0 = no status; invalid data rejected by validation | U, V | |
| TP-m1-92 | **Max values:** max attack speed; heat bonus + stat stacking; Hard-style speed mod on a hasted elite | Bone Saw ≤ 2.5 rev/s; cooldown floor holds; enemy speed ≤ 5.4 u/s | U | |
| TP-m1-93 | **Alive cap reached** mid-curve with Bloater husks and rising Sentries | cap holds; husks don't count, rising Sentries do; spending pauses with one purchase held, the rest dropped, no catch-up burst (G23) | H | |
| TP-m1-94 | **Summon/deployable overflow:** 4 Drones + 2 fixture summons + 1 more; 3 Mine Layer copies | cap 6, oldest mutation summon refreshed; deployables ≤ 8/player, oldest detonates | U | |
| TP-m1-95 | **Drop a weapon** with a live drone, mines and clouds | drone despawns at once; mines and clouds persist and credit owner + weapon ID; a weapon given into the freed slot inherits nothing (G24) | U | |
| TP-m1-96 | **Telegraph off-screen boundary:** enemy straddling the frame edge; Brute arc past the edge; camera moving in | centre ≥ 1 u inside starts, otherwise no wind-up; Brute arc may extend past the edge (G13); never a hit from a wind-up that started off screen | U | |
| TP-m1-97 | **Projector killed by reaction while its bubble absorbs the same tick** | bubbles vanish that tick; remaining damage of the queued hits goes to HP; deterministic | U | |
| TP-m1-98 | **Reaction on a dying target:** second element lands on the killing hit | reaction resolves (queued) on the corpse or not, one defined rule; no exception, no double credit | U | |

## Co-op and input matrix (pairwise selection)
R1–R16 = an L16 orthogonal array over 5 factors × 4 levels: every pair of values appears at least once. Devices: "pads" mix Xbox / PlayStation / Switch Pro / generic across rows; Deck = built-in pad through Steam Input (trackpad = mouse). Slots without a human are bots. "Out" with 2–4 slots follows G20 (`coop.md`: out until wave end, back at 50%, all out = run over). R17–R20 are risk-based extras.

| ID | Players | Devices | Device event | Player state | Timing | Expected |
|---|---|---|---|---|---|---|
| R1 | 1 | pad (Xbox) | none | alive | mid-wave, telegraph live | reference run: aim states, dash, HUD, telegraphs per functional cases |
| R2 | 1 | KBM | mouse unplug → replug | out | run over / restart | no crash; Enter restarts; cursor aim works after replug with no re-join |
| R3 | 1 | KBM + an unjoined pad connected | drift 0.2 on the unjoined pad | venting | wave end | unjoined pad never moves or aims P1; vent cut by wave end, heat 0, gauge hidden |
| R4 | 1 | Steam Deck | trackpad click (LMB) + RT together | dashing | pause | pause freezes the i-frame counter, resume finishes it; last deliberate aim input wins, same frame → trackpad cursor (G10), no aim jitter |
| R5 | 2 (Xbox + PS5) | pads | unplug P2 → replug | P1 dashing | wave end | unplug pauses before the wave-end sequence; on replug the order (despawn → pull-in → …) resumes; P2 keeps slot |
| R6 | 2 (P1 KBM + bot) | KBM | none | P1 venting | pause | Esc pauses; vent frames frozen; bot frozen |
| R7 | 2 (KBM + Switch Pro) | mixed | P1 LMB + P2 RT at once | P2 out | mid-wave | inputs stay per slot; out P2's RT does nothing; camera frames P1 only; enemies never target P2 |
| R8 | 2 (Deck + generic pad) | Deck | drift 0.2 on P2 | alive | run over / restart | drift < deadzone never aims (fallback stays) or moves; restart keeps both device bindings |
| R9 | 3 (Xbox, PS, Switch Pro) | pads | drift 0.24 on P3 | P1 out | pause | drift doesn't navigate or close the pause menu; P1 stays out |
| R10 | 3 (P1 KBM + 2 bots) | KBM | P1 holds LMB and RT on an unjoined pad | alive | wave end | unjoined RT ignored; aim state resets cleanly at wave end |
| R11 | 3 (KBM, Xbox, PS) | mixed | none | P2 dashing | run over / restart | restart keeps 3 slots, join order and devices |
| R12 | 3 (Deck + 2 pads) | Deck | unplug P3 mid-wave → replug | P1 venting | mid-wave | whole game pauses incl. vent and telegraphs; no telegraph shortened after resume |
| R13 | 4 (4 brands) | pads | stray unjoined mouse clicked while P1 holds RT | P1 venting | run over / restart | unjoined mouse never takes P1's aim (G10); all-out → run over (G20) |
| R14 | 4 (P1 KBM + 3 bots) | KBM | drift on an unjoined pad | P1 dashing | mid-wave, max zoom | dash stops at the hard wall, i-frames full; drift no effect |
| R15 | 4 (KBM + 3 pads) | mixed | unplug P4 → replug in another USB port | alive | pause | re-binds to P4 (not a new join); pause-menu pause + unplug pause resolve to one pause |
| R16 | 4 (Deck + 3 pads) | Deck | none | P2 out | wave end | P2 stays out, returns at 50% HP at wave end (G20); 4 HUD panels correct |
| R17 | 2 | pads | both pads unplugged, replugged in reverse order | alive | mid-wave | each slot gets its own pad back or a prompt; never silently swapped |
| R18 | 1 | pad | unplug at Lunger wind-up frame 20 | alive | mid-wave | pause; on resume the telegraph continues from frame 20 (full 36 shown) |
| R19 | 1 | pad (PS5, Bluetooth) | battery dies during the Overclocked warning | venting pending | mid-wave | pause; warning frames don't count while paused (≥ 30 f warning seen in play time) |
| R20 | 1 + a pad picked up mid-run | KBM → pad | pad presses A mid-wave | alive | mid-wave | player count locked: no new slot; the unjoined pad never drives P1 (G10) |

## Interaction charters
| Charter | Time box | Focus combos |
|---|---|---|
| **C1 Freeze + Shock** | 60 min | (sim test S-2) Cryo Failure with filled SMG / Bone Saw / Railgun / Drone + Cattle Prod or Tesla; plus a Cryo Failure bot. Lockout really caps freeze uptime ≤ 50%; Shatter ends freeze and starts lockout; jolt chains don't Shatter (`canReact`); 3-status priority (G01: Shatter first); elites ×0.5; boss fixture Frosted + 2 s Shatter cd |
| **C2 Combust loop** | 60 min | 4 bots: 2 Spore Pods + Incinerator + Flare each, 300 packed Crawlers, 60 s (sim test S-1). Pass: no carry-over > 1 tick, ≤ 2 Combusts/s/target, ≤ 1 blast/victim/0.5 s, sim tick in budget; burn snapshot (G03: Thermal share ≤ 35% of damage in Thermal builds); readability of the pack |
| **C3 Overclocked + cones** | 45 min | (sim test S-3: coefficient-weighted hits/s ≤ 2× the SMG at max heat) Incinerator + Acid Sprayer + Tesla + Bone Saw at high heat: heat per cycle not per target; dash hover (shed 5–8%) and the vent latch (G05); Bone Saw idle spins add no heat (G06); vent ≤ 45 f; 300 f lockout; proc flood vs coefficients; drones stop in vent |
| **C4 Shields × armor** | 45 min | 2 projectors + armored elite Brute + Guards vs (a) a Cryo Failure team with no Thermal/Toxic, (b) Flare + Tesla (Overload), (c) Spore (corrode). Step order armor → vuln → clamp → shield; statuses through bubbles; strip + 300 f lockout; projector death mid-volley; TTK stall |
| **C5 4P debuff stacking** | 45 min | 4 bots: 2 Flares (mark), Spore + Acid (corrode), Incinerator + Cryo (Thermal shock) on one armored elite. Shred floor 0; vuln ≤ +60%; strongest-only marks; slot cap, weakest-stack replacement and credit (G04); kill credit to the right player |
| **C6 Explosive crowd at the wall** | 45 min | 4 bots at max zoom, 30% explosive Crawlers + Bloaters, Combust/Conduct mass kills, one bot pinned at the wall. Burst grace (G15); off-screen fizzle; merged rings readable (squint); escape lane always exists; dash clears 3 u |
| C7 Input chaos | 45 min | R4, R10, R13, R17–R20 by hand: unplug/replug storms, drift, LMB + RT, Deck trackpad, Bluetooth sleep |
| C8 Telegraph fairness sweep | 30 min | all 8 enemies (+ hasted elites) in a dense wave: every hit preceded by a readable shape ≥ 24 f; no wind-up from off screen; interrupts read as "broken", never as shortened |

## Automation candidates
| Kind | What | Cases |
|---|---|---|
| **Unit (xUnit)** | damage steps 1–8 incl. shield, Threat DR, armor floor; i-frame window; zone entry + 30 f ticks; aim-state machine (deadzone, grace, focus, fallback rate, no-unique flag, trigger fires); status on hit (stacks, throttle, coeff gate); freeze + lockout; all 6 reactions (parameterised) + cooldown boundary + consume; cascade depth/budget/queue cap; per-weapon rules (12); elite traits; Overclocked heat/vent limits; Cryo Failure fill + stacks; summon/deployable caps; kill credit | 01–73, 79–98 |
| **Property (xUnit over seeds)** | telegraph ≥ 24 f before damage (all enemies, hasted); Sentry turn ≤ 60°/s; cone hit set == geometry; enemy speed within pool bounds; freeze uptime ≤ 50%; vent never during dash, warning ≥ 30 f | 22, 29, 56, 63, 34, 68 |
| **Headless sim (runner)** | `run --seeds 50 --players 1/4` per character and loadout: no exceptions, alive cap, budget curve, queue peak, sim ms/tick budget, deaths; `interactions.md` §8 sim tests **S-1** (Combust loop), **S-2** (freeze lock), **S-3** (cone proc flood) as pass/fail scenarios | 60, 73–75, 89, 93 |
| **Data validation** | every attack has `damageKind`, `form`, `targeted`; wind-up ≥ 24; `heavy: true` recovery ≥ 30 (G17); every tag/element/status/trait ID exists; `statusEvery` ≥ 1, `deployableCap` ≥ 1; no explicit apply-status of a hit's own element; `effect:status` needs a `verb/apply-status`; arena geometry; character refs | 01, 11, 21, 32, 65, 91 |
| **Engine self-test** | loads content, scripted wave with bots and all 8 enemies, enemy bullets render 1:1, hit-stop cap, sound IDs resolve with fallback, telegraph decal on frame 0 | 27, 76–78 |
| **Bot runner** | bots aim (aimed weapons exercised), dash on telegraph (profile), report deaths, eDPS aimed vs fallback | 19, 60, 75 |
| **Golden hash** | one scenario with every reaction, a freeze + lockout, a shield strip, an explosive elite and an Overclocked vent; replay of a death; feedback on/off | 06, 48, 76 |

## Debug tooling needed
Console commands are sim commands (recorded in replays, usable headless). Existing: `help`, `spawn`, `give`, `drop`, `god`, `seed`.
| Tool | Purpose | Cases |
|---|---|---|
| `step <n>` / sim pause + frame advance (+ frame counter on overlay) | frame-exact checks of i-frames, grace, telegraphs, fuses, vent | 08, 13, 22, 68, 81 |
| `spawn <enemy> <n> [elite <trait>] [at x y \| near p<n> <d> \| offscreen]` | placement and off-screen tests | 23, 64, 96 |
| `status <target> <status> <stacks> [owner p<n>]`, `status clear` | set up reactions and caps directly | 40–44, 84, 87 |
| `shield <target> <hp>` | shield ordering without a projector | 86 |
| `heat p<n> <0–100>`, `vent p<n>` | Overclocked edges | 68–69, 90 |
| `character p<n> <id>` (+ runner `--character`) | switch character at restart / in runs | 65–71 |
| `player p<n> hp <v>`, `player p<n> out`, `damage p<n> <amt> hit/zone` | out and damage-kind tests | 04–09, 80, 82 |
| `wave start <id>`, `wave time <s>`, `wave end`, `wave spawns off` | wave-end and budget tests | 72, 79, 93 |
| `camera zoom max`, `bot <slot> spread / hug-wall / idle / aim-nearest / dash-on-telegraph` | wall and bot-profile tests | 10, 89, R14 |
| `input unplug p<n>`, `input replug p<n>`, `input drift p<n> <x> <y>` | simulated device events (PRD story 56), also headless | R2–R20 |
| `aimassist p<n> <level>`, `triggerfires p<n> on/off`, `deadzone p<n> <v>` | aim settings | 12, 17, 18 |
| `spawn dummy <hp> [moving]` | aim bench, eDPS | 18, 60 |
| Overlays: aim state per weapon (state, grace left, cooldown left); input (raw stick, deadzone, device per slot, last device event); telegraph timeline (shown frame vs damage frame); status inspector (stacks by owner, reaction cooldowns, freeze lockout); event queue (depth, processed/tick, carry-over, size); spawn budget (spent vs curve, alive vs cap); breakdown incl. Threat DR and step 8 | see what the sim decided | most |
| Runner: `scenario <file>` (arena, loadout, character, spawns, scripted inputs, asserts); `--report telegraphs` (min shown frames per attack), `--report cascade` (queue peak, carry-over) | property and budget tests headless | 22, 47, C2 |
| Add-on fixtures: `enemy:boss` dummy, test trait, test reaction, family-ban character, test summon source | rules with no slice content | 39, 48, 61, 65, 94 |
| `--screenshot-grayscale` | squint/grayscale checks for statuses and friendly vs hostile edges | 33, 46, 78 |

## Regression additions
Add to `docs/qa/regression.md` when M1 ships:
| ID | Area | Check | Automated? |
|---|---|---|---|
| TP-m1-22 | Telegraphs | every attack shown ≥ 24 f before damage (all enemies, hasted) | yes (property) |
| TP-m1-21 | Data | wind-up floor and damage-kind lint | yes |
| TP-m1-08 | Dash | i-frame window frame-exact | yes |
| TP-m1-09 | Dash | zone entry tick + 30 f ticks | yes |
| TP-m1-12–16 | Aiming | shot counts aiming 100% / fallback 45%, grace, focus, no-unique flag, KBM LMB rule | yes |
| TP-m1-34 | Status | freeze uptime ≤ 50% under lockout | yes |
| TP-m1-40–42 | Reactions | 6 reactions, consume, per-type shared cooldown, Shatter condition | yes |
| TP-m1-47 | Cascade | budget carry-over, queue cap, deterministic | yes |
| TP-m1-86 | Shields | statuses through bubbles, step 8 after clamp | yes |
| TP-m1-68–69 | Overclocked | warning ≥ 30 f, vent ≤ 45 f, never mid-dash, 300 f lockout | yes |
| TP-m1-73 | Survive | alive cap by run count | yes |
| TP-m1-75 | Bots | 50 seeds 1P and 4P, no exceptions | yes |
| TP-m1-76 | Feedback | sim hash identical with feedback on/off | yes |
| TP-m1-48 | Golden | golden scenario with reactions, freeze, strip, explosive, vent | yes |
| R1, R5, R18 | Input | unplug pause mid-wave / at wave end / mid-telegraph | partly (`input unplug`) |
