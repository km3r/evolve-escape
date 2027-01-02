# Play-style map

Status: Draft
Owner: systems-designer
Last updated: 2027-01-01

Which play styles the game offers on each part of the ladder, and where pieces are missing or pile up (0.2 Issue 10). Built from the content data. It says what *exists*, not what is *good*: that is for the verdicts (Issues 12 to 14), and the map is updated after them (Issue 18).

## Result
1. **No cell is empty, and every style has at least three starts.** Whether two of them are good is for the verdicts.
2. **Automatic weapons run out of support at Ascension 1.** They are more than half of the base weapons, yet only two of the 66 serums and implants name them, and no character rewards them.
3. **Nothing you hold heals a teammate.** Healing comes from characters, items and implants. Team support has one base weapon, the Flare Pistol.
4. **Shock has no character of its own;** Thermal, Cryo and Toxic each have one.
5. **Dashing is almost a style:** ten pieces, but only Bulwark's rule uses the dash and no weapon does.
6. **One item can't be had at all:** the Targeting Chip is a test piece with a price of 0.

Points 2 and 3 look like the most useful places for a new piece in Issue 18.

## How to read it
- **Starts** are a character with one of its starting weapons. Baseline can start with any base weapon and is named only where a style has few others.
- **A piece can be in several styles.** Weapons and fusions join by their tags; items, serums, implants and starts were placed by hand from what they do.
- **Two-way fusions** (automatic, and better when aimed) count as both aimed and automatic.
- **Thin** and **crowded** are judgements, not fixed limits.
- Ascension 1 opens serums and Ascension 2 implants, so that column is only complete on Ascension 2.

<!-- generated: play_map.py -->
## The map

Number of pieces each part of the ladder **adds** to a style. A style keeps what it had before.

| Style | Starts | Easy to Hard | Ascension 1 and 2 | Ascension 3 and up |
|---|---|---|---|---|
| Aimed | 6 by 4 characters | 19 **crowded** | 9 | 13 **crowded** |
| Automatic | 6 by 5 characters | 18 **crowded** | 2 **thin** | 17 **crowded** |
| Close-up | 6 by 4 characters | 13 | 4 **thin** | 9 **crowded** |
| Drones and devices | 3 by 2 characters | 6 **thin** | 8 | 7 |
| Thermal (burn) | 5 by 4 characters | 7 | 8 | 6 |
| Cryo (chill and freeze) | 3 by 2 characters | 5 **thin** | 8 | 5 |
| Shock (jolt and chains) | 3 by 3 characters | 5 **thin** | 9 | 6 |
| Toxic (corrode) | 4 by 3 characters | 9 | 9 | 8 **crowded** |
| Healer | 4 by 2 characters | 6 | 7 | 2 **thin** |
| Tank | 4 by 3 characters | 10 | 10 **crowded** | 3 **thin** |
| Team support | 4 by 3 characters | 4 **thin** | 7 | 2 **thin** |

## Empty, thin and crowded cells

Empty: none.

