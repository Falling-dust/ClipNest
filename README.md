# ClipNest

A portable Windows clipboard shelf with a temporary 20-clip history and a persistent library for frequently used text.

## Run

1. Download `ClipNest.exe` from the [latest GitHub release](https://github.com/Falling-dust/ClipNest/releases/latest), or use `dist\ClipNest.exe` after building locally. Open it on Windows 10 or Windows 11.
2. Copy text, an image, or files in another application. New clips appear automatically below any pinned clips, newest first.
3. Select a clip to inspect it. Text edits save automatically to the in-memory history.
4. Click **Copy** to put the selected clip on the Windows clipboard, then paste it into the destination application.

The application uses .NET Framework 4.8, which is included in current Windows 10/11 installations. No installer, account, or separate Python runtime is needed. You can move the executable to another folder and launch it there.

The header, window title and tray tooltip show the running version. If another version is already running, opening this build brings that session forward and displays a version-conflict notice; the new version has not started yet. Opening the same version simply brings its existing window forward.

To switch from an earlier running version, choose **Exit and forget history** from its tray menu or **More options**, then open the new executable. Exiting clears temporary history and pins. Saved snippets and the current Windows clipboard remain available. Closing with **X** only hides the window. After updating, check that the header shows **v1.3.0**.

## Reorder pinned clips

1. Select a history clip and choose **Pin**. Pin at least two clips to see the six-dot grips beside **PINNED**.
2. Drag a grip or any part of a pinned card over another pinned card. A green line shows where the clip will land. Hold near the top or bottom of the list to scroll.
3. Release to move the clip. Press **Esc**, release outside the list, or drop on an unpinned clip to cancel.

You can also select a pin in the list and press `Alt+Up` or `Alt+Down`, or right-click it and choose **Move pin up** or **Move pin down**.

Pins start in copy order, newest first. After the first manual move, copying a pinned clip again keeps its chosen position. New pins join the end of the pinned group. Reordering filtered results keeps hidden pins in their original positions. **Unpin** returns the clip to its place by most recent copy time. Your arrangement lasts for the current session and resets when you remove all pins, clear history, or exit.

## Snippet library

Open **Snippets** next to the history filters, or press `Ctrl+Shift+S`.

1. Choose **New snippet**, enter a short title and the text, then click **Save** (`Ctrl+S`).
2. Click **Copy** on any snippet card to copy it immediately, or select a snippet and choose **Copy snippet** (`Ctrl+Enter`). Paste into your destination with `Ctrl+V`.
3. Search matches both titles and the complete snippet text.
4. To keep a text clip from history, select it and click **Save as snippet**. Saving the same text again selects the existing snippet.
5. Edit the title or text and click **Save**. Unsaved changes are checked before switching snippets, leaving the library, or exiting. Copying an edited snippet saves the changes first.

Saved snippets survive restarts and are separate from the 20-entry clipboard history. Clearing history or exiting does not delete them. **Delete** in the snippet editor removes that snippet after confirmation.

The library is stored as an unencrypted local JSON file at `%LOCALAPPDATA%\ClipNest\snippets.json`. Only text you explicitly save enters this file; captured clipboard history stays in memory. To back up or move the library, exit ClipNest and copy this file. A damaged or unsupported file is left untouched, with editing disabled until it is repaired or restored and the app is restarted. Failed saves keep the previous saved library, and changes made externally are detected before the app saves again.

The library supports 500 snippets, titles up to 120 characters, text up to 100,000 UTF-16 characters per snippet, and an 8 MiB total file limit. Reaching a limit rejects the new save without evicting existing snippets. Snippets currently contain plain text.

## Everyday controls

- **Search** filters the history without removing items.
- **Pin** keeps a clip above unpinned history and protects it from automatic eviction. [Drag pins to rearrange them](#reorder-pinned-clips). Pins count toward the 20-item limit. If all 20 clips are pinned, new clips are skipped until you unpin or remove one.
- **Pause** temporarily stops capturing. Resume starts with the next clipboard change; it does not import the clipboard's current contents.
- **Float** switches the window's always-on-top behavior. It is on by default; the window can be dragged and resized.
- **Transparency** adjusts the entire window immediately from 0% (fully opaque) to 70% transparent. Drag the slider below the editor, or focus it and use the arrow keys. **Reset** restores a fully opaque window. The tray menu also offers **Reset transparency**. This preference lasts for the current session and resets on the next launch.
- **Delete** removes the selected clip. **Clear history** removes every clip, including pinned ones, after confirmation.
- **Clear Windows clipboard** is a separate menu action. Clearing the history alone leaves the Windows clipboard unchanged.
- Closing the window with **X**, or pressing **Esc**, hides it in the system tray. Capture continues while it is hidden.
- Use the tray icon to show/hide the window, pause capture, clear history, or **Exit**. Exit releases the in-memory history; the current Windows clipboard is left unchanged.

Editing a saved text clip does not change the system clipboard until you copy the clip again. Text is handled as plain Unicode text; rich formatting is not preserved. Images can be previewed and copied; file clips contain file/folder paths, not backups of the files themselves. Copying file clips copies the references and does not move, delete, or modify the source files.

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+Alt+V` | Show or hide ClipNest from another application |
| `Esc` | Cancel a drag, or hide the window when no drag is active |
| `Ctrl+F` | Focus search |
| `Ctrl+Enter` | Copy the selected clip or snippet |
| `Ctrl+Shift+S` | Open the snippet library |
| `Ctrl+S` in the snippet library | Save the snippet being edited |
| `Ctrl+Shift+P` | Pin or unpin the selected clip |
| `Alt+Up` / `Alt+Down` in the history list | Move the selected pin one position up or down |
| `Delete` while the history list has focus | Remove the selected clip |

If another application already owns `Ctrl+Alt+V`, ClipNest tries `Ctrl+Alt+H` instead. The active shortcut is shown in the footer, tray tooltip, and Help. If both are unavailable, the tray icon remains usable.

## Storage and limits

ClipNest keeps captured clipboard history in memory. It saves only explicitly created snippets to the local library file; it does not send content over the network or add itself to Windows startup. Clipboard history starts empty on each launch, and the pre-existing clipboard is not imported. Saved snippets load when the app starts.

The app honors supported clipboard exclusion markers supplied by source applications. This is not universal password detection: ordinary copied text may still include secrets. Pause capture before copying material you do not want in the history, or clear the history afterward. Windows and other applications may maintain their own clipboard histories independently of ClipNest.

| Limit | Value |
| --- | --- |
| History | 20 clips, including pinned clips |
| Text | 1,000,000 UTF-16 characters per clip |
| Image | 16 MiB encoded PNG and 16 megapixels |
| Files/folders | 200 paths per clip |
| Total retained payload | 64 MiB |

When capacity or the payload budget is reached, the oldest unpinned clips are removed first. A clip that cannot fit without removing pinned items is skipped. A rejected edit leaves its previous saved contents intact. Actual process memory also includes the interface, decoded image previews, and temporary clipboard buffers, so the payload budget is not a process-memory ceiling.

Repeated copies reuse the existing history entry and update its recency. A manual pin order takes precedence over recency for pinned clips. Text comparison is exact, including case and whitespace.

## Build and test

From the project folder in PowerShell:

```powershell
.\build.ps1
.\build.ps1 -Test
```

The build script locates the installed .NET Framework C# compiler and produces `dist\ClipNest.exe`. It uses Windows framework assemblies and does not download packages. `-Test` also runs history and snippet-storage tests.

If an earlier build is running, keep that session open and build to a separate folder:

```powershell
.\build.ps1 -Test -OutputDirectory .\dist\v1.3.0
.\tests\run-ui-tests.ps1 -ApplicationPath .\dist\v1.3.0\ClipNest.exe
```

For the window tests and optional isolated native clipboard tests:

```powershell
.\tests\run-ui-tests.ps1
.\tests\run-clipboard-tests.ps1
```

The window suite uses sample clips and in-memory snippets, then checks production listener/tray startup with capture paused before processing events. It does not read or write real clipboard content or the user's snippet file. Snippet-storage tests use temporary files under `artifacts`. The native suite requires permission to create a private Windows window station; it stops before clipboard access if isolation is unavailable. See `VALIDATION.md` for the checks completed on this machine.

The executable startup suite also covers the real entry point and single-instance behavior. Supply the newly built executable and an older ClipNest executable, and close any demo preview first:

```powershell
.\tests\run-startup-tests.ps1 -ApplicationPath .\dist\v1.3.0\ClipNest.exe -PreviousApplicationPath C:\path\to\older\ClipNest.exe
```

These checks launch only `--demo` child processes with sample history and in-memory snippets. They verify pinning through UI Automation, same-version reopening, visible and hidden older versions, unknown mutex owners, and starting the new version after the old one exits. Existing production sessions are left running.

For a sample-data preview without reading or changing the real clipboard:

```powershell
.\dist\ClipNest.exe --demo
```

Source is in `src`; model tests are in `tests`. The build is unsigned. For wider distribution, sign the executable with your own code-signing certificate; Windows may show its usual warnings for an unsigned download.
