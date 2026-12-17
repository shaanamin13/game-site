#!/bin/bash
# Renders the floating-number glyphs (0-9 ! + CRIT Miss) to PNGs for TrailerShots -trailerGlyphs.
#   ./trailer/make-glyphs.sh /abs/out-dir
set -e
out="${1:?out dir}"; mkdir -p "$out"
here="$(cd "$(dirname "$0")" && pwd)"
chrome="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
for g in 0 1 2 3 4 5 6 7 8 9 '!' '+' CRIT; do
  name="$g"; [ "$g" = '!' ] && name=bang; [ "$g" = '+' ] && name=plus
  w=160; [ "$g" = CRIT ] && w=360
  q=$(python3 -c 'import sys,urllib.parse; print(urllib.parse.quote(sys.argv[1]))' "$g")
  "$chrome" --headless=new --hide-scrollbars --window-size=$w,160 --default-background-color=00000000 \
    --user-data-dir="$work/p" --allow-file-access-from-files --virtual-time-budget=2000 \
    --screenshot="$out/$name.png" "file://$here/cards/glyph.html?g=$q" 2>/dev/null </dev/null
done
ls "$out"
