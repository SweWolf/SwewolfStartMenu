# SweWolf Start Menu

A full-screen tile start menu for Windows, in the style of the Windows 10 Start menu.

## Features

- Always full screen, with tiles in groups (Small, Medium, Wide and Large)
- Group titles are optional: right-click a title for Remove title, Delete group but keep its tiles, Width and more
- Drag tiles to any free spot on the grid (gaps stay, and a ghost outline shows where the tile will land). Groups have a saved width that grows when you drop a tile near the right edge; set it in the group title menu under Width. Right-click a tile, a group title, a row in the app list or the empty background for commands such as Run as administrator, Open file location, Rename, Size, Color and Unpin
- **All apps** list (Start Menu and desktop shortcuts, and Store apps; programs with the same name are told apart by their folder, and broken shortcuts are left out) and type-to-search, with "Pin to Start" in the right-click menu
- Your own tiles: **Add tile** (right-click the background or a group title) for a program or file, a folder or a website, or drag them in from Windows Explorer or a browser. Their shortcuts are kept in `Shortcuts` beside the layouts
- **Run with arguments...** in the right-click menu of a program starts it with arguments you type; the last ones are remembered
- **Add title here...** (right-click an empty spot in a group) puts a title on the grid, above the tiles it names; drag it like a tile
- A tile made for a program is named as the program calls itself (from the .exe file's properties)
- **SweWolf Software applications** in the Layout menu: the public SweWolf apps as tiles, with their icons, from a list that can be updated on GitHub
- Website tiles show the site's own icon, fetched from the site itself and kept on the computer
- **Paste** with Ctrl+V (or Add tile > Paste from clipboard): copied files and shortcuts, or a path or web address as text
- **Menu width** in Settings: cover only the left part of the screen, from 50 to 100%
- **Background opacity** in Settings: how much of what is behind the menu shows through. Texts and buttons stay readable at low values
- A pinned program keeps working if its Start menu shortcut is deleted: the menu keeps a backup copy
- Several layouts: each layout is one JSON file. Switch with **Layout**, or open a layout file from anywhere
- **Control Panel** in the Layout menu: the items of the Windows Control Panel as tiles, grouped by category (read from Windows, so they are what your computer has)
- **Windows Settings** in the Layout menu: the main pages of Settings as tiles, grouped as in its left menu

## Files

Layouts are saved in `%AppData%\SweWolfSoftware\SwewolfStartMenu\Layouts\`.

## Not done yet

Starting the menu with the Windows key, a tray icon, live tiles.
