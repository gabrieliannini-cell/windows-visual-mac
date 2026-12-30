# windows-visual-mac

**Make Windows 11 look like macOS**: menu bar, dock, desktop widgets and traffic-light window buttons with a genie minimize effect. Free and open source.

[Português](README.pt-BR.md) · [Changelog](CHANGELOG.md) · [Common problems](docs/problemas-comuns.md)

![Desktop](docs/imagens/area-de-trabalho.png)
![Dock](docs/imagens/dock.png)
![Traffic-light window buttons](docs/imagens/bolinhas.png)

> Tested on a single computer so far. If you try it, please [open an issue](https://github.com/gabrieliannini-cell/windows-visual-mac/issues) and say what worked and what didn't.

## Easy install

No Seelen UI, no Python. Administrator rights are only needed for the ThinkPad fan control.

1. [Download this project](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) and extract it.
2. Double-click `INSTALAR.cmd`.

It detects your computer, asks if it got it right, and offers only the parts that fit: the menu bar, dock and calendar, the window buttons, gestures for older ELAN touchpads, and fan control for some Lenovo laptops. Nothing is installed until you answer.

To see what it would do, run `INSTALAR.cmd -Simular`. To undo, run `INSTALAR.cmd -Desfazer`. Details (in Portuguese): [docs/mac.md](docs/mac.md).

> **ThinkPad fan control is experimental.** It covers 2008 to 2014 models, installs a third-party signed driver (PawnIO), and has never run on a real ThinkPad. [Read this first](docs/calor.md#e-em-thinkpad).

## With Seelen UI instead: theme and calendar

No administrator rights, no Python. It only changes Seelen UI, and it can be undone.

1. Install [Seelen UI](https://github.com/eythaann/Seelen-UI) 2.9 and open it once.
2. [Download this project](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) and extract it.
3. Open PowerShell in the extracted folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar-facil.ps1
```

To undo, run the same command with `-Desfazer` at the end. This restores the Seelen settings file saved before the first install, so Seelen settings you changed after that are lost.

The screenshots show the full Seelen UI setup, with the wallpaper and widgets. The built-in bar and dock look similar, not identical.

## Optional parts

The guides are in Portuguese.

| Part | What it does | Guide |
|---|---|---|
| Bolinhas | Red, yellow and green window buttons, genie minimize effect (C#) | [docs/bolinhas.md](docs/bolinhas.md) |
| Widgets (Seelen UI) | Calendar, control center, agenda, CPU/GPU/temperature, Claude usage limits | [docs/seelen.md](docs/seelen.md) |
| Animated wallpaper | National Congress of Brazil, in a loop (video downloaded from Pexels) | [docs/fundo.md](docs/fundo.md) |
| Touchpad gestures | Four-finger swipes and pinch for older ELAN touchpads that are not "precision" ones (C#) | [docs/gestos.md](docs/gestos.md) |
| Lid close | Hibernates when you close the lid; the fan program for some Lenovo laptops lets go at once (admin) | [docs/calor.md](docs/calor.md) |
| Cursor and sounds | macOS-style cursor and synthesized system sounds | [README.pt-BR.md](README.pt-BR.md#instalação-a-partir-do-zero) |
| Login watchdog | Reopens the bar and widgets if Seelen UI fails to start at login | [docs/problemas-comuns.md](docs/problemas-comuns.md) |

**Before the optional parts:** some of them change the registry or need administrator rights. Bolinhas also disables the Windows key on its own and changes Win+D. Read the [warnings and undo steps](README.pt-BR.md#aviso-importante) first.

## Using an AI assistant

Point it to [llms.txt](llms.txt), or use the optional [skill](skills/windows-visual-mac/SKILL.md).

## License

[MIT](LICENSE) for the code in this repository. Third-party materials keep their own licenses: see the [list](README.pt-BR.md#materiais-de-terceiros). Not affiliated with Apple, Microsoft or Seelen UI.

If you like it, a star helps other people find it.
