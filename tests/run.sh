#!/bin/bash
# Silent tests for SampCheck. Run from Git Bash: tests/run.sh
# Test.cs covers the wav reader, engine and MIDI handling. Ui.cs covers dragging and the piano.
# Sounds.cs writes the test sounds to a temporary folder.
export MSYS_NO_PATHCONV=1
here="$(cd "$(dirname "$0")" && pwd)"
out="$(mktemp -d)"; trap 'rm -rf "$out"' EXIT
src="$(cygpath -w "$here/../src")"; tests="$(cygpath -w "$here")"; bin="$(cygpath -w "$out")"
csc="$(cygpath "$WINDIR")/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
"$csc" /nologo /unsafe /optimize+ /platform:x64 "/out:$bin\\test.exe" "$tests\\Test.cs" "$tests\\Sounds.cs" "$src\\Wave.cs" "$src\\Engine.cs" "$src\\Midi.cs" "$src\\Audio.cs" || exit 1
"$csc" /nologo /unsafe /platform:x64 "/out:$bin\\ui.exe" "$tests\\Ui.cs" "$src\\Wave.cs" "$src\\Engine.cs" "$src\\Controls.cs" || exit 1
"$out/test.exe" "$bin" make || exit 1
one() { "$out/test.exe" "$bin" "$1" > "$out/$1.log" 2>&1; echo $? > "$out/$1.code"; }
for t in files tone env midi fuzz; do one $t & done
( "$out/ui.exe" > "$out/ui.log" 2>&1; echo $? > "$out/ui.code" ) &
wait
one speed    # alone, so its timing is fair
failed=0
for t in files tone env midi fuzz ui speed; do
  code=$(cat "$out/$t.code"); echo "== $t: $([ "$code" = 0 ] && echo passed || echo FAILED)"
  if [ "$code" != 0 ]; then failed=1; cat "$out/$t.log"; else grep -E '^ok|core' "$out/$t.log"; fi
done
exit $failed
