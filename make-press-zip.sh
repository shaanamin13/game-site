#!/bin/sh
# Rebuilds press/press-kit.zip from press/. The zip isn't committed: the site links to the copy on the
# "press-kit" GitHub release. Pass --upload to replace that copy (needs `gh`, logged in).
cd "$(dirname "$0")/press" && rm -f press-kit.zip && zip -qr press-kit.zip press-kit.md screenshots logo || exit 1
echo "press/press-kit.zip: $(du -h press-kit.zip | cut -f1)"
if [ "$1" = "--upload" ]; then
  gh release upload press-kit press-kit.zip --clobber && echo "uploaded to the press-kit release"
fi