| Cell | | Does it matter? |
|---|---|---|
| Automatic, Ascension 1 and 2 | thin | Matters most on this map: of 66 serums and implants only these two name automatic weapons, and bots' automatic builds already trail aimed ones (by 15 points on Hard, 26 on Ascension 5). |
| Close-up, Ascension 1 and 2 | thin | Matters a little: Hypertrophy is the only melee serum, so on Ascension 1, before implants, a close-up build gains one card. |
| Drones and devices, Easy to Hard | thin | Doesn't matter while drones stay a helper (Q-243): Swarm Host is the one character built on them, and two items are enough to support a slot or two. |
| Cryo (chill and freeze), Easy to Hard | thin | Matters a little: three weapons, and no item that rewards chill or freeze itself, so without Cryo Failure the style is slow rather than strong. |
| Shock (jolt and chains), Easy to Hard | thin | Matters: it is the only element without a character of its own. Overclocked leans Volt but starts with fire or plain bullets, and nothing in its rule mentions Shock. |
| Healer, Ascension 3 and up | thin | Matters in co-op: no weapon or fusion heals a teammate, so a healer's weapons never feel like a healer's. The clearest gap for a new fusion. |
| Tank, Ascension 3 and up | thin | Doesn't matter: the melee fusions all give 2 armor and some healing, so a tank isn't short of weapons. |
| Team support, Easy to Hard | thin | Matters in co-op: the Flare Pistol is the only weapon that helps a teammate on purpose, and alone these pieces do little. |
| Team support, Ascension 3 and up | thin | Matters a little: both fusions come from the Flare Pistol, so a team has one way into support. |
| Aimed, Easy to Hard | crowded | Doesn't matter much: ten weapons spread over every range, but most of the crit items only add damage and compete for the same money. |
| Aimed, Ascension 3 and up | crowded | Matters a little: 13 fusions are aimed by hand at least half the time, and only two help a healer, so the next fusion should not be an aimed one. |
| Automatic, Easy to Hard | crowded | Matters: 14 of 24 weapons are automatic, yet no character's rule rewards them and Sightline's punishes them, so the style has starts but no champion. |
| Automatic, Ascension 3 and up | crowded | Doesn't matter: the fusions cover different ranges and elements. |
| Close-up, Ascension 3 and up | crowded | Doesn't matter: each of the nine has its own shape of attack, though Whaler and Trapline are close-up only by family and reach 9 to 12 units. |
| Toxic (corrode), Ascension 3 and up | crowded | Matters a little: Toxic has more fusions than any other element, and five of the eight are automatic weapons that do much the same: spread Corrode while you move. |
| Tank, Ascension 1 and 2 | crowded | Doesn't matter: the torso slot holds seven of these eight implants and you can wear only one, so each tank picks a flavour. |

## Every cell

### Aimed

The right stick does the work. Hand shots get an extra effect that the plain shot doesn't.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Sightline (Railgun or Revolver); Overclocked (Flare Pistol or Revolver); Twin (Cryo Grenade); The Gambler (Gravity Gun)<br>**Weapons:** Acid Sprayer, Cryo Grenade, Eel Lash, Flare Pistol, Frost Harpoon, Gravity Gun, Incinerator, Railgun, Revolver, Sledge | Trigger Grip, Firing Solution, Relay Sight, Scope Shard, Hollow Needles, Nerve Stapler, Splinter Rounds, Ballistics Chip, Ricochet Rounds | Trigger Grip makes the hand shot hit hard; Firing Solution speeds up a steady aim; crit items stack on top. |
| **Ascension 1 and 2** | nothing new | **Serums:** Focus Serum, Reflex Serum, Neurotoxin Serum<br>**Implants:** Hydra Gland, Ghost Step, Spotter Lens, Backup Cortex, Cryo-Lattice, Targeting Eye | Neural at 2 pieces: +15% while aiming. Ghost Step turns every dash into 3 s of sure crits. |
| **Ascension 3 and up** | Coilgun, Cryoflare Beacon, Napalm Lance, Permafrost Mortar, Shatter Baton, Siege Ram, Slag Hammer, Storm Well, Stormshot, Sunlance, Trapline, Vacuum, Whaler | nothing new | Stormshot, Sunlance and Whaler hit several enemies per hand shot, so aiming also clears crowds. |

### Automatic

Weapons find their own targets; your hands are free to move and dodge.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Baseline (Security SMG); Medic Specimen (Security SMG or Needle Gun); Triage (Spore Pod); The Gambler (Tesla Coil); Cryo Failure (Security SMG)<br>**Weapons:** Attack Drone, Auto-Shotgun, Auto-Turret, Bone Saw, Cattle Prod, Cryo Mine Layer, Fumigator, Leech Swarm, Needle Gun, Plasma Cutter, Riot Shield, Security SMG, Spore Pod, Tesla Coil | Autopilot, Auto-Loader, Relay Sight, Ballistics Chip | Autopilot: +25% each while you don't aim. Relay Sight pays a mixed build instead: hand hits make the automatic guns stronger. |
| **Ascension 1 and 2** | nothing new | **Serums:** Coolant Serum<br>**Implants:** Targeting Eye | Coolant gives every plain automatic gun chill. Targeting Eye is the only real damage card, and it is rare and needs an aimed weapon too. |
| **Ascension 3 and up** | Arc Saw, Backdraft, Breacher, Coilgun, Crop Duster, Cryoflare Beacon, Dragon's Breath, Gunship Drone, Leech Nest, Parasite, Rot Grinder, Shatter Baton, Siege Ram, Tesla Tower, Trapline, Vacuum, Viper | nothing new | Gunship Drone, Breacher, Viper and Dragon's Breath need no aiming at all; the six two-way fusions work on their own and do more when you help. |

