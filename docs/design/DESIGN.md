# Tin design

Figma: https://www.figma.com/design/y0Tc6P5NGY18D1L9sEyFnV
Renders: [light](img/tin-light.png), [dark](img/tin-dark.png)

The mockups are rough. Figma has no Segoe fonts, so they use Inter and stand-in icons; the app
uses Segoe UI Variable and Segoe Fluent Icons. The colour variables in Figma are named after the
WinUI theme resources they stand for. The app references those resources by name and never
hard-codes a colour; the accent is the user's Windows accent colour.

## Changes made after the mockups

The mockups were reviewed with one request: almost no helper text. So the app differs from them:

- The panel has no footer of key hints and no descriptive lines. Shortcuts are in tooltips and in
  the keyboard map below.
- Settings rows are a label and a control, with no description lines. The one exception is the
  note about administrator windows, which has to be explained.
- The empty state is the words "Nothing here yet"; first run is one line under the two keycaps.
- An item's source line (app, window title, time) shows only while the item is selected.
- The new-item box has no checkbox beside it.
- The tray menu is the native Windows menu rather than a WinUI flyout, so it matches every other
  tray menu on the machine.
- New and renamed lists are typed into the header in place, instead of a dialog.

## Surfaces

### Capture panel (the whole app)
A 460 px wide borderless window with Mica, the standard window corner and system shadow. No title
bar and no taskbar button. It opens centred horizontally in the upper part of the monitor that has
the foreground window, takes focus, sizes itself to its content, and closes on Escape or focus loss.

- Header: list name with a chevron (opens the list switcher), search button, settings button.
- New-item box. With nothing selected in the source app, the caret is here.
- Items of the current list.
- Done: a collapsed row with the count and a "Clear" link.

When text was selected, it is saved as the first item and selected, with its source line showing,
so Ctrl+Z or Delete removes it at once.

### Item states
- Normal: checkbox and text.
- Hovered: copy, paste-into-previous-app and delete buttons appear on the right.
- Selected: the standard ListView selection (subtle fill and accent pill), the same buttons, and
  the source line in tertiary caption text.
- Being edited (F2 or double-click): the text becomes a focused multi-line TextBox.
- Checked: checked checkbox, dimmed strikethrough text; lives in Done.
- Multi-line: wraps and keeps line breaks; long items are capped at 8 lines until selected.
- Links are standard hyperlinks and open in the default browser.
- Pinned: a small pin glyph on the right; pinned items sort above the others.
- With an attached image: a thumbnail under the text. Attached files are links that open the file.

### Empty state
"Nothing here yet" under the new-item box ("No results" while searching).

### Search
Ctrl+F turns the header into a search box. Results come from every list, grouped under list-name
captions.

### List switcher
A menu flyout from the list name: every list (the current one marked), then New list, Rename list,
Delete list.

### Settings
A normal resizable window with Mica and a standard title bar; the content scrolls. Rows are grouped
under Capture, Behaviour, Storage, Appearance and About. Changes apply immediately; there is no
Save button. An info bar explains that the trigger cannot work while an administrator window is
focused.

### Tray menu
Left-click opens the panel. Right-click: Open Tin, Settings, Pause capture (checked while paused),
Quit Tin. The tooltip says "Tin" or "Tin (paused)".

### First run
A small window shown once: two Shift keycaps, one line that turns into a success line when the
trigger is detected, a "Start Tin when I sign in" toggle (off), and a "Get started" accent button.

## Motion
Only the default WinUI transitions (list add/remove/reorder, flyouts). They follow the Windows
"Animation effects" setting. The panel itself appears without animation so it is instant.

## Accessibility
Every control has an automation name. Tab order in the panel: list switcher, search, settings,
new item, items. High-contrast themes work because only theme resources are used.

## Keyboard map

| Where | Keys | Action |
|---|---|---|
| Anywhere | Shift, Shift | Open Tin; capture the selection if there is one |
| Anywhere | Ctrl+Alt+Space (configurable) | Same, when the hotkey trigger is enabled |
| Panel | Esc | Close and return focus (cancels an edit or search first) |
| Anywhere | Shift, Shift again | Close the panel |
| Panel | Ctrl+N | Focus the new-item box |
| Panel | Ctrl+F | Search all lists |
| Panel | Ctrl+L | Open the list switcher |
| Panel | Ctrl+1..9 | Switch to list 1..9 |
| Panel | Ctrl+Tab / Ctrl+Shift+Tab | Next / previous list |
| Panel | Ctrl+Shift+N | New list |
| Panel | Ctrl+Z / Ctrl+Y | Undo / redo |
| Panel | Ctrl+, | Settings |
| Panel | Tab / Shift+Tab | Move between regions |
| New item / editing | Enter | Save and start a new item |
| New item / editing | Shift+Enter | Line break |
| New item / editing | Esc | Cancel the edit |
| New item | Down | Move to the first item |
| Item selected | Up / Down | Previous / next item |
| Item selected | Home / End | First / last item |
| Item selected | Up on the first item | Back to the new-item box |
| Item selected | Enter | New item |
| Item selected | F2 | Edit the item |
| Item selected | Space or Ctrl+Enter | Check / uncheck |
| Item selected | Ctrl+C | Copy the full text |
| Item selected | Ctrl+Shift+V | Paste into the previous app and close |
| Item selected | Delete | Delete |
| Item selected | Alt+Up / Alt+Down | Move up / down |
| Item selected | Ctrl+M | Move to another list |
| Item selected | Ctrl+P | Pin / unpin (pinned items stay at the top) |
| Item selected | Shift+Up / Shift+Down, Ctrl+A | Select several items / all items |
| Several selected | Space, Delete, Ctrl+C, Ctrl+Shift+V, Ctrl+P, Ctrl+M | Act on all selected items; copy joins them into one block |
| Item selected | Ctrl+V | Add the clipboard (text, files or image) as a new item |
| New item | Ctrl+V with files or an image copied | Add them as an item |
| Item selected | Ctrl+O | Open the first link or attached file |
| Done header | Enter / Space, Left / Right | Expand / collapse |
| Panel | Ctrl+Shift+Delete | Clear done items |
| Tray icon | Enter / click | Open Tin |
