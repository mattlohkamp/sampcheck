# SampCheck plan

**Goal:** a small, no-install Windows app for rapidly auditioning looped samples: pick a file, shape an envelope, play it by MIDI or keyboard.

See the README for what works today and its current limits.

## Next: auditioning

- Play a sample when it is selected.
- Play stereo files in stereo.
- Load files in the background, so large ones don't freeze the window.
- Keep high sample rates affordable: 8 notes from a 192 kHz file, two octaves up, took about 60% of the available time.
- Make the note keys follow their physical position, whatever the keyboard layout.

## Before the first release (0.1)

- Test with a real MIDI keyboard, high-DPI screens and other PCs.
- Move settings to the user's AppData folder when the app's own folder is read-only.
- Output device picker.
- Check that the name isn't already taken.
- Add a screenshot and a changelog.
- Ship only simple waveforms as demo sounds.
- Build and test each release automatically, then attach the exe as a zip.
- Say in the README that Windows may warn about an unsigned download.

## Later

- Other common audio formats.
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
