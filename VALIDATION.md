# ClipNest 1.3.0 validation

The Windows build completed without compiler warnings on .NET Framework 4.8. All 59 automated checks passed.

| Check | Result |
| --- | --- |
| History model | 14 tests passed |
| Snippet storage | 10 tests passed |
| Window, drag gestures and native startup | 28 tests passed |
| Executable launch and version switching | 7 tests passed against version 1.2.2 |

## Pinned history

The window suite hit-tests rendered cards and routes WPF mouse events with controlled coordinates. It checks upward and downward drops, the insertion line, selection and caret preservation, small movements, Escape, invalid targets, releasing outside the list and scrolling near both edges with 20 pins. Context menu checks cover both directions and the disabled actions at each end. The rendered grip and insertion line were inspected with sample clips.

The history tests check that manual ordering survives repeated copies, new clips, edits, deletion and eviction. Moving filtered results leaves hidden pins in their slots. Unpinning returns the item to its position by copy time. Clearing history resets the manual order.

## Startup and storage

The executable suite launches real `--demo` child processes. It checks the visible version, pinning through Windows UI Automation, same-version reopening, visible and hidden older builds, a mutex owner of unknown version and starting the updated executable after the older demo exits. A separate local replacement rehearsal verified backup, file replacement and startup at the same path.

Window checks also cover text editing, file and image previews, transparency, resizing, hiding, reopening and snippet actions. Production startup uses an in-memory snippet store with capture paused before processing clipboard events. The native listener, tray, fallback shortcut and resource cleanup passed. Demo sessions use sample history and in-memory snippets. Storage tests use temporary files under `artifacts` and cover persistence, validation, capacity, corrupt files, failed writes and external changes.

## Limits

The isolated clipboard round-trip suite requires a private Windows window station. The host previously denied its creation with Win32 error 5. The clipboard bridge was unchanged, and real clipboard round trips were not retested for this release. The executable is unsigned.
