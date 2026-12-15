#!/bin/sh
# Rebuilds press/press-kit.zip from press/ (the zip isn't committed: it would double the folder's size).
cd "$(dirname "$0")/press" && rm -f press-kit.zip && zip -qr press-kit.zip press-kit.md screenshots logo && echo "press/press-kit.zip: $(du -h press-kit.zip | cut -f1)"
