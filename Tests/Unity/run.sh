#!/bin/bash
# run.sh <unity test project>   Copies the mod's code and files in, then plays through every feature.
U=${1:?project folder}; cd "$(dirname "$0")/../.."; C=Client; mkdir -p "$U/data" "$U/Assets"; cp $C/Assets/* "$U/data/"; cp $C/PetAnimator.cs $C/PetMotion.cs $C/SoundPlace.cs Tests/Unity/Shim.cs Tests/Unity/Shot.cs "$U/Assets/"
sed -e 's/typeof(PetData).Assembly.GetManifestResourceStream(name)/File.OpenRead("data\/"+name)/' -e 's/stream.ReadExactly(bytes);/stream.Read(bytes,0,bytes.Length);/' $C/PetData.cs > "$U/Assets/PetData.cs"
for f in PetBody Pet Pointer Carry Effects Footprints Share Walker Question Outfit Memory Senses Fusion Flight Battle House Arena Homes Sparks Moves Race Rare Entrance Egg Wheel; do sed -E -e 's/Object.DontDestroyOnLoad\(([a-zA-Z.]*)\);/if (Application.isPlaying) Object.DontDestroyOnLoad(\1);/' -e 's/Object\.Destroy\(/Object.DestroyImmediate(/' -e 's/\bTime\.(time|deltaTime)\b/PetTime.\1/g' -e 's/File.Move\(path \+ ".new", path, true\);/File.Copy(path + ".new", path, true);/' $C/$f.cs > "$U/Assets/$f.cs"; done
timeout ${LIMIT:-110} "/c/Program Files/Unity/Hub/Editor/2022.2.0f1/Editor/Unity.exe" -batchmode -projectPath "$U" -executeMethod Shot.Go -logFile "$U/log.txt"; echo "unity exit $?"
grep -E "PETCHECK|error CS" "$U/log.txt" | sort -u | grep -v " PASS" | cut -c1-320 | head -40; echo "passed: $(grep -c 'PETCHECK PASS' "$U/log.txt")"
