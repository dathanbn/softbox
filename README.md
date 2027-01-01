# Softbox

Turn your monitors into lights for video calls and recordings. It lives in the Windows tray, next to the clock.

[![Softbox launch video](docs/video.jpg)](https://github.com/dathanbn/softbox/releases/latest/download/softbox-launch.mp4)

**[Download Softbox.exe](https://github.com/dathanbn/softbox/releases/latest/download/Softbox.exe)** for Windows 10 (2004 or later) and 11. It is one small file with nothing to install.

Open it and click the little monitor by the clock. Windows may hide new icons behind the **^** arrow; drag it out to keep it in view. The app isn't code-signed, so Windows may warn you the first time: choose **More info**, then **Run anyway**.

<img src="docs/panel.png" alt="The Softbox panel, set to white" width="348"> <img src="docs/panel-color.png" alt="The Softbox panel, set to a color" width="348">

## What it does

- **Warmth** from 2000K to 9000K, or any color by hex code or slider. Save the ones you like; right-click a saved color to remove it.
- **Each monitor** on or off, adjusted together or separately.
- **Full screen or a ring** around the edge, so you can still see what's in the middle.
- **Goes away when the mouse touches the light.** Moving on an unlit monitor is fine. You can turn this off.
- **Turns the monitor's own brightness up** while it's lit, then puts it back. Needs a laptop screen or a monitor with DDC/CI.
- **Hidden from screen recordings**, so you can light yourself and capture the same screen.
- **Ctrl + Alt + L** from anywhere. Middle-clicking the tray icon works too.

Warmth is approximate, since every monitor shows color a little differently. Night light and HDR will shift it. Softbox never connects to the internet.

## Stream Deck, scripts and Claude

```powershell
Softbox.exe on --kelvin 2700 --brightness 80
Softbox.exe on --screen 2 --color "#3478F6"
Softbox.exe toggle
```

Commands: `on`, `off`, `toggle`, `open`, `quit`. Options: `--kelvin 2000-9000`, `--color "#RRGGBB"`, `--brightness 1-100`, `--screen 1,2` or `all`, `--ring 5-45`, `--full`, `--until-mouse`, `--stay`. A color shows exactly as written, so a dark one gives less light; add `--brightness 100` for full power.

To ask Claude Code for "a 2700K light until I move the mouse", copy [`skills/softbox`](skills/softbox) into `~/.claude/skills`.

## Build it

`powershell -ExecutionPolicy Bypass -File build.ps1` uses the compiler that comes with Windows. Add `-Tools` for `dist\studio.exe`, which runs the checks (`checks` and `windows`).

MIT license.
