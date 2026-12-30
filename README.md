# Moonbar

A themed taskbar for Windows 11. One small exe, no installer, no extra downloads.

**© 2026 [Seeam Ahmod](https://github.com/seeamahmod)** · [MIT License](LICENSE)

![A dark desktop with Moonbar's floating bar, the weather panel and the welcome card](docs/desktop.jpg)

## What it does

- Replaces the taskbar with one of 14 themes: dark and light glass, three in the style of macOS 27 Golden Gate (Dock and menu bar), and nine others.
- Carries the theme over to Windows: light or dark mode, accent colour, title bars and the desktop right-click menu. It never changes the wallpaper or the lock screen.
- Icons grow under the pointer like the Dock, and show unread counts for apps that report one.
- Shows other apps' tray icons. It starts from the visible or hidden choice made in Windows Settings; drag an icon onto the bar to show it, or onto the arrow to hide it.
- Right-click an app on the Dock for the same menu Windows gives it: pinned and recent items, tasks, pin and close. Shift and right-click shows the window menu.
- App icons can be dragged into any order. In the macOS themes, drag the line in the Dock up or down to resize it.
- Point at a running app to see live pictures of its windows. Clicks work as on the Windows taskbar: Shift or middle click opens another window, Ctrl+click steps through the open ones, Ctrl+Shift+click runs as administrator, and right-clicking Start gives the Windows power menu.
- Hold a file dragged from another app over an icon to bring that app forward, then drop it in its window. With several windows open, a list lets you pick one.
- Start with pinned, recommended and all apps, laid out like the one in Windows 11. Right-click an app for the options Windows gives it, such as its tasks, run as administrator, open file location and uninstall.
- Search button beside Start, for apps, files and the web.
- The macOS menu bar is always frosted glass. Everything on it is written in one colour, white or black, whichever reads better over the wallpaper.
- Liquid Glass panels in the glass and macOS themes: edges bend what is behind them, and the tint deepens over bright pages so text stays readable. The glass follows what moves behind it while a panel is open; screen recordings leave the panel out during that time (Settings, Look, Live glass).
- Side panel with calendar, weather, music, system load, to-do list and timer.
- Every item on the bar can be switched off or moved (Settings, Bar). Any installed app can be added (Settings, Apps).
- The bar and Dock appear on every monitor and hide on a monitor while something there is full screen.

## Pictures

| The Dock, growing under the pointer | Side panel |
| --- | --- |
| ![Dock with enlarged icons](docs/gate-dock.jpg) | ![Side panel with calendar, weather and music](docs/gate-side-panel.jpg) |

| Quick settings, dark | Quick settings, light |
| --- | --- |
| ![Dark glass quick settings](docs/gate-quick-settings.jpg) | ![Light glass quick settings](docs/gate-day.jpg) |

| Start and search | Clock panel in Glass Light |
| --- | --- |
| ![Start with search, pinned apps and all apps](docs/glass-start.jpg) | ![Panel with music, timer, to-do list and calendar](docs/glass-light-hub.jpg) |

All 14 themes, left to right: Glass Dark, Glass Light, Golden Gate, Golden Gate Night, Golden Gate Sunset, Obsidian, Paper, Aurora, Sakura, Synthwave, Ember, Phosphor, Fluent, Ninety-Eight.

![The bar in each of the 14 themes](docs/themes.jpg)

The app draws these pictures itself with sample content: `Moonbar.exe --demo <folder> <dark wallpaper> <light wallpaper>`.

## Download

[**Download Moonbar.exe**](https://github.com/seeamahmod/moonbar/releases/latest/download/Moonbar.exe) for 64-bit Windows 11.

1. Put it in a folder of its own that it can stay in, such as `D:\Moonbar`.
2. Run it. It replaces the taskbar straight away and starts with Windows until you turn that off.

The file isn't signed, so Windows may show a "Windows protected your PC" notice. If you prefer, build it yourself from the source below.

## Build it yourself

Windows already includes the compiler this uses.

```powershell
.\build.ps1 -Install D:\Moonbar
```

Then run `Moonbar.exe`. Settings are kept in a `data` folder beside it. Quit Moonbar before installing a new build.

## Stop it

Right-click the bar and choose **Quit and bring Windows back**. To keep it from returning at the next sign-in, turn off **Start with Windows** in Settings, System first. If something goes wrong, `Moonbar.exe --restore` puts the Windows taskbar and colours back.

## Limits

- Inside File Explorer, only light or dark mode, the accent colour and the title bar follow the theme.
- Apps running as administrator may ignore clicks on their tray icon; Moonbar shows the real taskbar for a few seconds instead.
- NVIDIA's tray icon opens the NVIDIA App, or its Control Panel with a right-click, instead of its own menu.
- Weather sends the city name and coordinates to Open-Meteo. Nothing else leaves the PC.

## Credits

Icons by [Nucleo](https://nucleoapp.com). Weather by [Open-Meteo](https://open-meteo.com) (CC BY 4.0). Wallpapers in the pictures from [Lummi](https://www.lummi.ai): [Abstract Liquid Waves](https://www.lummi.ai/3d/abstract-liquid-waves-amfoj) by Kuba and [Abstract Colorful Waves](https://www.lummi.ai/3d/abstract-colorful-waves-t6s9q) by Amino. App names and icons in the pictures belong to their owners. Moonbar is not connected to Apple or Microsoft.

## License

Copyright © 2026 [Seeam Ahmod](https://github.com/seeamahmod). Released under the [MIT License](LICENSE). You may reuse this code, but keep the copyright notice and credit the author.
