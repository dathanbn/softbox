# Softbox: turn your monitors into lights

![A desk seen from behind, with two monitors used as lights by Softbox: off, 2700K warm white, 5600K daylight and the blue hex color #3478F6](docs/hero.jpg)

Softbox is a free Windows app that uses your monitors as a ring light or key light for video calls, webcam recordings and streams. Pick any warmth or color, and your face is lit by the screens already on your desk. It lives in the tray, next to the clock.

**[Download Softbox for Windows](https://github.com/dathanbn/softbox/releases/latest/download/Softbox.exe)**&ensp;·&ensp;[Watch the 20-second video](https://github.com/dathanbn/softbox/releases/latest/download/softbox-launch.mp4)&ensp;·&ensp;[All releases](https://github.com/dathanbn/softbox/releases)

## Get started

1. Download `Softbox.exe` and open it. It's one small file with nothing to install, for Windows 10 (2004 or later) and Windows 11.
2. Click the little monitor by the clock. If you don't see it, look behind the **^** arrow and drag it out.
3. Turn on the switch at the top, or press **Ctrl + Alt + L** from anywhere.

The app isn't code-signed, so Windows may warn you the first time. Choose **More info**, then **Run anyway**.

## Any white, any color

<img src="docs/panel.png" alt="Softbox panel set to 2700K white, with a warm to cool picker and a brightness slider" width="348" align="top"> <img src="docs/panel-color.png" alt="Softbox panel set to hex color #3478F6, with a color picker, hex code box and saved colors" width="348" align="top">

- **Color temperature** from 2000K to 9000K. Point anywhere from warm to cool, or click 2700, 3200, 4300 or 5600.
- **Any color.** Pick it from the color box or type a hex code. Save the ones you like; right-click a saved color to remove it.
- **Extra brightness.** Softbox turns the monitor's own brightness up while it's lit, then puts it back. This needs a laptop screen or a monitor with DDC/CI.

## A ring light that leaves room to work

![A desk with one monitor showing a warm ring of light around its edge and a second monitor lit solid blue](docs/ring.jpg)

- **Full screen or a ring** around the edge, so you can still see what's in the middle.
- **Each monitor** has its own switch. Leave **Sync** on to change them together, or turn it off and click a monitor to give it its own light.
- **Hidden from screen recordings**, so you can light yourself and capture the same screen.
- **Goes away when the mouse touches the light.** Moving on an unlit monitor is fine, and you can turn this off.

## Screens off, computer on

**Turn screens off** is at the bottom of the panel and in the tray icon's right-click menu. Every monitor goes dark, and downloads, renders and other long jobs keep running. Move the mouse or press a key to bring them back.

Softbox does this with Windows' own screen timer, because on many laptops switching the screens off directly also puts the computer to sleep. Keep a laptop plugged in for overnight jobs, and don't close the lid unless Windows is set to ignore it.

## Stream Deck, scripts and Claude

Everything works from the command line too:

```powershell
Softbox.exe on --kelvin 2700 --brightness 80
Softbox.exe on --screen 2 --color "#3478F6"
Softbox.exe toggle
```

| Command or option | What it does |
|---|---|
| `on`, `off`, `toggle` | Control the light |
| `screens-off` | Turn every monitor off and keep the computer awake |
| `open`, `quit` | Open the panel or close the app |
| `--kelvin 2000-9000` | Set the warmth |
| `--color "#RRGGBB"` | Set an exact color |
| `--brightness 1-100` | Set the brightness |
| `--screen 1,2` or `all` | Choose the monitors |
| `--ring 5-45`, `--full` | Ring thickness, or the full screen |
| `--until-mouse`, `--stay` | Turn off on mouse contact, or stay on |

To ask Claude Code for "a 2700K light until I move the mouse", copy [`skills/softbox`](skills/softbox) into `~/.claude/skills`.

## Questions

**Can a monitor replace a ring light?**
For a webcam at a desk, often yes. A bigger, brighter screen closer to your face works best. It won't match a studio light from across the room.

**Why does my color look dim?**
A hex code shows exactly as written, so a dark color gives less light. Raise the brightness slider, or add `--brightness 100`, for full power in the same hue.

**Is the color temperature accurate?**
It's approximate, since every monitor shows color a little differently. Night light and HDR will shift it.

**Does it send anything online?**
No. Softbox never connects to the internet.

**Why did my screens stay on?**
Another app is asking Windows to keep them on, usually a playing video or a call. Pause it and try again.

**Is there a Mac version?**
No, Softbox is for Windows only.

## Build it yourself

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This uses the compiler that comes with Windows. Add `-Tools` for `dist\studio.exe`, which runs the checks (`checks` and `windows`).

[MIT license](LICENSE). The pictures of the desk and its occupant are 3D renders, lit only by the two monitors and a little moonlight.
