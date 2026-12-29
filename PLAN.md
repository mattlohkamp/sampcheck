# SampCheck plan

**Goal:** a small Windows app for rapidly auditioning looped samples: pick a file, shape an envelope, play it by MIDI or keyboard.

See the README for what works today.

## Next

1. Detect the pitch of short loops that have no saved root note, and mark it as detected.
2. Check for updates once a day, with a switch under Options. The installed version can download and run the new installer. The standalone version links to the download page.
3. Play stereo files in stereo.

## Then

- Output device picker.
- Keep high sample rates affordable: 8 notes from a 192 kHz file, two octaves up, took about 60% of the available time.
- Make the note keys follow their physical position, whatever the keyboard layout.
- Test on Windows without the Media Feature Pack (N editions), which FLAC, MP3, M4A, AAC and WMA depend on, and on high-DPI screens.

## Later

- A few simple waveforms as demo sounds.
- Pan and zoom in the waveform.
- A lowpass filter with its own envelope, so a loop can mellow as it fades.
- A small set of effects: tremolo, vibrato, panbrello and portamento, with per-effect envelopes.
- Save an envelope per sound, in a small text file beside the sample. SFZ is a candidate, since other samplers read it.
- Edit and save loop points and root note.

## Not planned

- Sequencing, plugin versions, or becoming a full sampler.
- Holding a note across a change of file.

## Decided

- MIT license.
- Windows only for now.
- One tiny exe with no dependencies, built with the compiler that ships with Windows.
- Versions follow semver. The number in the source is the next release, and builds on the way to it are numbered `1.1.0-dev.7` and so on. After a release, raise it: the middle number for new features, the last for fixes only. It is set in `src/MainForm.cs` and `src/app.manifest`. Every user-visible change gets a line in CHANGES.md.
- Windows decodes FLAC, MP3, M4A, AAC and WMA. WAV, AIFF and Ogg Vorbis have their own readers in `src`.
- A picked loop plays at its root note for 2 seconds after its attack. Anything without a loop plays to its end.
- `tests/run.sh`, from Git Bash, runs the tests.
- Every release has an Inno Setup installer and a standalone zip. GitHub Actions builds and tests both on each push. To release, put the date in CHANGES.md and push a tag such as `v1.0.0`. That drafts a release with both attached and its section of CHANGES.md as the notes, to check and publish by hand.
