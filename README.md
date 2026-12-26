<img src="assets/deskcells.svg" width="72" alt="DeskCells logo">

# DeskCells

A lightweight Windows desktop organizer with customizable zones.

DeskCells draws named, colored zones around the icons on your Windows 11 desktop. Zones snap to the real icon grid and can be any polygon, not just a rectangle. Clicks pass straight through them, so the desktop works as usual.

**Demo Video**

https://github.com/user-attachments/assets/07547e54-077f-4c71-b49b-e0e032972c0c

![Three zones named Work, Code and Media around desktop icons](docs/images/overview.png)

*Illustrative preview*

**[Download DeskCells for Windows 11 (x64)](https://github.com/Marrong234/DeskCells/releases/latest/download/DeskCells-win-x64.zip)** · [All releases](https://github.com/Marrong234/DeskCells/releases)

> [!NOTE]
> DeskCells is in early development, so expect some rough edges.

## What's new in 0.2.0

- **Draw a zone:** select *New zone* and drag around the icons, and the zone gets that size.
- **Apply to other zones:** copy the border, colors or font of one zone to all the others in one step.
- **Korean:** the settings window is available in English and Korean.
- **Two new border styles** made for photo wallpapers: Glass and Ridge.
- Fonts with restricted or unclear licenses are no longer offered. Labels that used one are shown in the default font.

See the [release notes](https://github.com/Marrong234/DeskCells/releases/tag/v0.2.0) for details. Zones made with 0.1.0 are kept.

## Features

- **Free-form zones:** drag, add and remove corners to fit a zone around your icons.
- **Follows the icon grid:** zones adjust when you change the icon size or display scale.
- **Border styles:** Solid, Dashed, Neon, Journal, Cyber, Glass, Ridge, four seasonal designs and more, with adjustable color, thickness, transparency and corners.
- **Labels:** choose the font, size and colors, and drag the label along the border.
- **One look for all:** apply the border, colors or font of one zone to all the others.
- **English and Korean:** switch the language in the settings window.
- **Settings themes:** five themes, or Auto to follow the Windows light or dark mode.
- **Undo and redo** for your changes, and optional start with Windows.

![Zones with the Solid, Dashed, Neon and Minimal border styles](docs/images/border-styles.png)

*Illustrative preview of four border styles*

DeskCells only draws zones. It does not move or sort your icons.

## Getting started

You need 64-bit (x64) Windows 11. You do not need to install .NET.

1. [Download the ZIP file](https://github.com/Marrong234/DeskCells/releases/latest/download/DeskCells-win-x64.zip) and extract it to a folder you want to keep it in.
2. Run `DeskCells.exe`.

The app is not code-signed, so Windows may show a SmartScreen warning the first time you run it.

To update from an older version, select **Quit and hide zones**, then replace the files in that folder with the new ones. Your zones are stored elsewhere and are kept.

### Creating a zone

1. Select **New zone** in the settings window. The desktop is shown.
2. Drag around the icons that belong together. The zone snaps to the icon grid. To put a zone in the middle of the screen instead, press <kbd>Enter</kbd>.
3. Name the zone, adjust its shape if you like, and press <kbd>Esc</kbd> to finish. To change the zone later, select it and then **Edit shape and label**.

Changes are saved automatically. Closing the settings window leaves your zones on the desktop; start DeskCells again to reopen it. To stop the app, select **Quit and hide zones**.

To start with only the zones showing, run `DeskCells.exe --background`.

### Editing a zone

![An L-shaped zone being edited, with dots on its corners and edges](docs/images/editing.png)

*Illustrative preview of editing a zone*

| Action | Result |
|---|---|
| Drag a large dot | Move a corner |
| Drag a small dot | Add a corner |
| Right-click a large dot | Remove a corner |
| Drag inside the zone | Move the whole zone |
| Drag the label | Move the label |
| Double-click the label | Rename the zone |
| <kbd>Ctrl</kbd>+<kbd>Z</kbd> / <kbd>Ctrl</kbd>+<kbd>Y</kbd> | Undo / redo |

## Known limitations

- Zones appear on the primary monitor only.
- If Windows rearranges your icons, zones stay at their grid position and do not follow them.
- Thick borders can overlap icons.
- Many fonts have no Korean letters. Windows then shows a Korean label in another font, whichever one you choose.
- Some fonts that office suites install, such as the HY and Human (휴먼) families, are not offered because their licenses are restricted or unclear.

## Your data

Zones are stored on your PC in `%LOCALAPPDATA%\DeskCells\zones.json`. If part of the file cannot be read, DeskCells keeps a backup of the original next to it.

## Development

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.400 or later).

```
git clone https://github.com/Marrong234/DeskCells.git
cd DeskCells
dotnet test
dotnet run --project src/DeskCells
```

To build the single `DeskCells.exe` that the releases contain:

```
dotnet publish src/DeskCells -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
```

Built with C# and WPF. The [design plan](docs/poc-plan.md) and [test results](docs/poc-results.md) are in Korean.

## License

[MIT](LICENSE)

DeskCells does not include any fonts. Labels use the fonts installed on your PC, which keep their own licenses.
