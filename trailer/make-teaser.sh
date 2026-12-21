#!/bin/bash
# Cuts the cinematic teaser (~43 s since 2026-12-21, with fishing, cooking, mining, the forge and emotes; clean shots alternate with *_hud ones: the game camera, HUD and numbers) from the rendered shots in trailer/shots/ (see encode-shots.sh),
# with caption cards from trailer/cards/card.html and the game's main theme.
#   ./trailer/make-teaser.sh [--vertical] [/path/to/thornvale_main_theme.wav]
# Writes trailer/out/teaser.mp4 (master), media/video/teaser.mp4 (smaller, for the site) and media/video/teaser.jpg.
# --vertical cuts the 1080x1920 version for Reels/Shorts/TikTok from trailer/shots_v/ (TrailerShots -trailerSize
# 1080x1920, encode-shots.sh <dir> 30 shots_v) into trailer/out/teaser_vertical.mp4; the site copy is left alone.
set -e
vertical=""; [ "$1" = "--vertical" ] && { vertical=1; shift; }
here="$(cd "$(dirname "$0")" && pwd)"; site="$(dirname "$here")"
music="${1:-$HOME/wkspaces/mobile-mmo/client/Assets/_Project/Resources/Audio/Music/thornvale_main_theme.wav}"
chrome="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
mkdir -p "$here/out" "$site/media/video"
X=0.4 # crossfade
if [ -n "$vertical" ]; then shots="$here/shots_v"; size=1080,1920; master="$here/out/teaser_vertical.mp4"
else shots="$here/shots"; size=1920,1080; master="$here/out/teaser.mp4"; fi

# shot  start  length  caption line 1 | line 2 (empty = no caption)
cat > "$work/plan" <<'PLAN'
bridge        0.5 3.5 A pocket-sized MMO|Built for thumbs and short sessions
hearthmoor    0.0 2.5 |
wolfrun       1.0 3.0 Fight side by side|Quests, parties and a friend called Tobin
camp_hud      1.0 2.5 |
magic         0.3 3.5 Three classes, real magic|Steel, ember and hearth-light
fishing       0.6 3.5 Take a breather|Fish the Millbrook, cook what you catch
cooking       0.5 2.5 |
mining        0.4 3.0 Learn a trade|Mine, smith, skin, tan and tailor
forge         0.4 2.5 |
emotes        0.5 3.0 A town full of players|Wave, cheer and party up
grizzle       0.0 3.0 Take on the wilds|Wolves, goblins and Old Grizzle
deadrise      0.5 3.0 The dead rise|World events for everyone nearby
barrow_reveal 0.0 3.5 Enter the Hollow Barrow|
throne_hud    1.5 2.5 |
throne        1.5 3.0 Bring down the Barrow King|
PLAN

card() { # name query
  "$chrome" --headless=new --hide-scrollbars --window-size=$size --default-background-color=00000000 \
    --user-data-dir="$work/profile" --virtual-time-budget=3000 --screenshot="$work/$1.png" \
    "file://$here/cards/card.html?$2" 2>/dev/null </dev/null
}
enc() { python3 -c 'import sys,urllib.parse; print(urllib.parse.quote(sys.argv[1]))' "$1"; }

i=0; inputs=""; durs=()
while read -r id start len rest; do
  [ -f "$shots/$id.mp4" ] || { echo "no $id.mp4 here: skipped"; continue; }
  a="${rest%%|*}"; b="${rest#*|}"
  out="$work/seg$i.mp4"
  if [ -n "$a" ]; then
    card "cap$i" "t=caption&a=$(enc "$a")&b=$(enc "$b")"
    fo=$(python3 -c "print($len-0.9)")
    ffmpeg -nostdin -loglevel error -y -ss "$start" -t "$len" -i "$shots/$id.mp4" -loop 1 -t "$len" -i "$work/cap$i.png" \
      -filter_complex "[1]format=rgba,fade=t=in:st=0.5:d=0.4:alpha=1,fade=t=out:st=$fo:d=0.4:alpha=1[c];[0][c]overlay=0:0" \
      -r 30 -c:v libx264 -crf 14 -pix_fmt yuv420p "$out"
  else
    ffmpeg -nostdin -loglevel error -y -ss "$start" -t "$len" -i "$shots/$id.mp4" -r 30 -c:v libx264 -crf 14 -pix_fmt yuv420p "$out"
  fi
  inputs="$inputs -i $out"; durs+=("$len"); i=$((i+1))
done < "$work/plan"

card end "t=end"
ffmpeg -nostdin -loglevel error -y -loop 1 -t 5 -i "$work/end.png" -r 30 -c:v libx264 -crf 14 -pix_fmt yuv420p "$work/seg$i.mp4"
inputs="$inputs -i $work/seg$i.mp4"; durs+=(5)

# Crossfade chain.
f=""; prev="[0:v]"; off=0; n=${#durs[@]}
for k in $(seq 1 $((n-1))); do
  off=$(python3 -c "print(round($off+${durs[$((k-1))]}-$X,3))")
  [ "$k" -eq $((n-1)) ] && o="[vx]" || o="[x$k]"
  f="$f${prev}[$k:v]xfade=transition=fade:duration=$X:offset=$off$o;"; prev="[x$k]"
done
total=$(python3 -c "print(round($off+${durs[$((n-1))]},3))")
end=$(python3 -c "print(round($total-1.5,3))")
ffmpeg -nostdin -loglevel error -y $inputs -i "$music" \
  -filter_complex "${f}[vx]fade=t=in:d=0.6,fade=t=out:st=$end:d=1.5[v];[$n:a]afade=t=in:d=0.8,afade=t=out:st=$end:d=1.5[a]" \
  -map "[v]" -map "[a]" -t "$total" -c:v libx264 -preset slow -crf 17 -pix_fmt yuv420p -c:a aac -b:a 192k \
  -movflags +faststart "$master"

if [ -n "$vertical" ]; then echo "vertical teaser: ${total}s"; ls -la "$master"; exit 0; fi

# Site copy: same 1080p, lighter.
ffmpeg -nostdin -loglevel error -y -i "$here/out/teaser.mp4" -c:v libx264 -preset slow -crf 25 -pix_fmt yuv420p \
  -c:a aac -b:a 128k -movflags +faststart "$site/media/video/teaser.mp4"
ffmpeg -nostdin -loglevel error -y -ss 10.6 -i "$here/out/teaser.mp4" -frames:v 1 -q:v 3 "$site/media/video/teaser.jpg"
echo "teaser: ${total}s"; ls -la "$here/out/teaser.mp4" "$site/media/video/teaser.mp4" "$site/media/video/teaser.jpg"
