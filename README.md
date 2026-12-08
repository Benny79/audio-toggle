# AudioToggle

Switches Windows audio to a headset when it's powered on and back to the speakers when it's off.
G1 on a Logitech G keyboard lights **green** on the headset and **red** on the speakers. A sound plays on the device you
switched to. A small tray app has a status window, and an Update button pulls new versions from this repo.

Built for a Logitech G915 + PRO X 2 LIGHTSPEED, but any per-key-RGB G keyboard and any two playback devices work.

## Install

1. Download this repo (Code → Download ZIP) into a folder, e.g. `C:\Tools\AudioToggle`.
2. Put **`LogitechLedEnginesWrapper.dll`** (x64) in that folder. It comes from Logitech's *LED Illumination SDK*
   (`Lib\LogitechLedEnginesWrapper\x64\`). Without it everything works except the G1 colour.
3. Headset power/battery uses [HeadsetControl](https://github.com/Sapd/HeadsetControl); `Install.ps1` downloads its portable exe automatically
   (or drop `headsetcontrol.exe` in the folder yourself).
4. In Windows PowerShell:
   ```
   cd C:\Tools\AudioToggle
   powershell -ExecutionPolicy Bypass -File .\Install.ps1
   ```
   This builds `AudioToggle.exe`, creates `AudioToggle.ini`, starts the app and adds it to your Startup folder.

## G HUB setup

- G HUB **Settings** → enable **Allow games & applications to control illumination** (for the G1 status light).

## Using it

- Audio follows the headset's power automatically (delays and on/off in **Settings**).
- Tray → *Toggle now* or the window's **Switch** button switches manually.
- **Double-click the tray icon** to open the window: current output, what it would switch to, a Switch button,
  headset power, and version / Update.
- Settings live in `AudioToggle.ini` (device names, colours, sounds, auto-switch delays). Edit, then tray → *Restart*.
- `AudioToggle.log` records what happened if something misbehaves.

## Update / uninstall

- Window → **Update** (or run `Update.ps1`) downloads the latest commit and rebuilds. Your `.ini` is kept.
- Remove from startup: `powershell -ExecutionPolicy Bypass -File .\Install.ps1 -Uninstall`