### Close-up

Stand in the crowd. Each melee weapon gives 2 armor and a little healing, so more of them keep you alive.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Breaker (Sledge or Cattle Prod); Bulwark (Bone Saw or Riot Shield); Meltdown (Plasma Cutter); Cryo Failure (Frost Harpoon)<br>**Weapons:** Bone Saw, Cattle Prod, Eel Lash, Frost Harpoon, Plasma Cutter, Riot Shield, Sledge | Surgical Steel, Spiked Harness, Scar Tissue, Panic Button, Lead Apron, Blood Pump | Armor becomes damage: Spiked Harness adds 3.5% melee damage per point, and Scar Tissue adds armor with each hit. |
| **Ascension 1 and 2** | nothing new | **Serums:** Hypertrophy Serum<br>**Implants:** Wrecking Knuckles, Spring Tendons, Reactive Plating | Myo at 2 pieces: +4 armor, which Spiked Harness turns into damage. At 3, every hit you take answers with a shockwave. |
| **Ascension 3 and up** | Arc Saw, Backdraft, Breacher, Rot Grinder, Shatter Baton, Siege Ram, Slag Hammer, Trapline, Whaler | nothing new | Siege Ram's wave grows with armor; Arc Saw and Rot Grinder reach beyond arm's length. |

### Drones and devices

Drones, leeches, turrets and mines fight for you. A helper for other builds, not a build that wins alone (Q-243).

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Swarm Host (Attack Drone or Leech Swarm); Baseline (Auto-Turret)<br>**Weapons:** Attack Drone, Auto-Turret, Cryo Mine Layer, Leech Swarm | Docking Bay, Power Cell | Docking Bay adds a drone and +35% for everything that fights for you; Power Cell grows tech weapons through the wave. |
| **Ascension 1 and 2** | nothing new | **Serums:** Brood Serum, Royal Serum, Pheromone Serum<br>**Implants:** Hive Mind, Drop Pods, Hatchery Grips, Hive Spine, Carapace Nest | Hive gives one free drone at 2 pieces and a second at 3, which then takes your weapon's element. |
| **Ascension 3 and up** | Crop Duster, Cryoflare Beacon, Gunship Drone, Leech Nest, Parasite, Tesla Tower, Trapline | nothing new | Gunship Drone, Crop Duster and Leech Nest pack two weapons' worth of helpers into one slot. |

### Thermal (burn)

Set the crowd on fire and let it burn down.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Meltdown (Incinerator or Plasma Cutter); Overclocked (Flare Pistol); Twin (Flare Pistol); Triage (Flare Pistol)<br>**Weapons:** Flare Pistol, Incinerator, Plasma Cutter | Patient Zero, Element Mixer, Blast Casing, Wide Charge | Patient Zero passes the burn on with every kill. Blast Casing adds 70% to the Incinerator's cone. |
| **Ascension 1 and 2** | nothing new | **Serums:** Accelerant Serum, Kindling Serum, Volatile Serum<br>**Implants:** Flashpoint, Hot Soles, Magma Grips, Cauterizer, Core Breach | Pyro: +20% against burning enemies at 2 pieces; burning kills explode at 3. |
| **Ascension 3 and up** | Backdraft, Cryoflare Beacon, Dragon's Breath, Napalm Lance, Slag Hammer, Sunlance | nothing new | Napalm Lance and Backdraft carry Toxic too, so one weapon sets off reactions by itself. |

### Cryo (chill and freeze)

