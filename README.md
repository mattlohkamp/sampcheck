# SampCheck

Soooo let me guess, you've been hoarding sample files and you have no idea which ones are any good? It happens to the best of us.

Just open your hoard in SampCheck, click through the files, configure your ADSR envelope, noodle around on the keyboard (or a MIDI device if you'd prefer) and hear what all these miscellaneous .wav files sound like, without the overhead of launching your whole DAW.

**[Download the latest version](https://github.com/mattlohkamp/sampcheck/releases/latest)** for Windows 10 or 11.

![A folder tree of samples, with marks on the files that have a root note or a loop](docs/files.png)

- Comes with a few tiny demo loops, so there's something to play with right away.
- SampCheck uses the loop points and root note saved in your samples (or loops the whole file). Forward, ping-pong and backward loops all play the way they're meant to, or you can try a different one.

  ![A waveform with its loop highlighted, next to the file's details](docs/waveform.png)

- Choose how tiny low-rate samples are played/interpolated, from nice smooth sines, to soft and SNES-ish, to crunchy/gritty hard steps.
- Hit play to hear a sound go on until you stop it. The stop button (or Esc) cuts everything, stuck MIDI notes included.
- Watch the playhead run through the waveform and spin around the loop.
- Zoom in with the mouse wheel and drag to look around, right down to the single samples.
- You can click and drag a standard ADSR envelope or tweak the values manually, and bend the attack, decay and release by the dots on their lines.

  ![An ADSR envelope with draggable points](docs/envelope.png)

- Hear how a sample would come out on a SNES or a NES, and whether its loop would survive the trip.
- Play it poly, or mono with a glide between notes.
- Click the file name to get back to something you played earlier.
- It opens right where you left off: same folders, same sound, same window.
- Open folders update automatically if you change them outside of SampCheck.
- Right-click any folder in Windows and pick "SampCheck Here" to start listening.
- Supports dark mode! (and light mode, you sickos)

  ![SampCheck in dark mode and light mode, side by side](docs/themes.png)

- Available as a normal install, or a portable version.
- Supports WAV, AIFF, FLAC, OGG, MP3, M4A, AAC and WMA files.

## Thanks

SampCheck learned a lot from other people's work, mostly for the NES and SNES modes. Greetz to:

- [FamiTracker](http://famitracker.com/) by Jonathan Liss, and [Dn-FamiTracker](https://github.com/Dn-Programming-Core-Management/Dn-FamiTracker), which carries it on
- [NSFPlay](https://bbbradsmith.github.io/nsfplay/) by Brezza and Brad Smith
- Everyone who writes the [NESdev](https://www.nesdev.org/wiki/Nesdev_Wiki), [SNESdev](https://snes.nesdev.org/wiki/SNESdev_Wiki) and [Super Famicom Development](https://wiki.superfamicom.org/) wikis
- The volunteers behind the [USB ID list](http://www.linux-usb.org/usb-ids.html), which gives MIDI keyboards better names

They didn't make SampCheck, so any bugs are mine.
