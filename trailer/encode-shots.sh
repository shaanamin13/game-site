#!/bin/bash
# Joins TrailerShots' frames into one MP4 per shot: trailer/shots/<shot>.mp4 (H.264, 1080p).
#   ./trailer/encode-shots.sh /abs/frames-dir [fps] [out folder name, default shots; shots_v for vertical]
# The frames dir is TrailerShots' -trailerOut (one folder of fNNNN.jpg per shot).
set -e
src="${1:?frames dir}"; fps="${2:-30}"
out="$(cd "$(dirname "$0")" && pwd)/${3:-shots}"; mkdir -p "$out"
for d in "$src"/*/; do
  id=$(basename "$d"); n=$(ls "$d" | grep -c '\.jpg$' || true)
  [ "$n" -lt 10 ] && { echo "skip $id ($n frames)"; continue; }
  ffmpeg -nostdin -loglevel error -y -framerate "$fps" -pattern_type glob -i "$d/f*.jpg" \
    -c:v libx264 -preset slow -crf 17 -pix_fmt yuv420p -movflags +faststart "$out/$id.mp4"
  echo "$id.mp4  $n frames"
done