Slow everything, freeze the dangerous ones, and use the quiet.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Cryo Failure (Security SMG or Frost Harpoon); Twin (Cryo Grenade)<br>**Weapons:** Cryo Grenade, Cryo Mine Layer, Frost Harpoon | Patient Zero, Element Mixer | Chill slows, five stacks freeze. Cryo Failure turns any plain weapon Cryo and freezes 70% longer. |
| **Ascension 1 and 2** | nothing new | **Serums:** Coolant Serum, Hypothermic Serum, Volatile Serum<br>**Implants:** Frost Halo, Frost Treads, Cold Core, Cryo-Lattice, Shard Spine | Cryo: 30% longer freezes at 2 pieces; frozen enemies take 20% more damage at 3. |
| **Ascension 3 and up** | Cryoflare Beacon, Permafrost Mortar, Shatter Baton, Trapline, Whaler | nothing new | Shatter Baton, Permafrost Mortar and Trapline each freeze and hit in one slot. |

### Shock (jolt and chains)

Lightning jumps from enemy to enemy: weak on one target, strong in a pack.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Breaker (Cattle Prod); The Gambler (Tesla Coil); Baseline (Eel Lash)<br>**Weapons:** Cattle Prod, Eel Lash, Tesla Coil | Patient Zero, Element Mixer | Jolt passes 30% of a hit to two neighbours. Patient Zero keeps the chain going through kills. |
| **Ascension 1 and 2** | nothing new | **Serums:** Ionized Serum, Galvanic Serum, Overclock Serum, Volatile Serum<br>**Implants:** Arc Gauntlets, Static Soles, Dynamo Heart, Synapse Relay, Discharge Coil | Volt: one more jump at 2 pieces; chains can set off reactions at 3. Galvanic turns plain melee and tech weapons Shock. |
| **Ascension 3 and up** | Arc Saw, Coilgun, Shatter Baton, Storm Well, Stormshot, Tesla Tower | nothing new | Six fusions from arm's length (Arc Saw, Shatter Baton) to across the room (Coilgun, Stormshot). |

### Toxic (corrode)

Clouds, pools and needles wear enemies down and soften them for everyone.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Carrier (Acid Sprayer or Needle Gun); Triage (Spore Pod); Medic Specimen (Needle Gun)<br>**Weapons:** Acid Sprayer, Fumigator, Needle Gun, Spore Pod | Patient Zero, Culture Medium, Element Mixer, Blast Casing, Wide Charge | Carrier's corroded kills burst and spread. Wide Charge and Blast Casing make clouds and pools bigger and stronger. |
| **Ascension 1 and 2** | nothing new | **Serums:** Caustic Serum, Mutagen Serum, Neurotoxin Serum, Volatile Serum<br>**Implants:** Plague Eye, Contagion Grips, Acid Jets, Antivenom Sac, Incubator | Toxin: one extra Corrode per hit at 2 pieces; corroded kills leave pools at 3. |
| **Ascension 3 and up** | Backdraft, Crop Duster, Napalm Lance, Parasite, Permafrost Mortar, Rot Grinder, Vacuum, Viper | nothing new | Eight of 24 fusions are Toxic, from the Viper's needles to the Vacuum's gas. |

### Healer

Keep others (and yourself) standing with heals you cause.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Medic Specimen (Security SMG or Needle Gun); Triage (Spore Pod or Flare Pistol)<br>**Weapons:** Leech Swarm | Crash Cart, Field Drip, Donor Bag, Magnet Glove, Blood Pump | Crash Cart: a heal every 10th kill, and whoever you heal hits 20% harder. Medic Specimen wants Magnet Glove, because pickups are its heals. |
| **Ascension 1 and 2** | nothing new | **Serums:** Donor Serum, Plasma Serum<br>**Implants:** Pulse Boots, Transfusion Grips, Vital Scanner, Stim Drip, Second Heart | Donor makes every heal and aura 30% stronger. Cardio at 3 pieces: when a hit leaves you below 30% HP, you and allies near you heal fast. |
| **Ascension 3 and up** | Leech Nest, Parasite | nothing new | Parasite and Leech Nest heal only their owner. |

### Tank

