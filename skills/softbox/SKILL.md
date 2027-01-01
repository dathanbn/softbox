---
name: softbox
description: Turn the user's Windows monitors into a light with the Softbox app. Use when they ask to light up a screen, make a monitor a key light, fill light or ring light, set a color temperature such as 2700K, turn that light off, or turn the screens off while the computer keeps working.
---

Softbox is a Windows tray app controlled by running its exe. A second run passes the command to the copy already open.

1. Find it: `(Get-Process Softbox -ErrorAction SilentlyContinue).Path`. If it isn't running, look for `Softbox.exe` in Downloads, Desktop and Programs. If it isn't there, point the user to https://github.com/dathanbn/softbox/releases/latest and stop.
2. Run one command with `Start-Process`, so you don't wait on the app:

```powershell
Start-Process "<path>\Softbox.exe" 'on --kelvin 2700 --until-mouse'
```

Commands: `on`, `off`, `toggle`, `screens-off`, `open` (shows the panel), `quit`.

`screens-off` (1.2 or later) turns every monitor off without sleeping, so long jobs keep running. Any mouse or key input brings them back. Never turn screens off with SC_MONITORPOWER instead: on many laptops it puts the computer to sleep.

| Option | Meaning |
|---|---|
| `--kelvin 2000-9000` | White light. 2700 is a warm bulb, 5600 is daylight |
| `--color "#RRGGBB"` | Colored light, shown exactly. Dark codes give less light unless you add `--brightness 100` |
| `--brightness 1-100` | Percent |
| `--screen 2`, `--screen 1,2`, `--screen all` | Which monitors, numbered left to right |
| `--ring 5-45`, `--full` | Ring around the edge with that width, or the whole screen |
| `--until-mouse`, `--stay` | Off when the mouse touches the light, or stay until told |

Settings are remembered, so pass only what the user asked to change. Tell them how to turn it off: move the mouse onto the light, or press Ctrl + Alt + L.
