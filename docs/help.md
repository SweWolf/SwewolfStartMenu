# SweWolf Start Menu Help

SweWolf Start Menu is a full-screen tile start menu for Windows, in the style of the Windows 10 Start menu. You arrange
your programs, folders, files and websites as tiles in groups, and start them with one click.

## Contents

- [Getting started](#getting-started)
- [The top bar](#the-top-bar)
- [Tiles](#tiles)
- [Adding your own tiles](#adding-your-own-tiles)
- [Groups and titles](#groups-and-titles)
- [Folders](#folders)
- [All apps and search](#all-apps-and-search)
- [Layouts](#layouts)
- [Ready-made layouts](#ready-made-layouts)
- [Settings](#settings)
- [Keyboard](#keyboard)
- [New versions](#new-versions)
- [Your files and privacy](#your-files-and-privacy)

## Getting started

Start the program. The first time, it makes a layout named **Default** with up to 12 programs from your Start menu. After
that it always starts with the **Default** layout.

Click a tile to start it. The start menu then closes, or is minimized to the taskbar if you have turned that on in
**Settings**. Only one copy runs at a time: starting the program again brings the running one back.

The program does not replace the Windows Start menu and does not react to the Windows key. To open it quickly, pin it to
the taskbar.

## The top bar

- **Search box** ("Type to search apps"): just start typing anywhere.
- The name of the layout, or of the open folder with a **Back** button.
- **All apps**: the list of your programs.
- **Layout**: switch layouts, add tiles and groups.
- The **About** button (ⓘ), with the version, a link to the web page and a **Help** button.
- The **Settings** button (⚙).
- The **Close** button (✕).

When a newer version has been released, a yellow **Version ... available** link appears here.

## Tiles

Drag a tile to any free spot; an outline shows where it will land. Dropping it onto other tiles pushes them along.
Drag near the left or right edge of the screen to scroll sideways. The mouse wheel also scrolls sideways.

Right-click a tile for:

- **Open** and **Run as administrator**
- **Run with arguments...** (programs): type the arguments to start it with. The last ones are remembered.
- **Open file location**, or for a shortcut **Open shortcut location**, **Open target file location** and **Edit shortcut**
- **Rename...**
- **Size**: Small, Medium, Wide or Large
- **Color**
- **Move to folder** or **Move out of folder**
- **Unpin from Start**: removes the tile. The program itself is not removed.

Store apps and websites have fewer commands.

Point at a tile to see its name, and the shortcut's comment if it has one.

If a shortcut that a tile was pinned from is deleted from the Windows Start menu or the desktop, the tile keeps working:
the start menu keeps a backup copy of the shortcut.

## Adding your own tiles

Right-click the empty background or a group title and choose **Add tile**:

- **Program or file...**
- **Folder...**
- **Website...**: type the address and a name. The tile shows the site's own icon.
- **Paste from clipboard** (Ctrl+V): copied files and shortcuts, or full paths and web addresses as text, one per line.

You can also drag files and folders from Windows Explorer, or a link from your web browser, onto the menu.

To pin a program from your computer's program list, right-click it under **All apps** and choose **Pin to Start**.

## Groups and titles

Tiles are arranged in groups. Click a group's title to type a new one. Right-click the title for:

- **Rename group** and **Remove title**
- **Add tile** and **New group**
- **Width**: 6 to 32 columns, or **Fit to tiles**. A group also grows when you drop a tile near its right edge.
- **Arrange tiles automatically**
- **Delete group, keep its tiles** or **Delete group and its tiles**

A group without a title shows **Name this group** when you point where the title would be.

To put an extra title inside a group, right-click an empty spot and choose **Add title here...**. Drag it like a tile;
right-click it for **Rename...** or **Remove title**.

## Folders

Right-click the empty background and choose **New folder...**. Drag tiles onto the folder, or use **Move to folder** in a
tile's menu. Click the folder to open it, and use **Back** or Esc to return. A folder can't contain another folder.

A folder's tile shows the icons of its first tiles. Right-click it and choose **Select icon...** to use a picture, icon
file or program icon instead; **Remove icon** goes back.

## All apps and search

**All apps** lists the programs in your Start menu, the shortcuts on your desktop and your Store apps. Programs with the
same name are told apart by their folder. Broken shortcuts are left out.

Type to search. Names that start with what you typed come first. Press Enter to start the first one.

## Layouts

A layout is a set of groups and tiles, saved in its own file. Changes are saved at once. In the **Layout** menu, or by
right-clicking the empty background:

- Choose a layout to show it.
- **New layout...**
- **Save layout as...**: a copy under a new name.
- **Open layout file...**: a layout file from anywhere.
- **Open layouts folder**

The program starts with the layout named **Default**. To delete or rename a layout, do it with its file in the layouts
folder.

## Ready-made layouts

The **Layout** menu also has layouts that the program makes by itself. You can't change them.

- **Chrome bookmarks**, **Brave bookmarks** and **Edge favorites**: shown for each installed browser that has bookmarks,
  one for each profile. Folders are shown as folders. A click opens the page in that browser. Right-click for
  **Copy address**. The browser's bookmark file is only read, never changed.
- **Control Panel**: the items of your computer's Control Panel, grouped by category.
- **Windows Settings**: the main pages of Settings.
- **SweWolf Software applications**: the public SweWolf apps. An app is found if its EXE file is in the same folder as
  the start menu, or in a folder with the app's name next to the start menu's folder (for example
  `..\FileInfoViewer\FileInfoViewer.exe`). If it isn't found, a click offers to open its download page.

## Settings

Open **Settings** with the ⚙ button.

- **Show the comment in a tile's tooltip** (on by default).
- **Minimize the start menu instead of closing it when a program is started**.
- **Show the taskbar**: the menu leaves the Windows taskbar visible.
- **Hide the top bar until the mouse is over it**. Not recommended for touch screens.
- **Menu width**: 50 to 100% of the screen, from the left edge.
- **Background opacity**: how much the background hides what is behind the menu (default 90%).
- **Check for a new version at startup** (on by default).

With **Show the taskbar** on, or a menu width below 100%, the menu closes (or is minimized) when you switch to another
program.

## Keyboard

| Key | What it does |
|---|---|
| Any letter | Starts a search |
| Enter | In the search box: starts the first program found |
| Ctrl+V | Adds tiles from the clipboard |
| Esc | Clears the search, closes All apps, leaves a folder, and then closes (or minimizes) the menu |
| F1 | Opens this help |
| Alt+F4 | Closes the program |

## New versions

At startup the program asks GitHub whether a newer version has been released. If there is one, a link appears at the top
of the menu; a click opens the download page. Nothing is downloaded or installed by itself. You can turn the check off in
**Settings**. The **About** window shows whether your version is the latest.

To update, close the program and replace its files with the new ones. Your layouts and settings are kept.

## Your files and privacy

Layouts, settings, your own shortcuts and folder icons are in:

```
%AppData%\SweWolfSoftware\SwewolfStartMenu\
```

Copy that folder to back them up. Caches, which the program can make again, are in
`%LocalAppData%\SweWolfSoftware\SwewolfStartMenu\`.

The program uses the internet only to:

- ask GitHub for a newer version (at startup and in the About window),
- fetch the icons of your website tiles, from the sites themselves,
- update the list of SweWolf apps and their icons from GitHub, when you open that layout.

It sends no information about you or your computer beyond these requests.
