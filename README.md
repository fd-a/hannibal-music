# Hannibal Music

A photoreal vinyl turntable that lives on your desktop and plays your music.

![The tonearm drops, the record spins, then the arm is dragged to seek](docs/demo.gif)

![Hannibal Music living on a Mac desktop](docs/desktop.png)

![Double-click the engraving to put your own text on the plate](docs/engraving.png)

Press start and the tonearm lifts, swings over and drops onto the record before the song starts. Stop it and the arm returns to its rest while the platter slows down.

| | macOS | Windows |
|---|---|---|
| Status | **v1.0.0** | **Beta: not yet tested on a real Windows PC** |
| Players | Spotify, Apple Music | Spotify (and any app that shows in Windows' media controls) |
| Volume slider | Spotify / Music volume | That app's own volume in the Windows Volume Mixer |

## Features
- **Start / stop**: the start-stop button, or a click on the record, plays and pauses.
- **Tonearm**: it follows the song across the record. Drag it to any spot to jump there, or drop it on its rest to stop.
- **Volume**: the pitch slider on the right sets the player's volume.
- **Previous / next**: move the pointer over the turntable and arrows appear under the title.
- **Album art**: the current cover is printed on the record label, in color or in black & white (right-click menu).
- **33 / 45**: switch the platter speed. Visual only.

The turntable sits just above the wallpaper, under your windows. Its window is only as big as the turntable, so clicks everywhere else reach the desktop as usual.

## Resource use (macOS)
Measured on a MacBook Air (Apple silicon) over 60 seconds with Activity Monitor's tools (`top`), song playing:

| Process | CPU | Energy impact |
|---|---|---|
| Hannibal Music | 1.9% | 5.7 |
| WebKit helpers (page rendering) | about 1.6% | about 2.4 |

When nothing is playing it uses 0% CPU. Memory: about 19 MB for the app plus the shared WebKit page process. Most of the cost while playing is the record spinning at 60 frames per second.

## Install

### macOS 13 or later
1. Download `Hannibal-Music-macOS.zip` from [Releases](../../releases), unzip it and move **Hannibal Music.app** into Applications.
2. Double-click the app. Because Hannibal Music is not notarized by Apple, macOS stops it the first time with a message like **"Hannibal Music" Not Opened**, saying Apple could not verify it is free of malware. Click **Done** (not Move to Trash).
3. Open **System Settings › Privacy & Security** and scroll down to the **Security** section. You will see a line saying Hannibal Music was blocked. Click **Open Anyway**, enter your Mac password, then click **Open** in the message that appears.
4. That's it: from now on it opens normally. You only do this once, and there is no need to turn off any of your Mac's protection.
5. When macOS asks to let Hannibal Music control Spotify or Music, click **Allow**.

> Why the warning? Apple notarization needs a paid Apple Developer account, which this free project does not use. The full source code is in this repository, so you can read it or build the app yourself (see *Build from source*).


### Windows 10/11 (beta)
1. Download `Hannibal-Music-Windows-win-x64-beta.zip` (most PCs) or `…-win-arm64-beta.zip` (ARM PCs and Windows on Apple silicon virtual machines).
2. Unzip and run `HannibalMusic.exe`. SmartScreen may warn because the app is not signed: **More info › Run anyway**.
3. Needs the Microsoft Edge WebView2 Runtime, which Windows 11 already includes.


## Right-click menu
Right-click the turntable (on Mac and Windows):

- **Move**: drag the turntable anywhere on the screen. It stays there, even after a restart.
- **Album art**: choose **Color** (default) or **Black & white** for the cover on the record. It changes right away and is remembered.
- **Edit engraving…**: put your own text on the plate (up to 24 characters, Arabic and English). Leave it empty to show nothing. You can also double-click the engraving.
- **Start at login**: open Hannibal Music automatically when you log in. Click again to turn it off.
- **Quit Hannibal Music**: close it.

## Build from source
- macOS app (Xcode Command Line Tools): `./macos/build.sh`
- Windows app (.NET 8 SDK, builds on macOS, Linux or Windows): `./windows/build.sh`, or `RID=win-arm64 ./windows/build.sh`

Everything is written to `build/`.

## Project layout
- `player/`: the turntable itself, shared by both apps. `index.html` handles layers, animation and input, `physics.js` the platter and tonearm motion, `config.js` all measurements, `spotify.js` the bridge to the app.
- `macos/`: Swift app (`main.swift`) with a borderless desktop-level window, and `nowplaying.sh`, which reads what's playing through AppleScript.
- `windows/`: C# app (`Program.cs`) using WebView2 for the page, Windows media controls for now playing, and Core Audio for per-app volume.

## Security notes
- Song titles and artist names are HTML-escaped before they are shown. They are never placed into AppleScript or any other command.
- The page can only send five commands (play/pause, next, previous, seek, volume). Seek and volume values are checked as numbers in a fixed range.
- Album art is only accepted as an `https://` link or an inline JPEG/PNG.
- On Windows the page can't navigate away, open windows, or show developer tools.

## Images and license
See [ASSETS.md](ASSETS.md) for where the turntable images come from. The code is under the MIT license, see [LICENSE](LICENSE).

---

Created by FADI ALRAMLAWI, built with Claude Code.
