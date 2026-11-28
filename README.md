# FlowX Studio






FlowX Studio is a Windows desktop tool for cursor styling, crosshair editing, and a circular desktop magnifier. Current release: **1.2.6**.

## Features

- Live crosshair preview, T-style, 0–360° rotation, editable geometry, colors, dot and outlines, plus native CS2 config export. FlowX overlay is separate from the game process.
- Thirty-six built-in crosshair presets, including Counter-Strike 2 T-style and rotation profiles plus per-user custom presets.
- Scope Studio desktop magnifier centered on the selected display: Default monitor, Monitor 1, Monitor 2, and additional connected displays. The selection is remembered. Configure a custom toggle shortcut and optional hold key; right mouse activation remains independently switchable.
- Custom keyboard shortcuts for the crosshair toggle and Scope toggle. Choose a key combination in the app; shortcuts are saved between launches. Scope hold accepts a single key or combination.
- Cursor Studio library grouped into packs, with a grid preview, built-in cursors, `.cur` / `.ani` and ZIP import, favorites, and a built-in tutorial. Imported cursor files can be assigned to Windows cursor roles system-wide, with an option to restore the previous cursor scheme.
- Gallery Hub linking to online cursor libraries.
- Color themes, custom accent colors, light/dark/OLED/custom-gradient backgrounds, theme-aware contrast, and matching taskbar/tray icons.
- Optional system tray controls, single-instance launch, launch on sign-in, and saved crosshair/Scope settings across restarts.
- In-app browser for cursor galleries.

## Download

Get `flowx-setup.exe` from the [GitHub Releases page](https://github.com/Flowiii-dev/FlowX-studio/releases). The installer includes the Windows x64 runtime and supports a Start menu shortcut and optional launch on sign-in.

## Build from source

Requires the .NET 8 SDK and Windows Desktop targeting pack.

```powershell
dotnet restore .\flowX.csproj
dotnet build .\flowX.csproj
dotnet run --project .\flowX.csproj
```

To create a self-contained Windows x64 publish folder:

```powershell
dotnet publish .\flowX.csproj -c Release -r win-x64 --self-contained true -p:Version=1.2.6 -o .\publish
```

Custom presets and application settings are stored in `%AppData%\flowX`.

