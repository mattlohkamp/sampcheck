# Changes

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [1.2.0] - 2026-12-29

### Added

- Open folders keep themselves up to date. Files that are added, removed, renamed or changed by other programs show up in the list within a second or so, without a refresh.
- Drives appear and disappear in the list as you plug them in and take them out.
- If the loaded sound changes on disk, SampCheck loads the new version by itself, even in the middle of a note.
- The waveform shows where each note is playing, including as it goes round the loop. You can turn this off under Options.
- Zoom into the waveform with the mouse wheel or the magnifying glass in its corner, which replaces "View". Drag it, use the scroll bar, scroll sideways or hold Shift with the wheel to move along. Every file starts out fitted to the window, and "Fit loop" is what "Loop only" was.
- Ping-pong and backward loops play the way the file says. They used to play forward. To try any of the three on any loop, or on the whole file, press the loop button beside the play button. The cross goes back to what the file says.
- A loop that the file says to play a number of times plays that often, and then the rest of the file. It used to go on forever, and still does if you choose the loop type yourself.
- If the sound or folder you had open last time is gone, SampCheck starts in the nearest folder that still exists.
- "Show hidden and system folders" under Options. It is off unless you turn it on.
- A bubble at the end of the loop shows its play count, if the file has one. It is only an outline while you have the loop set to something else.
- Hold the middle mouse button on the folder list and move the mouse to scroll any way, like on a web page. A quick click scrolls until you click again.
- The envelope is drawn as high as the volume, and dragging the attack point up or down sets the volume.
- Attack, decay and release can each be bent by dragging the dot in the middle of their line, and a right click on it makes the line straight again. This replaces "Curved fades", and the attack was always straight before.
- Pick the playback device at the bottom right. SampCheck follows the Windows default unless you do, and also while the one you picked is unplugged.
- The details always show the loop type, forward included.
- A light theme. SampCheck goes light or dark with Windows, right away if you switch, or you can pick one under Options, Theme. Contrast themes are followed too.
- A play button in the corner of the waveform. It plays until you stop it, and turns into a stop button whenever anything is sounding, which silences everything at once. Esc still does the same.

### Changed

- "Collapse" and "Play when picked" are above the folder list, which goes all the way up. The path box is above the waveform.
- "Collapse all" is now "Collapse", and leaves the folders open that lead to the loaded sound.
- The envelope's sliders are gone, as the graph does the same. Its number boxes are above the graph now, and volume has one beside them. The file name, the loop settings and what was "Between samples" are over the corners of the waveform, which is bigger for it.
- The folder list has Windows' folder icons, closed or open, in place of the arrows. Click an icon or double-click a name to open or close a folder.
- The octave is a number box like the one for transpose, and goes from -9 to +9.
- The waveform, the details and the envelope are one pane.
- The details only have a scroll bar when they don't fit.
- The Go button is gone: press Enter in the path box. Its right-click menu has "Paste and go", which also takes a file or folder copied in Explorer.
- The Browse and Options buttons are icons: an open folder and a gear. The path box has no label, since it shows files as well as folders.
- Buttons, boxes and menus are drawn by Windows or look the way Windows draws them, in light and dark.
- The bottom of the window has two parts: on the left what SampCheck is doing or what went wrong, and on the right the last MIDI note, the playback device, its rate and the buffer. An error no longer hides the playback details.

### Fixed

- SampCheck never gets in the way of other programs using your files. A folder opened with "SampCheck Here" couldn't be renamed or deleted until SampCheck was closed, and a sound couldn't be changed or deleted while it was loading.
- With several SampCheck windows open, the MIDI device belongs to the one you used last. The first one used to keep it, or they all played at once.
- An "&" in a file name shows up in the title and at the bottom of the window.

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
