# Trailer shot list

Three videos fill the site's slots (`videos` in `js/config.js`):

| # | Video | Length | Music |
|---|---|---|---|
| A | Gameplay trailer | 45–60 s | `thornvale_main_theme.wav`, the last chorus over the King |
| B | Combat: Strike, Grit and abilities | ~30 s | `combat_loop.wav` |
| C | The Hollow Barrow: the Barrow King | 30–45 s | `combat_loop.wav`, then `sting_victory.wav` |

Two kinds of footage:
- **C-shots (cinematic):** camera moves over the dressed world, rendered frame by frame in batch mode by
  `tools/TrailerShots.cs` on a scratch clone. No HUD, nobody actually fighting: the characters loop their animations.
- **G-shots (gameplay):** real play, recorded by you. Either on the phone (Android's screen recorder, landscape, HUD
  on) or in the editor with Unity Recorder (1920×1080, 60 fps). 5–10 s each; record a few takes and keep the best.

## C-shots (I render these)

| Id | Where | Move | Used in |
|---|---|---|---|
| C1 `bridge` | Millbrook Bridge | slow drift along the river towards the bridge | A open |
| C2 `hearthmoor` | Hearthmoor, champion statue | crane up past a hero in the Barrow King set to the statue | A |
| C3 `wolfrun` | Wolfrun Fields | push in on the warrior and Tobin against the wolves | A, B |
| C4 `camp` | Raiders' Camp | half orbit round the goblins and their fire | A |
| C5 `grizzle` | Grizzle's Den | low angle rising on a party of three against Old Grizzle | A |
| C6 `deadrise` | The Barrow Gate | crane down from the Risen Champion to the heroes | A |
| C7 `barrow_reveal` | Hollow Barrow throne room | wide push from the doors towards the King on his throne | A, C |
| C8 `throne` | Hollow Barrow | slow orbit round the party fighting the King | C end |

## G-shots (you record these)

Play as a warrior unless noted. Hide nothing: the HUD shows it's a real game. Turn Tips off in the menu.

| Id | What to do | Used in |
|---|---|---|
| G1 | Tap the ground and let auto-travel walk you across Wolfrun Fields | A |
| G2 | Hold Strike on a wolf: Grit fills, then spend it on an ability as it glows | A, B |
| G3 | Wide Swing (or Groundbreaker) into two or three wolves at once | B |
| G4 | Buckler Smash interrupting a Barrow Bonecaller's cast bar | B |
| G5 | A kill, the loot drop, picking it up, the green ▲ on an upgrade, equipping it | A, B |
| G6 | Level up: the aura and the new ability sliding into the arc | A |
| G7 | Taking a quest from Captain Hale (or any giver), then the quest tracker updating | A |
| G8 | The Dead Rise world event: the red ring on the map and the fight at the gate | A |
| G9 | Party invite in two taps (with debug bots in the editor), the party frames | A |
| G10 | Walking into the Hollow Barrow portal | C |
| G11 | The Barrow King: dodging Grave Slam out of the circle | C |
| G12 | The King's adds appearing (Summon the Fallen) | C |
| G13 | The King's death, the purple epic drop and the piece glowing on you | A, C |
| G14 | Emberwright or Hearthkeeper casting (any fight), so all three classes show | A |
| G15 | Trade window with another player (or bot), if it's quick to set up | A (optional) |

## Cuts

**A. Gameplay trailer (about 55 s)**
1. C1 bridge (4 s) → title "A pocket-sized MMO"
2. C2 Hearthmoor (3 s) → G7 quest (3 s) → G1 auto-travel (3 s)
3. C3 wolves (3 s) → G2 Strike and Grit (4 s) → G5 loot (4 s) → G6 level up (3 s)
4. C4 camp (3 s) → C5 Grizzle (3 s) → G14 other classes (3 s) → G9 party (3 s)
5. C6 Dead Rise (3 s) → G8 event (3 s)
6. C7 barrow reveal (4 s) → G11 King (3 s) → G13 epic drop (3 s)
7. End card: logo, "Join the Android playtest", the site address (4 s)

**B. Combat (about 30 s):** C3 (3 s) → G2 → G3 → G4 → G5 → end card.

**C. Hollow Barrow (about 40 s):** C7 → G10 → G12 → G11 → C8 → G13 → end card.

## Delivery

Each video is exported in three forms:
- an MP4 for the site, 1920×1080;
- the same file uploaded to YouTube; the Play Store takes its video as a YouTube link;
- a 9:16 vertical cut for Shorts and TikTok.

Title cards use the site's look: wood, gold and Nunito-style rounded type. Put recorded clips in
`trailer/footage/` (not committed: too big), named by shot id (`G2_take3.mp4`).
