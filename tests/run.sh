#!/bin/bash
# Silent tests for SampCheck. Run from Git Bash: tests/run.sh
# Test.cs covers the file readers, engine, MIDI handling, note keys, recent files and where the window goes. Ui.cs covers dragging, the piano, the folder list and the update dialog.
# Sounds.cs writes most of the test sounds to a temporary folder. The rest are in sounds.
export MSYS_NO_PATHCONV=1
here="$(cd "$(dirname "$0")" && pwd)"
out="$(mktemp -d)"; trap 'rm -rf "$out"' EXIT
src="$(cygpath -w "$here/../src")"; tests="$(cygpath -w "$here")"; bin="$(cygpath -w "$out")"
csc="$(cygpath "$WINDIR")/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
readers=("$src\\Wave.cs" "$src\\Pitch.cs" "$src\\Marks.cs" "$src\\Aiff.cs" "$src\\Vorbis.cs" "$src\\MediaFile.cs" "$src\\Thin.cs" "$src\\Nes.cs")
"$csc" /nologo /unsafe /optimize+ /platform:x64 "/out:$bin\\test.exe" "$tests\\Test.cs" "$tests\\Sounds.cs" "${readers[@]}" "$src\\Engine.cs" "$src\\Midi.cs" "$src\\MidiNames.cs" "$src\\MidiList.cs" "$src\\NoteKeys.cs" "$src\\Recent.cs" "$src\\Brr.cs" "$src\\Place.cs" "$src\\ExplorerMenu.cs" "$src\\Updates.cs" "$src\\Audio.cs" || exit 1
"$csc" /nologo /unsafe /platform:x64 "/out:$bin\\ui.exe" "$tests\\Ui.cs" "${readers[@]}" "$src\\Engine.cs" "$src\\Theme.cs" "$src\\Controls.cs" "$src\\FolderTree.cs" "$src\\FileActions.cs" "$src\\Updates.cs" "$src\\UpdateDialog.cs" || exit 1
"$out/test.exe" "$bin" make || exit 1
cp "$here"/sounds/* "$out/"
parts="files formats pitch stereo heads ways tone env midi preview mono snes nes keys thin recent place explorer updates fuzz fuzzaiff fuzzogg"
one() { "$out/test.exe" "$bin" "$1" > "$out/$1.log" 2>&1; echo $? > "$out/$1.code"; }
for t in $parts; do one $t & done
( "$out/ui.exe" > "$out/ui.log" 2>&1; echo $? > "$out/ui.code" ) &
wait
one speed    # alone, so its timing is fair
failed=0
for t in $parts ui speed; do
  code=$(cat "$out/$t.code"); echo "== $t: $([ "$code" = 0 ] && echo passed || echo FAILED)"
  if [ "$code" != 0 ]; then failed=1; cat "$out/$t.log"; else grep -E '^ok|core' "$out/$t.log"; fi
done
exit $failed
