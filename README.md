<p align="center">
  <img src="src/Eye/Assets/NotchX-256.png" width="120" alt="Eye logo">
</p>

<h1 align="center">Eye</h1>

<p align="center">
  A notch-style utility for Windows that lives at the top of your screen.
</p>

---

## What is Eye?

Eye is a notch-style utility for Windows that sits at the top of the screen, built with WPF on .NET 8.

- Hover over the notch, or press **Ctrl+Shift+N**, to open it.
- Press **Ctrl+Shift+Space** to open the command palette.

Eye is a modified version of [NotchX](https://github.com/Navneet035/NotchX) by Navneet, released under the MIT license. See [Credits and License](#credits-and-license) below.

## What's new in Eye

Changes made on top of NotchX:

- Renamed to **Eye**, with a new two-eyes logo.
- When idle, the closed pill shows blinking eyes and shrinks to fit its content.
- When music or video is playing, the closed pill shows the media chip instead.
- A first-run welcome box asks for your name, and Home shows `Hello, <name>`. You can change the name in **Settings > General**.
- A new **Converter** tab with Currency, Length, Mass, Data, Volume, Speed and Time.
  - Currency uses live rates from exchangerate-api.com, with USD to NPR as the default.
- Settings closes when you click outside it or press **Esc**.
- A more compact window.
- The AI usage chip in the closed notch is off by default.

## Features from NotchX

Tabs: Home, Music, Clipboard, Shelf, Docs, Timer, Notes, Calendar, Launcher, Desktops, Search, Convert, Snippets, Sound, Devices, AI, System, Cuely, Tools.

For Calendar, paste an iCal link into **Settings > Integrations**.

Eye also includes themes (Graphite, Midnight, Aurora, Ember, Lime, Rose, Pure black) and an optional frosted glass effect.

## Screenshots

<!-- Screenshots will be added here later. -->

## Requirements

- Windows 10 or 11
- .NET 8 Desktop Runtime

Install the runtime with:

```
winget install Microsoft.DotNet.DesktopRuntime.8
```

## Run from source

Clone the repo, then run:

```
dotnet run --project src/Eye
```

## Build an app folder

```
dotnet publish src/Eye -c Release -r win-x64 --self-contained false -o publish
```

## Your data

Settings and data are stored on your own PC in `%APPDATA%\NotchX` (for example `settings.json`).

## Repo layout

- `src/Eye` (the app)
- `docs`
- `hooks`
- `packaging`
- `Icon`

## Credits and License

Eye is a modified version of [NotchX](https://github.com/Navneet035/NotchX) by Navneet, used under the MIT license. Both license lines are kept in the `LICENSE` file.

Eye is maintained by Abiral Timalsina.
