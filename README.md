# windows-visual-mac

**Make Windows 11 look like macOS**: menu bar, dock, calendar and widgets, control center, agenda, animated wallpaper and traffic-light window buttons with a genie minimize effect. Free and open source.

[Português](README.pt-BR.md) · [Changelog](CHANGELOG.md) · [Common problems](docs/problemas-comuns.md) · Instagram: [@windows.mac.look](https://www.instagram.com/windows.mac.look/)

![Desktop](docs/imagens/area-de-trabalho.png)
![Dock](docs/imagens/dock.png)
![Control center](docs/imagens/central.png)
![Agenda](docs/imagens/agenda.png)
![Traffic-light window buttons](docs/imagens/bolinhas.png)

The wallpaper in the screenshot is a video that does not ship with the project.

> Tested on a single computer so far. If you try it, please [open an issue](https://github.com/gabrieliannini-cell/windows-visual-mac/issues) and say what worked and what didn't. Ideas are welcome there too, or in the comments of [this Instagram post](https://www.instagram.com/p/DhmIGEciI8h/).

## Install

Administrator rights are only needed for the ThinkPad fan control.

1. [Download this project](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) and extract it.
2. Double-click `INSTALAR.cmd`.

It detects your computer, asks if it got it right, and offers only the parts that fit. Nothing is installed until you answer. The C# programs are compiled on your machine with the compiler that ships with Windows.

To see what it would do, run `INSTALAR.cmd -Simular`. To undo, run `INSTALAR.cmd -Desfazer`. Full guide (in Portuguese): [docs/mac.md](docs/mac.md).

## Ubuntu

There is also a version for Ubuntu 24.04 or newer with GNOME: `bash linux/instalar.sh`. It sets up the Ubuntu dock, adds traffic-light buttons, and installs a GNOME Shell extension with the widgets and the genie minimize effect. Guide (in Portuguese): [docs/linux.md](docs/linux.md).

## What you get

One program, `Mac.exe`:

- Its own Start menu: search, pinned apps (copied from the Windows one the first time), all apps, recent files and power. Opens from the dock or with the Windows key.
- A settings window: right-click the Start icon in the dock and choose "Visual Mac settings…".
- Top bar and dock. The Windows taskbar is hidden while it runs and comes back when you quit.
- Calendar with your next events, plus usage and Claude limit widgets.
- Control center (Wi-Fi, Bluetooth, brightness, volume, dark mode, media, battery, power).
- Agenda in day, week and month views; click the calendar to open it.
- Its own dock icons for 17 Windows apps (File Explorer, Settings, Notepad, Calculator and others). You can use yours, or keep the Windows ones.
- Animated wallpaper from a video of yours: right-click the empty area of the dock and choose "Animated wallpaper…".

To quit, use "Quit Visual Mac" in that same menu.

The widgets for usage, Claude limits and Google Calendar need Python from python.org (not the Microsoft Store one). For Google Calendar the installer also downloads the `tzdata` package with pip. The installer offers usage if Python is present, Claude limits if `~/.claude.json` exists, and Google Calendar (synced at each logon) if `~/Agenda/endereco.txt` exists.

On the author's computer, with the video wallpaper running and visible, it used about 7 to 15% of one core and 240 MB of memory with a 1920 px video (330 MB with a 5760 px one). After 20 seconds with the screen fully covered, the video is unloaded.

## Limits

- The dock has no notification counters.
- Night light, do not disturb and hotspot only open Windows Settings. There is no power mode switch.
- Not tested: multiple monitors, restarting Windows with this version, changing brightness, volume, Wi-Fi or Bluetooth from the control center, the power buttons, reordering the dock, any other computer.

## Optional parts

The guides are in Portuguese.

| Part | What it does | Guide |
|---|---|---|
| Bolinhas | Red, yellow and green window buttons, genie minimize effect (C#) | [docs/bolinhas.md](docs/bolinhas.md) |
| Congress wallpaper | Scripts that build a loop of the National Congress of Brazil from a video you download from Pexels | [docs/fundo.md](docs/fundo.md) |
| Touchpad gestures | Four-finger swipes and pinch for older ELAN touchpads that are not "precision" ones (C#) | [docs/gestos.md](docs/gestos.md) |
| Lid close | Hibernates when you close the lid; the fan program for some Lenovo laptops lets go at once (admin) | [docs/calor.md](docs/calor.md) |
| Cursor and sounds | macOS-style cursor and synthesized system sounds | [README.pt-BR.md](README.pt-BR.md#partes-manuais) |

**Before installing:** Bolinhas makes Win+D close the front window. Some optional parts change the registry or need administrator rights. Read the [warnings and undo steps](README.pt-BR.md#aviso-importante) first.

> **ThinkPad fan control is experimental.** It covers 2008 to 2014 models, installs a third-party signed driver (PawnIO), and has never run on a real ThinkPad. [Read this first](docs/calor.md#e-em-thinkpad).

## Coming from an older version

Version 3.0.0 no longer uses Seelen UI. The option with it stays in [version 2.0.0](https://github.com/gabrieliannini-cell/windows-visual-mac/releases/tag/v2.0.0). Both do not run together. See [how to update](docs/mac.md#vindo-da-versão-200-ou-anterior).

## Using an AI assistant

Point it to [llms.txt](llms.txt), or use the optional [skill](skills/windows-visual-mac/SKILL.md).

## Credits and license

The look is inspired by the theme made earlier for Seelen UI, with no code from it. The Inter font (SIL OFL 1.1) is included.

[MIT](LICENSE) for the code in this repository. Third-party materials keep their own licenses: see the [list](README.pt-BR.md#materiais-de-terceiros). Not affiliated with Apple, Microsoft or Seelen UI.

If you like it, a star helps other people find it.
