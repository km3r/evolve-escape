# Music candidates: Overgrown Labs combat loop

Status: Draft
Owner: audio-designer
Last updated: 2026-12-25

Shortlist for Q-171 (b): CC0 placeholder tracks. **Nothing here has been downloaded or listened to**; the "why" column goes by the page's text and title, not by ear. The licences of the four shortlisted rows were read on each track's or pack's own page (2026-12-25). The user approves a download first.

What plays today is our own stand-in (`tools/musicgen/overgrown_labs.py`).

## Shortlist

| # | Title | Author | Licence (as the page states it) | Page | Length | File | Why it fits |
|---|---|---|---|---|---|---|---|
| 1 | **Urgent** (with **Pulse** for the break), from Dark Sci-Fi Audio Pack | srg774 | CC0 1.0 Universal; commercial use, no credit needed | [itch.io](https://srg774.itch.io/dark-sci-fi-audio-pack) | not stated | MP3: Urgent 2.1 MB, Pulse 2.7 MB | "Driving, high-tension loop" plus a low-key alien heartbeat from the same hand: a wave and break pair |
| 2 | **Burning In The Atmosphere** | HoliznaCC0 | CC0 1.0 Universal | [Free Music Archive](https://freemusicarchive.org/music/holiznacc0/stranger-than-fiction-halloween-sci-fi/burning-in-the-atmosphere/) | 4:24 | size and format not stated | Eerie electronic sci-fi album; long, so it repeats less. Not made as a loop: needs a cut |
| 3 | **Somethings Out There** | HoliznaCC0 | CC0 1.0 Universal | [Free Music Archive](https://freemusicarchive.org/music/holiznacc0/stranger-than-fiction-halloween-sci-fi/somethings-out-there/) | 2:52 | size and format not stated | Same album, shorter. Also needs a loop cut |
| 4 | **Suspense_Bass** | Warped_Tension | Creative Commons 0 | [Freesound](https://freesound.org/people/Warped_Tension/sounds/583729/) | 0:32 | WAV 44.1 kHz stereo, 5.4 MB | The page says only: a D to F# note on a bass guitar through an amp modeller, 120 BPM. Fits by title alone; a layer to build on, too short as a track |

**Recommendation:** 1. It is the only one made as game loops and described as high tension, and the pack has a calm partner for the break.

## Check before using

- **AI tags:** the pack in row 1 is tagged "AI Assisted: Code, Text" on itch.io, while its page says the music was "produced entirely by hand in Ableton Live Suite". Both FMA pages say the tracks are not AI-generated. Freesound says nothing. This matters for Steam's disclosure (`docs/art/licenses.md`).
- **MP3 loops** can carry a short silence at the ends. Trim and save as .ogg; the self-test fails on a gap at the loop point.
- **Telegraph band:** most telegraph energy is at 120-2000 Hz. Any real track will fill that more than the stand-in does, so set its `volumeDb` in `music.json` by ear in a 4P fight.

## Looked at, not shortlisted

| Lead | Why not |
|---|---|
| [Safe Until Morning](https://sempressimo.itch.io/safe-until-morning) (CC0 1.0) | Good match ("Boiler Level", 1:23), but costs $9.99 and the music was written with AI assistance |
| [Music Loop Bundle](https://tallbeard.itch.io/music-loop-bundle), Tallbeard / Abstraction (CC0) | 200+ loops, no generative AI; the page has no track list, so no track can be named without a download (28-152 MB per zip) |
| [Horror Pulsating Drone Loop](https://freesound.org/people/gerainsan/sounds/457046/) (CC0) | 13 s drone: a layer, not a track |
| OpenGameArt | Its pages refuse automated reading (HTTP 403), so no licence there could be checked. Search results suggest [Ambience Pack 1](https://opengameart.org/content/ambience-pack-1-sci-fi-horror) and [Insistent](https://opengameart.org/content/insistent-background-loop) are worth opening by hand |
| [incompetech](https://incompetech.com/music/royalty-free/faq.html) (CC BY 4.0) | Licence seen in search results only, page not opened. CC BY needs a credit; CC0 is simpler for a placeholder |
