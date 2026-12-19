# Keycurse

Keycurse lets you move, click and drag the Windows pointer from your keyboard.

**[Download Keycurse for Windows](https://github.com/justinadams102/keycurse/releases/latest/download/Keycurse-Windows.zip)** · [Release notes](https://github.com/justinadams102/keycurse/releases/latest)

On Windows 10 or 11 with .NET Framework 4.8 or later, right-click the ZIP, choose **Extract All**, then open **Keycurse.exe** to practice. The portable build is unsigned. To build your own copy, see [Build and test](#build-and-test).

Press **Ctrl + Alt + G** and release the keys. The mint crosshair starts at your Windows pointer. **Arrow keys** move the actual pointer immediately so you can hover over items while the grid is open. Use **Shift + Arrow** for 10 pixels or **Ctrl + Shift + Arrow** for 100 pixels. Release the modifiers and tap **Space** to keep the position.

For a longer jump, choose the cell containing your target. Each choice divides that cell into nine smaller ones.

```text
Q   W   E          7   8   9
A   S   D    or    4   5   6    on the number pad with Num Lock on
Z   X   C          1   2   3
```

Press **Space** to move there without clicking, **Enter** to move and click, or **Esc** to leave the pointer where it started.

## Hover while aiming

An arrow moves the pointer from the current aim, including after you choose a cell. Hold it to repeat. Nudges stop at the edge of the display. **Tab** switches displays. While the grid says **Live hover**, the app underneath receives mouse movement and physical clicks. The practice window still moves only its own crosshair.

**Ctrl+Z** or **Backspace** reverses a run of live nudges. **Ctrl+Shift+Z** puts the pointer back at the adjusted position. Recalling a previous turn on a fresh grid stays aim-only. **Esc** returns the pointer to its starting position unless you moved the mouse yourself. During a keyboard drag, Esc releases in place.

## Preview a cell or clear a choice

Hold a grid letter or number-pad key to highlight its cell in mint. Release it to choose. **Press a different grid key while the first is still down to clear both choices.** The grid stays open at the same level. Your aim, pointer and undo history stay where they were.

Try holding **Q** and pressing **E**. Release both in either order, then pick a new cell. To go two levels deep, tap and release **Q**, then tap **E**. In pair mode, holding **Q** highlights all nine labels beginning with Q.

## Learn it in a minute

Double-click **Keycurse.exe**. The practice window simulates both actions locally. Follow the gold dot using one key at a time.

1. Press **E**, then **A**, then **Space**. E chooses the upper right. A chooses the middle left *inside* that area. Space finishes the move.
2. Press **Z**, then **D**, then **Enter**. That selects the lower left, narrows it to the middle right, and practices a click.
3. Press **Ctrl + Alt + G** to try the real desktop. The guide hides. Use **Tab** if your target is on the other monitor.
4. Pick a harmless destination. Type the letters over the target until the crosshair is close. Nudge with the arrows, then tap **Space**. Reopen the grid for each new destination.

![Keycurse practice grid with E held. Release E to select the upper right or press another grid key to clear the preview.](docs/practice.png)

## Drag and drop

1. Press **Ctrl + Alt + G**. Aim at the item you want to pick up.
2. **Tap Enter twice quickly**. The gold crosshair and **Left held** indicator mean the left mouse button is down. You can take your hands off Enter.
3. The full grid reopens at that point. Hold a grid key to preview a destination. The item moves when you release that key. Arrows, **Tab** and your physical mouse still move it immediately.
4. To aim somewhere else, press **Ctrl + Alt + G** again. The full grid returns on the pointer's current display. The pointer stays put and the left button stays down. You can repeat this after any cell choice, nudge or mouse movement.
5. **Tap Enter once** to release at the current position. Recalling this turn restores only the drop location.

You can also start by holding the left button on your mouse. While holding it, press **Ctrl + Alt + G**, choose the destination with the grid, then release the mouse button to drop. **Esc** hides the grid and leaves the physical button under your control.

For a single click, tap **Enter** once. Keycurse waits 300 ms for a second tap before clicking. **F** still performs a double-click.

During a drag, pressing two grid keys together clears the preview and keeps the left button held. Release both keys and choose a new destination.

**Esc** cancels a pending click. During a drag started with Enter, **Esc** releases the button in place without saving the new aim. The receiving app may still complete the drop. Changes such as drawing or selecting text may already have taken effect.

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
| Ctrl + Alt + G | Open or cancel the grid. During a drag, bring back the full grid and keep holding |
| Q W E / A S D / Z X C | Hold to preview, release to select. Overlap two grid keys to clear both choices and keep aiming |
| G | Switch between single letters and two-letter previews |
| Arrows | Move the pointer by 1 physical pixel. Hold an arrow to repeat |
| Shift + arrows | Move by 10 pixels |
| Ctrl + Shift + arrows | Move by 100 pixels |
| Ctrl+Z or Backspace | Undo the nudge or go back one subdivision |
| Ctrl+Shift+Z | Redo one undone step, or restore the last completed aim on a fresh grid |
| Home | Start over on this monitor |
| Tab / Shift + Tab | Start on the next or previous display, ordered left to right |
| Hold H | Hide labels, lines and hints temporarily to see behind them |
| Space | Move to the aim or keep the current hover position |
| Enter / R / F / M | Left click / right click / double click / middle click |
| Enter twice, then Enter once | Hold the left button, then drop |
| Esc | Cancel aiming, release a keyboard drag in place, or hide the grid during a physical drag |
| F1 | Cancel and open practice and shortcuts |

To aim at the center of the display, press **S** as your first choice. Switching to a different display starts at its center. Switching back returns to the original pointer position. On a 3840 × 1600 display, four choices narrow the area to about 47 × 20 pixels. Five choices get you to about 16 × 7 pixels. If the letters move off to the side, their positions still correspond to the same nine cells. An arrow hides the subdivisions for fine aiming. Undo the nudge to show them again.

## Running and quitting

- Closing the guide keeps the mint grid icon in the system tray. Click it to reopen the guide or right-click and choose **Quit Keycurse**. Launching the executable a second time also brings back the guide.
- Run `Keycurse.exe --tray` to start with the guide hidden. A Windows sign-in task can run this command automatically. Keycurse itself leaves your startup settings unchanged.
- If the shortcut is taken, the app tries **Ctrl + Alt + K** and then **Ctrl + Alt + J**. Check the guide for the active shortcut. If all three are busy, use **Open desktop grid** from the tray menu.
- The overlay takes keyboard focus while active. Switching apps cancels it. Some menus disappear when focus changes. Windows may [block clicks into elevated apps](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput). Use the grid on the regular desktop.

## How it works

The approach combines recursive selection like [warpd grid mode](https://github.com/rvaiya/warpd) with the idea of [two-letter cells in Mouseless](https://mouseless.click/docs/using_mouseless.html). [TheCymian's Mouseless demo](https://www.youtube.com/watch?v=J0rwQVNQkHM) shows the latter approach.

Keycurse registers [a system shortcut](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) and draws a transparent WPF window on a single monitor. Every cell key narrows the current rectangle to a third of its width and height. The overlay and cursor share the same integer pixel coordinates, including on screens left of the primary display. Moves and clicks use [SetCursorPos](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setcursorpos) and check the resulting position before sending button events.

The app runs locally, with no keyboard hook, screen recording, network requests or settings files. Normally the focused grid handles aiming keys. For a drag, Keycurse temporarily registers the grid shortcuts and makes the overlay [click-through](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows) so the target app can keep mouse capture. If a shortcut is busy, the drag stops before pressing the button. When the drag ends, Keycurse releases the temporary shortcuts.

## Build and test

The portable executable uses Windows 10 or 11 and .NET Framework 4.8 or later. The PowerShell build uses the Windows Framework C# compiler. Quit any running copy of Keycurse before rebuilding.

| PowerShell command in this folder | Result |
| --- | --- |
| `.\build.ps1` | Build `Keycurse.exe` with its icon and embedded guide |
| `.\build.ps1 -Test` | Test geometry, keyboard controls, practice and rendering, then build |
| `.\build\Tests.exe --hover` | After a test build, verify live nudges and hover events in a temporary window without clicking |
| `.\build.ps1 -DesktopTest` | Also open a temporary test window, check each display and exercise real mouse actions |

The desktop test needs an interactive Windows session. Leave the keyboard and mouse idle while it runs. It checks focus and target ownership before moving or pressing, exercises a drag with mouse capture in a blank test window and restores the pointer afterward if it is still over the test window. The normal tests run offscreen. Generated previews and test binaries go in `build/`.
