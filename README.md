# Game site and press kit

The marketing site for the game (working title Thornvale), kept apart from the game repo `mobile-mmo`.

One static page: plain HTML, CSS and a little JavaScript, no build step. It is for recruiting playtesters and for press.

```
index.html          the page
css/site.css        all styling
js/config.js        name, pitch, sign-up link, contact, videos  ← edit this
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
- **Sign-up link:** `signupUrl` in `js/config.js` points at the Google Form "Thornvale playtest sign-up" (in the
  owner's Drive; responses under its Responses tab). It collects the email of the Google account on the tester's phone:
  the Play closed test admits whoever joins the tester Google Group with that account. Set it back to a `#` value and the buttons show "sign-ups open soon" instead.
  Its header image is `media/form-banner.png`, rendered from `tools/form-banner.html`:
  `"/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" --headless=new --hide-scrollbars --window-size=1600,400 --allow-file-access-from-files --screenshot=$PWD/media/form-banner.png "file://$PWD/tools/form-banner.html"`.
  Swap it in the form's theme panel (Header), then set the colour back to #e8622c: Forms picks one from the image.
- **Link preview** (Discord, Messages): the `og:`/`twitter:` tags in `index.html` (absolute URLs only) and
  `media/share-card.jpg` (1200x630), rendered from `tools/share-card.html`:
  `"/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" --headless=new --hide-scrollbars --window-size=1200,630 --allow-file-access-from-files --screenshot=/tmp/card.png "file://$PWD/tools/share-card.html" && sips -s format jpeg -s formatOptions 85 /tmp/card.png --out media/share-card.jpg`.
  Apps cache previews: paste the link with `?v=2` (any new value) to see a change.
- **Contact:** `contactEmail` in `js/config.js` is the studio Gmail (later a domain address; never a personal one).
- **Press zip:** after changing anything in `press/`, run `./make-press-zip.sh --upload`. The zip isn't committed;
  the page links to the copy on the `press-kit` GitHub release.

## Renaming the game (#19)
Change `name` in `js/config.js`: headings, the logo, the page title and the press text follow it. The HTML also has
"Thornvale" as plain text so it reads without JavaScript and in link previews; to change that too:

```
grep -rl Thornvale . --include=*.html --include=*.md --include=*.svg | xargs sed -i '' 's/Thornvale/NewName/g'
```

Then run `./make-press-zip.sh --upload`. Place names like "Thornvale" for the zone are the same word today, so read the diff.

## Videos
The page has three marked video slots (`videos` in `js/config.js`). Each takes an `.mp4`/`.webm` path or a YouTube
embed URL (`https://www.youtube-nocookie.com/embed/ID`). Ways to record:
- **Phone (best for "real" feel):** Android's built-in screen recorder (Quick Settings → Screen record) on the
  playtest build. Turn on "show touches" so viewers see the taps.
- **Unity Recorder** (package `com.unity.recorder`, a download, so add it yourself): Window → General → Recorder,
  a Movie recorder at 1920×1080, 30 or 60 fps, MP4, while in Play mode. Good for clean trailer shots.
- Keep clips short: 30–60 s for the trailer, 20–30 s for combat and the dungeon. Put files in `media/video/`
  and keep each under ~20 MB, or host them on YouTube.

**The teaser** (first slot) is cut from the cinematic shots: render them with `tools/TrailerShots.cs` on a clone,
`trailer/encode-shots.sh <frames dir>`, then `trailer/make-teaser.sh`. It writes `media/video/teaser.mp4` + `.jpg`
for the site and a higher-quality master in `trailer/out/` (not committed). Captions and the end card are
`trailer/cards/card.html`; the shot order, trims and caption text are the plan at the top of `make-teaser.sh`.
Shot list and recording guide for the other videos: `trailer/SHOTLIST.md`.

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
