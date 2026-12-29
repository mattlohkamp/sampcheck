# SampCheck

Rapidly audition looped samples in a directory tree, using a MIDI or computer keyboard.

SampCheck is one small Windows exe (about 50 KB) with no installer and no dependencies. It is at an early stage: it works, but there is no release yet, so for now you build it yourself.

## What it does

- **Browse:** a folder tree that shows wav files. You can also type or paste a path.
- **Play:** by MIDI input, computer keyboard or the on-screen piano, with up to 32 notes at once.
- **Loop:** follows the loop points and root note stored in the file, or ignores the loop if you prefer.
- **Shape:** an attack, decay, sustain and release envelope, set by dragging the graph, moving sliders or typing. Fades can be straight or curved.
- **Look:** the waveform, whole or loop only, plus the file's format, length, loop, pitch and tags.
- **Compare:** three ways of joining samples: a smooth curve, straight lines or hard steps.
- **MIDI options:** channel filter, transpose, velocity on or off, and sustain pedal.

Sound goes to the default Windows output, and follows it if it changes.

## Build

You need 64-bit Windows 10 or 11. Nothing has to be installed, because the build uses the C# compiler that ships with Windows.

    build.cmd

This writes `SampCheck.exe` beside it. You can pass it a wav file or folder to open.

## Keys

| Keys | Action |
| --- | --- |
| `Z` to `/` | Lower row of notes, starting at C3 |
| `Q` to `P` | Upper row of notes, starting at C4 |
| `S` `D` `G`... and `2` `3` `5`... | Black keys |
| `-` and `=` | Octave down and up |
| Arrow keys | Move through the folder tree |

## Current limits

- Reads wav files only: PCM from 8 to 32 bits, and 32 or 64-bit float. Files over 200 MB are refused.
- Stereo files are mixed to mono.
- Only the first loop in a file is used, and it always plays forward.
- The note keys assume a US keyboard layout.
- There are no effects yet.
- Settings are saved in `settings.txt` beside the exe, so they are lost if that folder is read-only.
- It has not been confirmed with a hardware MIDI keyboard, on high-DPI screens or on other PCs.

## Tests

From Git Bash:

    tests/run.sh

The tests are silent and generate their own sounds. See [PLAN.md](PLAN.md) for what may come next.

## License

[MIT](LICENSE)
