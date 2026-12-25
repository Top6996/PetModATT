#!/bin/bash
# build.sh <output folder> <pet...>   Builds pets at the same time and saves previews.
B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; D=$1; shift; cd "$(dirname "$0")"
for p in "$@"; do f=""; [ $p = kitsune ] && f="--disable-autoexec kitsune.blend"
( timeout 170 "$B" -b --factory-startup $f --python $p.py -- $D/$p.pet $D 2>&1 | grep -E "BUILT|TEXTURE|WROTE|FLOOR|Error|error|File|line" | tail -16 ) & done; wait
