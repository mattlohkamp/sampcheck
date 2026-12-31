# SampCheck

Aw, you've been hoarding sample files and now you have no idea which ones are any good? Yes yes it happens to the best of us.

You can just pop your hoard open in SampCheck, play them back, configure your ADSR envelope, noodle around on the keyboard (or a MIDI device if you'd prefer) and hear what all these miscellaneous .wav files sound like. No DAW needed.

This is Free Open Source Software! (FOSS) - **[Download the latest version here on github](https://github.com/mattlohkamp/sampcheck/releases/latest)**

(Windows install, or a portable version. other OSes coming never maybe)

---

## Sample Playback

SampCheck uses the loop points and root note saved in your samples (or loops the whole file). Forward, ping-pong and backward loops all play the way they're meant to, or you can try a different one.

![A waveform with its loop highlighted, next to the file's details](docs/waveform.png)

Choose how tiny low-rate samples are played/interpolated, from nice smooth sines, to soft and SNES-ish, to crunchy/gritty hard steps - you can even simulate what DPCM playback on an NES might sound like!

![The same tiny triangle wave twice: a smooth curve, and a staircase of hard steps](docs/interpolation.png)

Hit play to hear a sound go on until you stop it. The stop button (or Esc) cuts everything, stuck MIDI notes included.

Zoom in with the mouse wheel and drag to look around, right down to the single samples.

You can click and drag a standard ADSR envelope or tweak the values manually, and bend the attack, decay and release by the dots on their lines.

![An ADSR envelope with draggable points](docs/envelope.png)

(Turn off polyphony to glide between notes.)

---

Supports dark mode! (and light mode, you sickos)

![SampCheck in dark mode and light mode, side by side](docs/themes.png)

Right-click any folder in Windows and pick "SampCheck Here" to start listening - supports WAV, AIFF, FLAC, OGG, MP3, M4A, AAC and WMA files.

(depending on your windows version you might have to [download the free Media Feature Pack from Microsoft](https://support.microsoft.com/help/3145500))

---

## Credits

Other people figured this stuff out for me:

- [FamiTracker](http://famitracker.com/) by Jonathan Liss (and its successor [Dn-FamiTracker](https://github.com/Dn-Programming-Core-Management/Dn-FamiTracker))
- [NSFPlay](https://bbbradsmith.github.io/nsfplay/) by Brezza & Brad Smith
- [NESdev](https://www.nesdev.org/wiki/Nesdev_Wiki), [SNESdev](https://snes.nesdev.org/wiki/SNESdev_Wiki) and [Super Famicom Development](https://wiki.superfamicom.org/) 
- "Better MIDI Device Names" option relies on the [USB ID list](http://www.linux-usb.org/usb-ids.html)
