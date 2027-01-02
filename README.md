# Let There Be Light

A brightness slider for every screen on Windows, behind one sun icon next to the clock.

![The Horizon theme](site/media/horizon-dark.webp)

[Download the installer](https://github.com/A-Shalchian/let-there-be-light/releases/latest/download/LetThereBeLight-Setup.exe) or see the [website](https://light.itsarash.dev).

## What it does

- Sets the brightness of laptop screens and external monitors. External monitors need DDC/CI, which is usually on in the monitor's own menu.
- Rename or hide a screen in settings, or give it a lowest and highest level.
- Shows screens that do not answer, with a Retry button and the reason: HDR, a USB dock, a missing driver, Remote Desktop, or DDC/CI that is probably off. A report you can copy helps when you ask for help. It includes the last crashes of the app and leaves out your user name, the computer name, file paths, serial numbers, and the names you gave your screens.
- Click the sun to open the sliders, or scroll over it to change every screen. Changes to every screen keep the difference between them.
- Click the number on a slider to type an exact level.
- On Windows 11, the installer keeps the sun next to the clock. You can turn that off in the installer, the settings or the right click menu.
- Turn on keyboard shortcuts in settings to change every screen from any app. A third shortcut can open and close the sliders.
- The sliders work from the keyboard and with a screen reader. Tab moves between the parts. An arrow key changes a level by 5, or by 1 with Shift. Page Up and Page Down change it by 20. Home and End go to 0% and 100%. A number key sets that level: 4 is 40% and 0 is 100%. Enter lets you type a level.
- The brightness keys on a laptop move your monitors too.
- Puts a screen back to its level when it loses it after sleep, or when you plug in or unplug the charger of a laptop.
- Auto brightness fades between a day level and a night level at times you set, or at sunrise and sunset in the city you pick. The app works those times out by itself, without the internet. Night can wait until a time you pick. It goes by the clock, not by the light in the room, and waits while a game or a presentation fills the screen.
- Six themes, each dark or light, and 16 tray icons. In high contrast mode it uses your Windows colors.

The installer is about 330 KB. It is not code signed, so Windows may show a warning.

## Commands for scripts

The app takes commands from a script or a shortcut while it is running:

```powershell
$light = "$env:LOCALAPPDATA\Programs\LetThereBeLight\LetThereBeLight.exe"
& $light --set 40 | Out-Host
& $light --set +10 | Out-Host
& $light --set 40 --screen "DELL" | Out-Host
& $light --auto on | Out-Host
& $light --list | Out-Host
```

`| Out-Host` makes PowerShell wait for the answer. `--screen` takes the name of a screen or a part of it. The exit code, in `$LASTEXITCODE`, is 0 when the command worked, 1 when it did not, and 2 when the command is wrong. If the names of your screens are not in English letters, run `[Console]::OutputEncoding = [Text.Encoding]::UTF8` first. Only your own Windows account on this PC can send commands.

## Build it

You need Windows 11 and the .NET 9 SDK.

```powershell
.\build.ps1
```

The installer ends up in `dist`. `tests\ui.ps1` tests the app on your real screens and puts the brightness back afterwards.

## License

The code is free to use, change and share under the [MIT license](LICENSE).
