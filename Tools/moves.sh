#!/bin/bash
# moves.sh <assets folder> <preview folder> <pet...>   Replaces only the animations. Takes seconds.
B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; A=$1; V=$2; shift 2; cd "$(dirname "$0")"; export CLIPS=1
for p in "$@"; do ( case $p in cat) timeout 100 "$B" -b --factory-startup --python cat.py -- $A/cat.pet $V;; kitsune) timeout 100 "$B" -b --factory-startup --disable-autoexec kitsune.blend --python kitsune.py -- $A/kitsune.pet $V;; *) timeout 100 "$B" -b --factory-startup --python moves.py -- $A $V $p;; esac 2>&1 | grep -E "WROTE|Error|error|line" | cut -c1-220 | tail -5 ) & done; wait
