# SampCheck

Got a folder full of samples and no idea which ones are any good? Point SampCheck at it, arrow through the files, and hear each one as you go. Find one you like and you can play it straight away from your MIDI keyboard, or just your computer keyboard.

It's especially handy for looped samples. Loops play as loops, at the right pitch, with an envelope you can shape to hear how a sound might work as an instrument.

It's one tiny Windows program, and it doesn't need anything else to run. Install it, or just keep the exe wherever you like.

## What you get

- **Quick browsing.** Pick a file and it plays. Pick another and it moves on.
- **Play it like an instrument.** Use a MIDI keyboard, your computer keyboard or the on-screen piano, with chords and sustain pedal.
- **Loops that loop.** SampCheck uses the loop points and root note saved in your samples, or loops the whole file if you'd rather.
- **See what's set up.** In the file list, an orange note marks files with a saved root note, and a green ring marks files with a loop.
- **An envelope you can drag around.** Set attack, decay, sustain and release, and hear the difference as you play.
- **Right there in Explorer.** Turn on "SampCheck Here" and you can right-click any folder to start listening. It's in the installer, and under Options in the app.
- **A good look at the sound.** See the waveform and loop, plus the length, pitch, format and tags.
- **Smooth or crunchy.** Choose how tiny low-rate samples are played, from clean to gritty and stepped.

It opens WAV, AIFF, FLAC, OGG, MP3, M4A, AAC and WMA files.

## Keys

- **Up and down arrows:** browse
- **Z row and Q row:** play notes, laid out like a piano, with black keys on the row above
- **- and =:** octave down and up
- **Esc:** stop all sound

## Getting it

The first release is on its way, in two flavours:

- **Installer:** adds SampCheck to your Start menu. Choose where it goes, and whether it's for everyone or just you (which needs no admin rights).
- **Standalone:** a zip with just the exe. Unzip it anywhere, even a USB stick, and it keeps its settings beside it.

Until then you can build it yourself on any 64-bit Windows 10 or 11 PC: download this repo and double-click `build.cmd`. You don't need any developer tools.

SampCheck is still young. Stereo files play in mono for now, and effects are planned. [CHANGES.md](CHANGES.md) has what's new and [PLAN.md](PLAN.md) has what's coming. Found a problem or have an idea? [Open an issue](https://github.com/mattlohkamp/sampcheck/issues).

Free and open source under the [MIT license](LICENSE).
