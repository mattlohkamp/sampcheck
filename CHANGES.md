# Changes

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [1.3.0] - Unreleased

### Added

- Click the name of the open sound for a list of the ones you played recently. Under Options, choose whether SampCheck remembers the list, forgets it on close or never keeps one.
- A few demo loops to play with, in SampCheckSamples at the top of the folder list.
- Hear a sound as it would be on a SNES: pick "Gaussian (SNES BRR)" from the interpolation list. The details show its size there, and whether its loop fits. The file itself never changes.
- Hear a sound as it would be at best on the NES: pick "NES DPCM" from the same list. Every key gets its own sample at full speed, imported the way FamiTracker does it. It plays one note at a time, unless you unlock that under Options. There is no glide, and the envelope sounds as if it were baked into the samples. Click the loop button to choose between notes that hold, one sample of up to a second, and just the loop without its attack. Notes below the details say what had to give, such as a loop that is too long.
- Mono, next to the MIDI settings: plays one note at a time, and slides between notes you hold together. Set how long the glide takes, or 0 for none.
- More kinds of interpolation: Gaussian, much like the SNES, plus Cubic and Cosine. Amiga style and Clean steps take extra processing, so turn them on under Options first.
- SampCheck opens where you left it: the same size and place, maximized or not, with the same folders open, and the folder list and waveform showing the same part.
- "Dynamic sample rate", under Options, is experimental. Turn it on if high notes crackle, mostly with 96 or 192 kHz files. It takes some extra memory.

### Changed

- The loop in the waveform is grey while it isn't used.
- "Use better MIDI device names", under Options, adds the brand and model to names like "USB O2". It is experimental, and off unless you turn it on. The list of devices is now only as wide as it needs to be.
- Close the open sound with "<no sample>", at the bottom of the list under its name.
- The path box has an x to clear it, and turns red for a moment when a path can't be opened.
- Tab to a number to select it, so you can type one value after another.
- Poly/mono, transpose and octave sit right next to the MIDI settings.
- The list of interpolation goes from the softest to the crunchiest.
- On N editions of Windows, the message about the missing Media Feature Pack says where to get it.

### Fixed

- The note keys keep their piano shape on every keyboard layout, such as German or French. The octave keys are always the two to the right of the 0.

## [1.2.0] - 2026-12-29

### Added

- Light theme. Follows Windows, or pick one under Options.
- Play/stop button on the waveform. Stop silences everything.
- Playheads show where each note is in the waveform.
- Zoom and pan the waveform with the mouse wheel and by dragging.
- Ping-pong and backward loops, and loops that play a set number of times. The loop button lets you try other loop types.
- Bend the attack, decay and release by dragging the dots on their lines. Right-click a dot to straighten it.
- Drag the attack point up or down to set the volume.
- Choose your playback device at the bottom of the window.
- The folder list updates itself when files, folders or drives come and go.
- The loaded sound reloads itself when the file changes.
- Hold the middle mouse button to scroll the folder list.
- "Paste and go" when you right-click the path box.
- Option to show hidden and system folders.

### Changed

- New layout, with more room for the waveform and the folder list.
- The envelope sliders are gone. Drag the graph or type in the boxes.
- "Curved fades" is replaced by the bendable lines.
- The folder list has folder icons instead of arrows.
- "Collapse all" is now "Collapse", and keeps the loaded sound's folders open.
- The Go button is gone. Press Enter instead.
- Octave goes from -9 to +9.
- If your last folder is gone, SampCheck opens the nearest one that's still there.

### Fixed

- SampCheck no longer stops you from renaming, moving or deleting files and folders it has open.
- With several windows open, MIDI only plays in the one you used last.
- File names with an "&" show up correctly.

## [1.1.1] - 2026-12-28

Safer updates. All three of these needed something harmful to be on the PC already.

### Security

- An update can't be swapped for something else between being checked and being run.
- An install for everyone never runs the uninstaller of a copy that is just for you, because other programs could have tampered with it. It tells you about that copy instead.
- Windows' own DLLs are only loaded from Windows, never from the folder SampCheck is in or the one it opens.

### Fixed

- Updating leaves any other copy of SampCheck alone. It used to remove it without asking.

## [1.1.0] - 2026-12-28

### Added

- Stereo files play in stereo, and the waveform shows left above right. Files with more than two channels still play as mono.
- "Use the detected note when the saved root is C4 and sounds wrong", under Options. Many programs save C4 when nobody has set a root note. It is off unless you turn it on.
- Short loops and single-cycle files with no saved root note play in tune: their pitch is detected, and marked "(detected)" in the details. A saved root note wins, unless you turn on the option above.
- The details show the detected note beside a saved one, in place of the old "Loop pitch" and "Nearest note", which were wrong for loops of more than one cycle.

- "Collapse all" in the file list's right-click menu.
- "Allow file editing" under Options. Turn it off and nothing in the list can be renamed, deleted or pasted by accident. Copying and dragging out still work.

### Changed

- "Browse" opens the full Explorer window, where you can pick a sound file or a whole folder.
- "Check for updates" opens a dialog that shows the answer, the download and anything that goes wrong. It used to appear at the foot of the window.
- When the daily check finds a new version, the link is at the top, next to Options.
- MIDI has its own on/off checkbox, in place of "(none)" in the device list.
- The octave is a box in the MIDI row, from -5 to +5. It used to be two buttons at the bottom.
- Transpose and octave both work for MIDI and for the computer keyboard. Transpose used to be only for MIDI, and octave only for the keyboard.

## [1.0.0] - 2026-12-28

The first release.

### Added

- Browse folders and play samples by MIDI, computer keyboard or on-screen piano.
- Samples play as you pick them. Loops are held for two seconds. "Play when picked" turns this off.
- WAV, AIFF, FLAC, OGG, MP3, M4A, AAC and WMA files.
- Loop points and root notes from WAV and AIFF files, and loop tags from OGG files.
- Loop the section saved in the file, the whole file, or nothing.
- Attack, decay, sustain and release envelope, with straight or curved fades.
- Waveform view and file details.
- Three ways of joining samples: smooth curve, straight lines and hard steps.
- Esc stops all sound.
- Files load in the background, so big ones don't hold up browsing.
- An installer, for everyone on the PC or just you, that can update a copy you already have.
- A standalone zip, which keeps its settings beside the exe.
- Optional "SampCheck Here" in Explorer's right-click menu for folders and drives.
- The version is shown under Options.
- An icon: a sample with a hit and a loop, under an envelope.
- Drag files out of the list, or copy, paste, rename and delete them there. Dragging always copies, and deleting uses the Recycle Bin.
- Checks GitHub for a new version once a day, which you can turn off under Options. Nothing about you or your files is sent. The installed version can update itself.
- Marks in the file list for files that store a root note or a loop.

### Known limits

- Stereo files play in mono for now.
