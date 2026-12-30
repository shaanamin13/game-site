# Game site and press kit

The marketing site for the game (working title Thornvale), kept apart from the game repo `mobile-mmo`.

Two static pages (plus terms, privacy and account deletion): plain HTML, CSS and a little JavaScript, no build step. It is for recruiting playtesters and for press.

```
index.html          the page
press.html          the press kit page
fonts/              Barlow Condensed (the game's lettering) and its licence
css/site.css        all styling
js/config.js        name, pitch, playtest links, contact  ← edit this
js/site.js          fills the page from config.js, plus the small animations
media/shots/        web-size screenshots (JPEG)
media/stickers/     creature and hero cut-outs (transparent PNG)
media/icons/        item and ability icons from Resources/Icons
press/              press kit: screenshots (full PNG), logo, app icon, press-kit.md
make-press-zip.sh   rebuilds press/press-kit.zip; --upload replaces it on the press-kit release
tools/playtest-invites/  Apps Script for the sign-up Sheet: tick Invite → email with the Play test links (README inside)
```

Look at it locally: `python3 -m http.server 8080`, then open http://127.0.0.1:8080.

## Before it goes live
- **Joining the playtest (two taps, no form, since 2026-12-27):** the Join buttons open a panel with two links, `groupUrl` and
  `playUrl` in `js/config.js`: join the tester Google Group, then opt in on Google Play. The group's "Who can join" must
  be **Anyone on the web can join**, or visitors get stuck at step one. Members stay hidden from each other.
  The older Google Form "Thornvale playtest sign-up" (owner's Drive) is no longer linked; its invites script is in `tools/playtest-invites/`.
  The form's header image is `media/form-banner.png`, rendered from `tools/form-banner.html`:
  `"/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" --headless=new --hide-scrollbars --window-size=1600,400 --allow-file-access-from-files --screenshot=$PWD/media/form-banner.png "file://$PWD/tools/form-banner.html"`.
  Swap it in the form's theme panel (Header), then set the colour back to #e8622c: Forms picks one from the image.
- **Link preview** (Discord, Messages): the `og:`/`twitter:` tags in `index.html` (absolute URLs only) and
  `media/share-card.jpg` (1200x630), rendered from `tools/share-card.html`:
  `"/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" --headless=new --hide-scrollbars --window-size=1200,630 --allow-file-access-from-files --screenshot=/tmp/card.png "file://$PWD/tools/share-card.html" && sips -s format jpeg -s formatOptions 85 /tmp/card.png --out media/share-card.jpg`.
  Apps cache previews: paste the link with `?v=2` (any new value) to see a change.
- **Contact:** `contactEmail` in `js/config.js` is the studio Gmail (later a domain address; never a personal one).
- **Press zip:** after changing anything in `press/`, run `./make-press-zip.sh --upload`. The zip isn't committed;
  the page links to the copy on the `press-kit` GitHub release.

## Retake for the ember story (2026-12-29)
The words follow the new story (the lights are going out, and you carry the fire back). Some pictures and clips still show the old one.
When a file is retaken, keep its name and take its line off this list.

Must be retaken:
- `media/video/next-of-kin.mp4` and `.jpg`: the whole film is about the music box. It's off the page; `index.html` has a comment that says how to put
  it back (the new scene is at the hearth). `town.jpg` stands in for it.
- `media/shots/orchard.jpg` and `press/screenshots/orchard.png`: the pillows under the tree are now lamps. Off both pages, but the PNG still goes
  into the press zip, so retake or delete it before `./make-press-zip.sh --upload`.

Show an older version of something that's still in the game:
- `media/video/night.mp4`, `play.mp4` (its night part) and `play_first_night` (.jpg, .png): the dead carry unlit lanterns now.
- `deadrise` (.jpg, .png) and `media/stickers/restlessdead_attack.png`: the same, no lanterns. `deadrise.jpg` is also behind the share card.
- `town` and `hearthmoor` (.jpg, .png): from before the town had its hearth.
- `media/shots/ui_map.jpg`: check the Old Orchard's little picture (it was the pillow tree).

## Renaming the game (#19)
Change `name` in `js/config.js`: headings, the logo, the page title and the press text follow it. The HTML also has
"Thornvale" as plain text so it reads without JavaScript and in link previews; to change that too:

```
grep -rl Thornvale . --include=*.html --include=*.md --include=*.svg | xargs sed -i '' 's/Thornvale/NewName/g'
```

Then run `./make-press-zip.sh --upload`. Place names like "Thornvale" for the zone are the same word today, so read the diff.

## Videos
All in `media/video/`, cut 2026-12-27 from the real game (a test build on the Mac), named in `index.html`:
- `play.mp4` (the phone at the top), `night.mp4`, `dodge.mp4`: silent loops, played while on screen (`video.loop` in `js/site.js`).
- `next-of-kin.mp4`: the sign-up scene with sound; the visitor presses play.
Each has a `.jpg` of the same name as its poster. To film new ones: in the game repo, `tools/dev/play-cast.py` with a `film name seconds`
step (PLAY_W=1360 PLAY_H=800, then crop the bottom 36 rows: they hold the "Development Build" mark). The evening before the Big Rising
is dark, so film daylight outside those hours. Keep loops under about 3 MB. The older cinematic teaser lives in git history (`trailer/` made it).

## Hosting
Live on GitHub Pages: https://shaanamin13.github.io/game-site/ (from `main`, root folder; updates a minute or so after a push).

- **VPS behind Caddy:** copy the folder to the server and add a site block, for example
  `play.example.com { root * /srv/website  file_server }`. Caddy handles HTTPS.
- **GitHub Pages:** serve this folder from a branch or with an Actions workflow. Paths are all relative, so it works
  from a sub-path too.

## Where the images came from
Captured in Unity batch mode on a scratch clone of `client/` (never the open project): `FirePreview.CaptureSceneryFromArgs`
(landmark and river shots), `HudPreview.CaptureFromArgs -hudPage bag|quests` (UI), and `WebsiteShots.CaptureFromArgs -siteOut /abs/dir` (`tools/WebsiteShots.cs`: copy it into the clone's `Assets/_Project/Editor`, never into the open project), which
posed the mob and Player prefabs (and Tobin from the scene) in the dressed zone and the Hollow Barrow, and rendered
cut-outs on a transparent background. Recapture after big art changes.

**Professions and town shots** (fishing, cooking, mining, forge, emotes: `tools/TrailerShots.Crafts.cs`, copied beside
TrailerShots.cs): the game places fishing spots, ore rocks, stations, bounty boards and Torvin's smithy on entering
Play, and some of those boots skip batch mode. On the clone only, before rendering:

```
cd <clone>/client/Assets/_Project/Scripts
sed -i '' 's/if (Application.isBatchMode || GameObject.Find("NPCs") == null) return;/if (GameObject.Find("NPCs") == null) return;/' Client/FishingSpotView.cs Client/OreRockView.cs
sed -i '' 's/            if (!Application.isBatchMode) PropModels.Place(go.transform, "Models\/World\/bounty_board"/            PropModels.Place(go.transform, "Models\/World\/bounty_board"/' Gameplay/BountyBoards.cs
sed -i '' 's/            if (Application.isBatchMode) foreach (var r in rs) r.enabled = false;//' Gameplay/NpcStations.cs
```

The 16:9 UI shots (Play takes nothing wider than 2:1): set `const int W = 2340` to `1920` in the clone's
`Editor/HudPreview.cs`, then `HudPreview.CaptureFromArgs -hudPage quests|bag` (bag with
`-hudChar /abs/media/stickers/warrior_guard.png` so the character panel isn't empty).
