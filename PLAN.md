# SampCheck plan

**Goal:** a small, no-install Windows app for rapidly auditioning looped samples: pick a file, shape an envelope, play it by MIDI or keyboard.

See the README for what works today.

## Next: auditioning

- Play stereo files in stereo.
- Keep high sample rates affordable: 8 notes from a 192 kHz file, two octaves up, took about 60% of the available time.
- Make the note keys follow their physical position, whatever the keyboard layout.

## Before the first release (0.1)

- Test on Windows without the Media Feature Pack (N editions), which FLAC, MP3, M4A, AAC and WMA depend on.
- Test with a real MIDI keyboard, high-DPI screens and other PCs.
- Output device picker.
- Check that the name isn't already taken.
- Add a screenshot to the README.
- Ship only simple waveforms as demo sounds.
- Say in the README that Windows may warn about an unsigned download.

## Later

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
- Versions follow semver. The number in the source is the next release, and builds on the way to it are numbered `0.1.0-dev.7` and so on. After a release, raise it: the middle number for new features, the last for fixes only. It is set in `src/MainForm.cs` and `src/app.manifest`. Every user-visible change gets a line in CHANGES.md.
- Windows decodes FLAC, MP3, M4A, AAC and WMA. WAV, AIFF and Ogg Vorbis have their own readers in `src`.
- A picked loop plays at its root note for 2 seconds after its attack. Anything without a loop plays to its end.
- `tests/run.sh`, from Git Bash, runs the tests.
- Every release has an Inno Setup installer and a standalone zip. GitHub Actions builds and tests both on each push. Pushing a tag such as `v0.1.0` drafts a release with them attached.
