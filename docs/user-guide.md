# Tabbed Notepad – User Guide

Tabbed Notepad is a simple notepad with **named, colored tabs**: one tab per project, so you
never have to scroll through one long file to find the right place to write. Everything you type
is **saved automatically**.

- [Getting started](#getting-started)
- [Tabs](#tabs)
- [Writing](#writing)
- [Organizing your notes](#organizing-your-notes): line numbers, bookmarks, date lines, labels, navigator
- [Searching](#searching)
- [All links](#all-links)
- [Files and folders](#files-and-folders)
- [Keyboard shortcuts](#keyboard-shortcuts)

## Getting started

Download [`TabbedNotepad.exe`](../download/TabbedNotepad.exe) and double-click it. Nothing to
install; it runs on Windows 10 and 11.

> The first time, Windows SmartScreen may say *"Windows protected your PC"* because the app isn't
> code-signed. Click **More info → Run anyway**.

![The main window: colored tabs in two rows, the search box, the move arrows and "+ New Tab"](images/01-main.png)

Across the top, from left to right:

- **Menus:** File, Edit, Format and Help.
- **Search box:** search this tab or all tabs.
- **◄ ►:** move the current tab left or right.
- **+ New Tab:** add a tab.

At the bottom, the **status bar** shows:

- when your notes were last saved
- **where they are saved** (click it to open that folder)
- the **number of words and characters** in the tab (or in the selected text)
- the line and column of the cursor

## Tabs

| To… | Do this |
|---|---|
| Add a tab | Click **+ New Tab** or press **Ctrl+T**, then type a name (e.g. a project name) |
| Rename a tab | Double-click it, or press **F2**. Its `.txt` file is renamed too (also for files opened from elsewhere) |
| Switch tabs | Click a tab, **Ctrl+Tab** / **Ctrl+Shift+Tab**, or **Ctrl+1 … Ctrl+9** |
| Go to a tab by name | **Ctrl+P**, type part of its name, Enter (see below) |
| Move a tab | Drag it, or use the **◄ ►** buttons (**Ctrl+Shift+Page Up / Page Down**) |
| Change a tab's color | Right-click the tab → **Tab Color** |
| Put a tab in a category | Right-click the tab → **Category** (or choose one when you create the tab) |
| Copy the path of a tab's file | Right-click the tab → **Copy File Path** (**Show in Folder** opens it in Explorer) |
| Close a tab | **Ctrl+W**, middle-click the tab, or right-click → **Close Tab** |

**Colors.** Every new tab gets a random color, different from the tabs next to it. To change it,
right-click the tab → **Tab Color**. Pick a color, **Random Color**, or **Custom Color…** for any
color you like. The same menu is under **Format → Tab Color**.

![Right-click a tab to rename it, change its color or category, copy its file path, move it or close it](images/05-tab-color.png)

**Quick tab switcher (Ctrl+P).** Press **Ctrl+P** (or **View → Go to Tab…**) and type part of a
tab's name or its category. The best matches come first: `cli` finds *Client B*, and letters in order
work too (`prjal` finds *Project Alpha*). Use **↑ ↓** to choose and **Enter** to go there; it also
finds tabs hidden by the Category filter. With nothing typed, the list starts with your most recently
used tabs, so **Ctrl+P, Enter** jumps back to the previous tab.

![Ctrl+P: type part of a tab's name and press Enter](images/13-quick-switcher.png)

**Categories.** Group your tabs into categories such as CC247, OrgSys, WP Plugin, GHL, Windows,
Linux, Mobile App or Course. Use the **Category** menu on the menu bar to **show only the tabs of
one category**. The other tabs stay open and keep saving; choose **All tabs** to see them again.

- Choose a category when you create a tab, or right-click a tab → **Category**.
- A new tab gets the category you're viewing.
- **Manage Categories…** (in the Category menu, or **Tools → Tab Categories…**) adds, renames,
  removes and reorders categories.
- A tab's category shows in its tooltip.

**Category tags.** Each tab in a category shows the first letters of its category in a small
colored tag (`CC2` for CC247, `Org` for OrgSys…), with a line of the same color along its bottom.
Turn the tags off with **View → Show Category on Tabs**.

**Tab groups** (off unless you turn them on, so your tabs stay where you put them). With **View →
Group Tabs by Category (Same Color)**, like tab groups in a web browser, the tabs of a category
stay together and all get the category's color. A tab you put in a category, or create in it,
joins the end of that group.

- Moving a tab with **◄ ►** moves it within its group; at the end of the group, the whole group
  moves past the next tab (and a tab without a category jumps over a whole group).

![Category menu: showing only the CC247 tabs](images/12-categories.png)

**New tabs** start with the date and time they were created and the full path of their file:

```
Date/Time	4:49 PM 10/10/2026
Path		C:\Users\me\Documents\TabbedNotepad\NewTabName.txt
```

If you rename the tab, or move your notes with *Save All Tabs As*, the Path line is updated.

**Rows.** When there are more tabs than fit across the window, they wrap onto more rows, so every
tab stays visible. If you prefer a single row, turn off **View → Tabs in Multiple Rows**. The
row then scrolls with the small arrows at its right end.

![View → Tabs in Multiple Rows turned off: one row of tabs that scrolls](images/08-single-row.png)

**Tabs shrink while you work in the text.** With many tabs the rows take a lot of room, so as soon
as you type or move the mouse into the note they shrink to thin stripes in the tabs' colors. Move
the mouse over the stripes and the full tabs come back. Turn it off with **View → Shrink Tabs
While Working in the Text**.

![Tabs shrunk to colored stripes while you work in the text](images/16-tabs-shrunk.png)

**Last edited tabs (Alt+1 … Alt+5).** The toolbar shows the five tabs you *changed* most recently
(not counting the one you're in): **1** is the last one you changed before this tab, **2** the one
before that, and so on. Just looking at a tab doesn't move it in the list; changing it does. Click
one, or press **Alt+1 … Alt+5**, to go back to it.

**Closing a tab never deletes your text.** It is moved to the `Closed tabs` folder inside your
notes folder, so you can get it back.

## Writing

- **Saving is automatic.** A moment after you stop typing, the tab is saved. **Ctrl+S** saves
  immediately if you want to be sure.
- **F5** inserts the current time and date (`10:45 PM 10/16/2026`), handy for a daily log.
- Two buttons on the menu bar insert a stamp with one click:
  - **Date/Time** (or **Shift+F5**): `10/16/2026-10:45 PM`
  - **Timestamp** (or **F5**): `10:45 PM 10/16/2026`
- **Undo / Redo:** **Ctrl+Z** and **Ctrl+Y**, as many steps back as you need.
- **Pasting** always pastes plain text in the note's own font, so text copied from a web page or
  Word doesn't bring its fonts and colors along.
- **Spell check** underlines misspelled words in red (Windows 8 and later). Turn it off with
  **Format → Spell Check**.
- **Tables** copied from a web page, Excel, Word or Google Sheets are pasted as a text table with
  lined-up columns, so you don't have to line them up yourself:

  ```
  ┌────────────┬───────┐
  │ Item       │ Price │
  ├────────────┼───────┤
  │ Tea & milk │  3.50 │
  │ Coffee     │ 12.00 │
  └────────────┴───────┘
  ```
- **Pictures** (a screenshot, or *Copy image* in a browser) can be pasted too. Notes are plain
  text, so the picture is saved as a `.png` file in the `Images` folder inside your notes folder,
  and a link to it is pasted: `Image: file:///C:/Users/…/TabbedNotepad/Images/Image-2026-10-16-224500.png`.
  Click the link to open the picture.
- **Picture previews.** Hover over a link to a picture and a preview pops up: a pasted picture, a
  picture on your PC (**Edit → Insert Picture Link…** links one without moving it), or one on the
  internet (`https://…/photo.jpg`). Click the link to open it.

  Why not show the picture right inside the note? Notes are plain `.txt` files, so anyone and any
  editor can read them, and they stay small and safe. A `.txt` file can't hold pictures; doing that
  would mean saving notes in a different format, like `.rtf`, which only some programs open.
- **Background color.** White can be hard on the eyes, especially at night. **Format → Background
  Color** has softer colors (Warm Paper, Sepia, Soft Gray, Mint, Light Blue) and two dark ones (Night
  and Night Blue), plus any color you like. It's remembered for all tabs.

![Format → Background Color → Night](images/14-night-colors.png)
- **Links** (`https://…`, `www.…`) are underlined. **Click** one to open it in your web browser.
  **Hover** over one and a small **copy icon** appears at its end: click it to copy the link,
  without having to select it. You can also right-click a link → **Copy Link**.

![Hovering over a link shows the copy icon at its end](images/04-link-copy.png)

**The toolbar** (under the menus; **View → Toolbar** hides it) has a few simple formatting tools.
Notes are plain text, so lists and checkboxes are characters you can see in any editor:

| Button | What it does |
|---|---|
| **• List** | Puts `• ` in front of the selected lines (click again to remove) |
| **1. List** | Numbers the selected lines `1. 2. 3.` |
| **☐ Task** | Checkboxes: `☐` → `☑` → none (**Ctrl+Shift+X**) |
| **⇥ Indent / ⇤ Outdent** | Moves the selected lines in or out (also **Tab / Shift+Tab** with several lines selected) |
| **Highlight** | Marks the selected text with a highlighter color (**Ctrl+Shift+H**); the arrow picks the color |
| **Clear Highlight** | Removes the highlight from the selection |
| **▲ Page / ▼ Page** | Shows the previous / next screenful of the note |

Press **Enter** at the end of a list line and the next line starts with `• `, the next number or
`☐ `; Enter on an empty item ends the list. Highlights are kept with the tab (in `tabs.ini`), not in
the `.txt` file, and move along as you edit.

![The toolbar: a bulleted list, a highlight and a labeled line](images/15-toolbar-lists.png)

**Scrolling.** The mouse wheel glides smoothly. The small **▲ ▼** above the marks next to the scroll
bar (and **▲ Page / ▼ Page** on the toolbar) jump exactly one screenful, which is handy for reading
through a long note without losing your place.

## Organizing your notes

These tools help you find your way around long notes, such as a daily log of domain research.

![Line numbers with two bookmarked lines, date lines, the labels AVADOMS and REGISTERED, and the Navigator](images/09-organize.png)

**Line numbers and bookmarks.** Line numbers run down the left side (turn them off with **View →
Line Numbers**).

- **Click a line number** to bookmark that line. It gets a blue dot and a light-blue band, and it
  stays bookmarked the next time you open the app. Click again to remove the bookmark.
- **Ctrl+F2** bookmarks the line the cursor is on.
- **F8** / **Shift+F8** jump to the next / previous bookmark.
- Bookmarks stay on their line while you add or delete text above it.

**Date lines.** A line with a run of at least five `-`, `=`, `_`, `*`, `~` or `#` characters,
such as `-----------------2026-10-08` or `#####`, is treated as a section divider. It is listed in
the Navigator, so you can jump to any day. **Ctrl+D** inserts one with today's date:
99 dashes followed by the date, e.g. `-----…-----2026-10-10`.

**Labels.** Labels mark your notes by *kind*, like `Hosting`, `GitHub`, `Website`, or `AVADOMS`
(available domains). Searching for a label finds every line marked with it, whatever its text:
NameCheap, Hostinger and SSDNodes all show up under `Hosting`.

- **Put a label on a line:** right-click its line number and tick a label (or **New Label…**). The
  line gets a band in the label's color, a tag with the label's name at its right end, a colored
  bar next to its number and a mark next to the scroll bar. Labels stay on their line as you edit.
- **Manage your labels** (add, rename, recolor, remove) in **Tools → Labels…**, or from the same
  right-click menu. Renaming a label renames it on every line.
- A label word you *type* in a note, like `AVADOMS`, is also highlighted in its color. It matches
  whole words with the exact capitalisation: `AVADOMS`, not `avadoms`.
- Each label has its own color and is highlighted wherever you type it. It matches whole words
  with the exact capitalisation: `AVADOMS`, not `avadoms`.
- In the Labels window, **Insert in Note** (or a double-click) types the label at the cursor.

![Tools → Labels: your labels and their colors](images/10-labels.png)

**Navigator (F9).** A side panel listing the current tab's **dates & sections**, **bookmarks**,
**labels** (with where each one is used) and **links**. Click any entry to jump to it.
Double-click a label to find it in **all** tabs: the tabs that contain it show a count.

**Tip, a simple marking system:**

- **A date line for each day** (Ctrl+D), so the Navigator becomes a list of days.
- **A label for each kind of thing you track:** `AVADOMS` for domains you found, `REGISTERED`
  once you buy one, `TODO`, `IDEA`, `CALL`.
- **A bookmark** on anything you'll want to come back to soon.

## Searching

**Ctrl+F** opens the **pop-up search box** at the top right of the note, like in a web browser.
The same search is also always available in the box on the menu bar. If you prefer that box,
turn off **View → Ctrl+F Opens Pop-up Search**.

1. Type what you are looking for. Every match is highlighted in light yellow, so the text stays
   readable.
2. **This tab / All tabs** chooses where to search. **This tab** (the default) searches only the
   tab you're in. **All tabs** searches every tab, and each tab that contains it shows its number
   of matches in an orange circle.
3. Next to the scroll bar, **orange marks** show where the matches are in the whole note (blue dots
   are bookmarks). Click a mark to jump to that line.
4. **Enter** or **↓** jumps to the next match (*2 of 7*), **Shift+Enter** or **↑** to the previous
   one, or use **▲ ▼**.
5. **Esc** or **×** clears the search.

![Pop-up search for "client": count circles on the tabs, highlighted matches and "2 of 2 here · in 5 tabs"](images/02-search.png)

**Find in Files** (**Edit → Find in Files…** or **Ctrl+Shift+G**), like Notepad++: search for
text or a **label** in a folder (your notes folder at first) with **Include subfolders**, or in
the open tabs. All the matching lines are listed in a panel at the bottom of the window:
double-click one, or move through them with **↑ ↓**, to open it at that line. Files that aren't
open yet open in a new tab. Searching for a label finds the lines marked with it as well as the
lines where the word is written. Right-click a labeled line number → **Find This Label
Everywhere** does the same in one click.

![Find in Files: every line with "client" in the notes folder](images/17-find-in-files.png)

**The Find dialog** (**Edit → Find…** or **Ctrl+Shift+F**) adds **Match case**. It also has
**Select All**, which highlights every match and shows how many there are, in this tab or in all
tabs. **F3** / **Shift+F3** find the next / previous match.

![Find dialog: Select All highlights every match and shows the count](images/03-find-select-all.png)

## All links

Every web link you write in your notes is remembered, with the date it was first and last seen,
the tab it is in and the line around it. It stays remembered even after you delete it from a note.

**Tools → All Links…** (**Ctrl+L**) shows them all:

- **Filter** to search the list.
- Double-click a link (or **Open Link**) to open it.
- **Copy Link** copies it.
- **Show in Note** jumps to where it is written.
- **Open as Web Page** creates `links.html` in your notes folder, with all links grouped by tab,
  and opens it in your browser.

Links that are no longer in any note are shown in grey. The list itself is kept in `links.tsv` in
your notes folder (it opens in Excel too).

![Tools → All Links: every link in your notes, with dates](images/11-links.png)

## Files and folders

![The File menu](images/06-file-menu.png)

**Where are my notes?** Each tab is saved as a normal `.txt` file named after the tab
(`Project Alpha.txt`, …) in your **notes folder**: `Documents\TabbedNotepad`, unless you choose
another one. The status bar always shows it, and **File → Show Notes Folder** opens it. You can
read your notes with any editor, even without this app. To back them up, copy that folder.

| Menu item | What it does |
|---|---|
| **Open Text File…** (Ctrl+O) | Opens one or more `.txt` files from anywhere. Each opens in a new tab, or in the current tab if that one is empty. |
| **Open Folder…** (Ctrl+Shift+O) | Switches to the notes in another folder. You can also open a folder of ordinary `.txt` files: each file becomes a tab. |
| **Save** (Ctrl+S) | Saves everything now (it's automatic anyway). |
| **Save All Tabs As…** (Ctrl+Shift+S) | Like *Save As*, but for all tabs: pick a folder, and all tabs are saved there and keep being saved there. The old folder is left as a backup. |
| **Save a Copy of This Tab As…** | Saves a copy of the current tab as a `.txt` file wherever you like. |
| **Save a Copy in Notes Folder** | For a tab opened with *Open Text File*: adds a copy of it as a normal tab in your notes folder. |

**The change log.** Every notes folder has a file called `!Change log.txt` (the `!` keeps it at
the top of the folder). Tabbed Notepad writes into it what you add and remove in every tab, with
the date, time and tab name, when you leave a tab, every couple of minutes while you keep typing,
and when you close the app. New, renamed and closed tabs are noted too. If you lose track of where
you wrote something, search the log (or use Find in Files):

```
2026-12-12 14:05  Hosting  (line 12)
    + SSDNodes.com - 4 GB plan, renews March
    - SSDNodes.com - trial
```

**Renaming a tab renames its file**: `old-tab-name.txt` becomes `new-tab-name.txt`, with no copy
left under the old name. If you'd like to keep the file under the old name as well, turn on
**Tools → Keep Old File When Renaming a Tab**.

**Text files opened with Open Text File** stay where they are. Their tab is shown in *italics*,
the status bar shows the file's location, and your changes are saved back into that same file,
in the format it had. If another program changes the file while it's open, you are asked which
version to keep.

![A text file opened from another folder: its tab is in italics and the status bar shows where it is saved](images/07-text-file-tab.png)

## Backups

Once a day, Tabbed Notepad saves a **zip backup of all your notes** in the `Backups` folder inside
your notes folder, named like `TabbedNotepad-2026-10-10.zip`. Backups older than 30 days are deleted.
The zip contains every tab's `.txt` file, `tabs.ini`, the links list, the `Closed tabs` folder, and
any text files you opened from elsewhere (under `Other files`). It runs in the background and
doesn't interrupt your typing; if the app stays open past midnight, the next day's backup is made too.

**Tools → Backups** has:

- **Back Up Now:** an extra backup right away (named with the time, e.g. `TabbedNotepad-2026-10-10-1530.zip`).
- **Open Backups Folder.**
- **Daily Backup:** turn the daily backup on or off.
- **Choose Backup Folder…:** a backup on the same disk doesn't help if the disk fails, so choosing a
  folder in OneDrive, on another drive or on a USB stick is safer.
- The date and time of the last backup.

To get a note back, open the zip in Explorer and copy the `.txt` file you need.

## Keyboard shortcuts

**Help → Keyboard Shortcuts** shows them in the app too, with a **Copy All** button.

| Keys | Action |
|---|---|
| Ctrl+T | New tab |
| F2 | Rename tab |
| Ctrl+W | Close tab |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous tab |
| Ctrl+1 … Ctrl+9 | Go to tab 1 … 9 (Ctrl+9: last tab) |
| Ctrl+Shift+Page Up / Page Down | Move tab left / right |
| Ctrl+Z / Ctrl+Y | Undo / Redo |
| F5 | Insert time and date (`10:45 PM 10/16/2026`), same as the **Timestamp** button |
| Shift+F5 | Insert a date/time stamp (`10/16/2026-10:45 PM`), same as the **Date/Time** button |
| Ctrl+D | Insert a date line (`-----…2026-10-10`) |
| Click a line number / Ctrl+F2 | Bookmark a line |
| F8 / Shift+F8 | Next / previous bookmark |
| F9 | Navigator |
| Ctrl+P | Go to a tab by name |
| Ctrl+L | All links |
| Ctrl+F | Search (pop-up box) |
| Ctrl+Shift+F | Find dialog |
| Ctrl+Shift+G | Find in Files |
| Alt+1 … Alt+5 | Last edited tabs |
| Ctrl+Shift+H | Highlight the selection |
| Ctrl+Shift+X | Checkbox ☐ / ☑ |
| Tab / Shift+Tab (several lines selected) | Indent / outdent |
| F3 / Shift+F3 | Next / previous match |
| Ctrl+O | Open text file |
| Ctrl+Shift+O | Open folder |
| Ctrl+S | Save |
| Ctrl+Shift+S | Save all tabs as… |
| F1 | This guide |
