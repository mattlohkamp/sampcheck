# SampCheck plan

**Goal:** a small Windows app for rapidly auditioning looped samples: pick a file, shape an envelope, play it by MIDI or keyboard.

See the README for what works today.

## Later

- A lowpass filter with its own envelope, so a loop can mellow as it fades.
- Custom key maps for playing notes from the computer keyboard.
- A credits screen in the app, with the thanks from the README.
- Test on high-DPI screens.
- Play on through what comes after the loop when a note is let go, for sounds with an attack, a loop and a release.
- Read which interpolation a sound is meant for from the file itself, as a number: 0 for steps, 1 for straight, 2 for smooth, with room for more. The `smpl` chunk of a WAV has space at its end for a sampler's own data.
- A built-in FLAC reader, so that FLAC plays on N editions of Windows without the Media Feature Pack.
- Open `.brr` and `.dmc` files, the SNES's and NES's own samples. Both are already decoded for the console modes. Neither says its rate or root note, and a `.dmc` can't say whether it loops, so those need a sensible guess and a way to change it.

## Not planned

- Changing sounds or saving anything beside them, such as loop points, root notes or an envelope per sound. SampCheck is for listening.
- Sequencing, effects, plugin versions, or becoming a full sampler.
- Holding a note across a change of file.

## Decided

- MIT license.
- Windows only for now.
- One tiny exe with no dependencies, built with the compiler that ships with Windows.
- Versions follow semver. The number in the source is the next release, and builds on the way to it are numbered `1.1.0-dev.7` and so on. After a release, raise it: the middle number for new features, the last for fixes only. It is set in `src/MainForm.cs` and `src/app.manifest`. Every user-visible change gets a line in CHANGES.md.
- Windows decodes FLAC, MP3, M4A, AAC and WMA. WAV, AIFF and Ogg Vorbis have their own readers in `src`.
- A picked loop plays at its root note for 2 seconds after its attack. Anything without a loop, or with a play count, plays to its end.
- `tests/run.sh`, from Git Bash, runs the tests.
- Before a release, `tools/midi-names.ps1` brings the MIDI device names up to date.
- Every release has an Inno Setup installer and a standalone zip. GitHub Actions builds and tests both on each push. To release, put the date in CHANGES.md and push a tag such as `v1.0.0`. That drafts a release with both attached and its section of CHANGES.md as the notes, to check and publish by hand.
