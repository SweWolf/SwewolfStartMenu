# SweWolf Start Menu

A full-screen tile start menu for Windows, in the style of the Windows 10 Start menu.

![SweWolf Start Menu showing the Default layout, with program tiles in the groups Programs, Web Browsers, Games and AI](Assets/Screenshot.png)

## Features

- A full-screen menu with tiles (Small, Medium, Wide and Large) in groups
- Group titles are optional: right-click a title for Remove title, Delete group, keep its tiles, Width and more
- Drag tiles to any free spot on the grid (gaps stay, and a ghost outline shows where the tile will land). Groups have a saved width that grows when you drop a tile near the right edge; set it in the group title menu under Width. Right-click a tile, a group title, a row in the app list or the empty background for commands such as Run as administrator, Open file location, Rename, Size, Color and Unpin
- **All apps** list (Start Menu and desktop shortcuts, and Store apps; programs with the same name are told apart by their folder, and broken shortcuts are left out) and type-to-search, with "Pin to Start" in the right-click menu
- Your own tiles: **Add tile** (right-click the background or a group title) for a program or file, a folder or a website, or drag them in from Windows Explorer or a browser. Their shortcuts are kept in `Shortcuts` beside the layouts
- **Run with arguments...** in the right-click menu of a program starts it with arguments you type; the last ones are remembered
- **Add title here...** (right-click an empty spot in a group) puts a title on the grid, above the tiles it names; drag it like a tile
- A tile made for a program is named as the program calls itself (from the .exe file's properties)
- **Chrome bookmarks**, **Brave bookmarks** and **Edge favorites** in the Layout menu, with folders and site icons (the bookmark file is only read)
- **Folders** of tiles, with your own icon if you like
- **SweWolf Software applications** in the Layout menu: the public SweWolf apps as tiles, with their icons, from a list that can be updated on GitHub
- Website tiles show the site's own icon, fetched from the site itself and kept on the computer
- **Paste** with Ctrl+V (or Add tile > Paste from clipboard): copied files and shortcuts, or a path or web address as text
- **Menu width** in Settings: cover only the left part of the screen, from 50 to 100%
- **Background opacity** in Settings: how much of what is behind the menu shows through. Texts and buttons stay readable at low values
- **Check for a new version at startup** (Settings, on by default): a newer release on GitHub shows a link at the top right; the About window shows it too
- A pinned program keeps working if its Start menu shortcut is deleted: the menu keeps a backup copy
- Several layouts: each layout is one JSON file. Switch with **Layout**, or open a layout file from anywhere
- **Control Panel** in the Layout menu: the items of the Windows Control Panel as tiles, grouped by category (read from Windows, so they are what your computer has)
- **Windows Settings** in the Layout menu: the main pages of Settings as tiles, grouped as in its left menu

## Requirements

- **Windows 10 / 11**, 64-bit
- **.NET 10 Desktop Runtime** ([download](https://dotnet.microsoft.com/download)), unless you use the standalone EXE, which needs nothing installed

## Download

From the [releases page](https://github.com/SweWolf/SwewolfStartMenu/releases):

- `SwewolfStartMenu.exe`: standalone, one file
- `SwewolfStartMenu.small.requires.DotNet.10.zip`: small, needs the .NET 10 Desktop Runtime. Unzip it to a folder of its own.

There is no installer. The programs are not signed, so Windows SmartScreen may warn the first time: choose **More info** and **Run anyway**.

## Usage

Start the program and click a tile. Type to search, right-click anything for its menu, and press **F1** for the help (also in [docs/help.md](docs/help.md)).

The program does not replace the Windows Start menu and does not react to the Windows key: pin it to the taskbar to open it quickly.

## Files

Layouts and settings are saved in `%AppData%\SweWolfSoftware\SwewolfStartMenu\`.

## Built with

- [.NET 10 / WPF](https://dotnet.microsoft.com/)
- SQLite, the copy that is part of Windows: the site icons of bookmarks
- [Pandoc](https://pandoc.org/): builds the help file from Markdown

## License

[MIT License](LICENSE)

## Support

All of my software is completely free to use. If this application is useful to you and you would like to support future updates, you can [buy me a coffee on Ko-fi](https://ko-fi.com/swewolfsoftware). No pressure at all!

[![Ko-fi](https://img.shields.io/badge/Ko--fi-Buy%20me%20a%20coffee-ff5e5b?logo=ko-fi&logoColor=white)](https://ko-fi.com/swewolfsoftware)

---

*Developed by [SweWolf](https://github.com/SweWolf)*