Draw attention, take the hits, and make taking them pay.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Bulwark (Riot Shield or Bone Saw); Meltdown (Incinerator); Breaker (Sledge)<br>**Weapons:** Bone Saw, Riot Shield, Sledge | Riot Vest, Lead Apron, Scar Tissue, Pain Loop, Blood Pump, Phase Lining, Panic Button | Armor feeds the rest: Blood Pump heals faster per point, and Pain Loop turns hits taken into damage. |
| **Ascension 1 and 2** | nothing new | **Items:** Rejection Meds<br>**Serums:** Plasma Serum<br>**Implants:** Taunt Gland, Reactive Plating, Second Heart, Cold Core, Core Breach, Antivenom Sac, Backup Cortex, Carapace Nest | Rejection Meds: +5 HP and +1 armor for each implant. Myo at 2 pieces adds 4 armor. |
| **Ascension 3 and up** | Breacher, Siege Ram, Slag Hammer | nothing new | Siege Ram is the one weapon that gets stronger with armor. |

### Team support

Make the others stronger: marks, auras and shared speed.

| | Starts and weapons | Key pieces | Pay-off |
|---|---|---|---|
| **Easy to Hard** | **Starts:** Twin (Flare Pistol or Cryo Grenade); Triage (Flare Pistol); Bulwark (Riot Shield)<br>**Weapons:** Flare Pistol | Shared Battery, Hot Mic, Crash Cart | Hand-aimed flares mark a target: everyone does 20% more to it. Shared Battery and Hot Mic speed up everyone within 6 m. |
| **Ascension 1 and 2** | nothing new | **Serums:** Donor Serum<br>**Implants:** Stim Injectors, Stim Drip, Synced Cortex, Taunt Gland, Spotter Lens, Pulse Boots | Support power (Donor) grows the auras. Five of these six implants belong to one character each. |
| **Ascension 3 and up** | Cryoflare Beacon, Sunlance | nothing new | Sunlance marks a whole line; Cryoflare Beacon marks and sets off mines. |

## Homeless pieces

They fit no single style above. Listed by what they have in common.

| Theme | Pieces | Is that fine? |
|---|---|---|
| Good in every build | Adrenaline Patch, Black Budget, Cracked Ampoule, Feedback Loop, Volatile Samples, Overflow Valve, Adrenal Serum, Vigor Serum, Adaptive Cortex Serum, Killer Instinct, Piston Grips | Fine: a shop needs a few cards that are never wrong. They should stay a little weaker than a card that fits. |
| How you fill your slots | Minimalist Kit, Matched Set | Fine: they reward a shape of build (few weapons, one family) that cuts across styles. |
| Dashing | Courier Boots, Slipstream Coil, Quick-Release Heels | Worth a look: three items here, Phase Lining and six leg implants work with the dash, enough for a style of its own, but only Bulwark's rule uses the dash and no weapon does. |
| Money and fusion | Lockbox, Loose Change, Recipe Scanner, Jackpot Gland | Fine: The Gambler is their home. Recipe Scanner only helps from Ascension 3. |
| Not in the shop | Targeting Chip | A test item from the first prototype: its price of 0 keeps it out of every run. Cut it, or give it a price. |

## Characters

| Character | Styles |
|---|---|
| Baseline | Automatic, Drones and devices, Shock (jolt and chains) |
| Breaker | Close-up, Shock (jolt and chains), Tank |
| Bulwark | Close-up, Tank, Team support |
| Carrier | Toxic (corrode) |
| Cryo Failure | Automatic, Close-up, Cryo (chill and freeze) |
| Medic Specimen | Automatic, Toxic (corrode), Healer |
| Meltdown | Close-up, Thermal (burn), Tank |
| Overclocked | Aimed, Thermal (burn) |
| Sightline | Aimed |
| Swarm Host | Drones and devices |
| The Gambler | Aimed, Automatic, Shock (jolt and chains) |
| Triage | Automatic, Thermal (burn), Toxic (corrode), Healer, Team support |
| Twin | Aimed, Thermal (burn), Cryo (chill and freeze), Team support |
<!-- end generated -->

## Keeping it current
The tables come from `tools/content-review/data/play-styles.json` and the content files. After adding, moving or removing a piece, edit that file and run `python tools/content-review/play_map.py`. With `--check` it fails if a piece is in no style and not listed as homeless, if a start isn't possible, or if this page is out of date.

## Review notes
