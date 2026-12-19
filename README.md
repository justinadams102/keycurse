# Keycurse

Keycurse lets you move and click the Windows pointer from your keyboard. After cloning this repository, open PowerShell in the project folder and run `.\build.ps1` to create **Keycurse.exe**. Double-click it to open the practice window.

Press **Ctrl + Alt + G** and release the keys. The mint crosshair starts right at your Windows pointer. Nudge it immediately with the **arrow keys**, or hold **Shift** with an arrow for ten pixels at a time. Release Shift and tap **Space** to move there.

For a longer jump, choose the cell containing your target. Each choice divides that cell into nine smaller ones.

```text
Q   W   E          7   8   9
A   S   D    or    4   5   6    on the number pad with Num Lock on
Z   X   C          1   2   3
```

Press **Space** to move there without clicking, **Enter** to move and click, or **Esc** to leave the pointer where it started.

## Learn it in a minute

Double-click **Keycurse.exe**. The practice window simulates both actions locally. Follow the gold dot using one key at a time.

1. Press **E**, then **A**, then **Space**. E chooses the upper right. A chooses the middle left *inside* that area. Space finishes the move.
2. Press **Z**, then **D**, then **Enter**. That selects the lower left, narrows it to the middle right, and practices a click.
3. Press **Ctrl + Alt + G** to try the real desktop. The guide hides. Use **Tab** if your target is on the other monitor.
4. Pick a harmless destination. Type the letters over the target until the crosshair is close. Nudge with the arrows, then tap **Space**. Reopen the grid for each new destination.

![Keycurse practice guide with nine letter keys and a gold target](docs/practice.png)

## Redo a step or return to the last target

Press **Ctrl+Z** or **Backspace** to undo a cell choice, then **Ctrl+Shift+Z** to redo it. Both undo keys share the same history. If you undo several steps, redo them one at a time. A run of arrow nudges counts as one adjustment. Choosing a different cell, nudging again or resetting the grid clears the remaining redo steps.

To reuse a completed turn, press **Ctrl + Alt + G**, release the shortcut, then press **Ctrl+Shift+Z** before navigating. Keycurse restores the last monitor, cell choices and fine adjustments. You can still undo or refine them. Press **Space** to move or **Enter** to click. Recalling the path alone leaves your pointer untouched.

For example, try **E**, **A**, **Right**, **Space** on the desktop grid. Move your mouse elsewhere. Reopen the grid and press **Ctrl+Shift+Z**. The crosshair returns to the previous target. **Ctrl+Z** removes the one-pixel adjustment and **Ctrl+Shift+Z** reapplies it.

Keycurse remembers one successful turn in memory until you quit. Canceling or practicing leaves it intact. Recall requires the original display to be connected with the same size and position.

## See two moves ahead

Press **G** when the desktop grid opens to show 81 two-letter labels. If your destination is in **EA**, tap **E** and then **A**. After **E**, the cells inside your original **EA** area all start with **A**. Each key shows the next two choices for as long as the labels fit. When the boxes get too small, the grid switches to single letters. Undoing a step brings pairs back as soon as there’s room. Press **G** again to turn pair mode off. The choice lasts until you quit.

## Desktop controls

| Key | Effect |
| --- | --- |
| Ctrl + Alt + G | Open the grid on the pointer's monitor, or cancel an open grid |
| Q W E / A S D / Z X C | Pick a cell in the top, middle or bottom row |
| G | Switch between single letters and two-letter previews |
| Arrows | Nudge the aim by 1 physical pixel. Hold an arrow to repeat |
| Shift + arrows | Nudge by 10 pixels. Release Shift before finishing |
| Ctrl+Z or Backspace | Undo the nudge or go back one subdivision |
| Ctrl+Shift+Z | Redo one undone step, or restore the last completed aim on a fresh grid |
| Home | Start over on this monitor |
| Tab / Shift + Tab | Start on the next or previous display, ordered left to right |
| Hold H | Hide labels, lines and hints temporarily to see behind them |
| Space | Move only |
| Enter / R / F / M | Left click / right click / double click / middle click |
| Esc | Cancel without moving or clicking |
| F1 | Cancel and open practice and shortcuts |

To aim at the center of the display, press **S** as your first choice. Switching to a different display starts at its center. Switching back returns to the original pointer position. On a 3840 × 1600 display, four choices narrow the area to about 47 × 20 pixels. Five choices get you to about 16 × 7 pixels. If the letters move off to the side, their positions still correspond to the same nine cells. An arrow hides the subdivisions for fine aiming. Undo the nudge to show them again.

## Running and quitting

- Closing the guide keeps the mint grid icon in the system tray. Click it to reopen the guide or right-click and choose **Quit Keycurse**. Launching the executable a second time also brings back the guide.
- Run `Keycurse.exe --tray` to start with the guide hidden. The app does not register itself to start with Windows. Open it again after you sign in.
- If the shortcut is taken, the app tries **Ctrl + Alt + K** and then **Ctrl + Alt + J**. Check the guide for the active shortcut. If all three are busy, use **Open desktop grid** from the tray menu.
- The overlay takes keyboard focus while active. Switching apps cancels it. Some menus disappear when focus changes. Windows may [block clicks into elevated apps](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput). Use the grid on the regular desktop.

## How it works

The approach combines recursive selection like [warpd grid mode](https://github.com/rvaiya/warpd) with the idea of [two-letter cells in Mouseless](https://mouseless.click/docs/using_mouseless.html). [TheCymian's Mouseless demo](https://www.youtube.com/watch?v=J0rwQVNQkHM) shows the latter approach.

Keycurse registers [one system shortcut](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) and draws a transparent WPF window on a single monitor. Every cell key narrows the current rectangle to a third of its width and height. The overlay and cursor share the same integer pixel coordinates, including on screens left of the primary display. Finishing hides the overlay, calls [SetCursorPos](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setcursorpos), checks the resulting position, and sends mouse button events only for a click command.

The app runs locally, with no keyboard hook, screen recording, network requests or settings files. It handles aiming keys as normal events in its own focused window.

## Build and test

The portable executable uses Windows 10 or 11 and .NET Framework 4.8 or later. The PowerShell build uses the Windows Framework C# compiler. Quit any running copy of Keycurse before rebuilding.

| PowerShell command in this folder | Result |
| --- | --- |
| `.\build.ps1` | Build `Keycurse.exe` with its icon and embedded guide |
| `.\build.ps1 -Test` | Test geometry, keyboard controls, practice and rendering, then build |
| `.\build.ps1 -DesktopTest` | Also open a temporary test window, check each display and exercise real mouse actions |

The desktop test needs an interactive Windows session. Leave the keyboard and mouse idle for a few seconds. It checks focus and target ownership before sending any mouse input and restores the pointer afterward if it is still over the test window. The normal tests run offscreen. Generated previews and test binaries go in `build/`.
