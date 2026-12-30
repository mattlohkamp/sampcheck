# Changes

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- Open folders keep themselves up to date. Files that are added, removed, renamed or changed by other programs show up in the list within a second or so, without a refresh.
- If the loaded sound changes on disk, SampCheck loads the new version by itself, even in the middle of a note.
- The waveform shows where each note is playing, including as it goes round the loop. You can turn this off under Options.
- Ping-pong and backward loops play the way the file says. They used to play forward. A new box next to the loop setting tries any of the three on any loop.
- A loop that the file says to play a number of times plays that often, and then the rest of the file. It used to go on forever, and still does if you choose the loop type yourself.
- If the sound or folder you had open last time is gone, SampCheck starts in the nearest folder that still exists.
- The details always show the loop type, forward included.

### Changed

- "Play when picked" and "Collapse all" are in a box below the folder list.
- The bottom of the window has two parts: on the left what SampCheck is doing or what went wrong, and on the right the last MIDI note, the playback device, its rate and the buffer. An error no longer hides the playback details.

### Fixed

- SampCheck never gets in the way of other programs using your files. A folder opened with "SampCheck Here" couldn't be renamed or deleted until SampCheck was closed, and a sound couldn't be changed or deleted while it was loading.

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
