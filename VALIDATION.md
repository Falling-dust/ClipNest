# ClipNest 1.2.1 validation

Validated on 2026-12-05 on the supplied Windows machine with .NET Framework 4.8.

| Check | Result |
| --- | --- |
| Release executable build | Passed, no compiler warnings |
| History model | 11 tests passed |
| Snippet storage | 10 tests passed |
| Window and production startup | 23 tests passed |
| Pin-to-top ordering | Multiple pins, new/repeated captures, search/type filters, unpin recency, selection and caret preservation passed |
| Rendered history and snippet windows | Inspected; screenshots in `artifacts/ClipNest-preview.png` and `artifacts/ClipNest-snippets.png` |
| Native listener, tray creation, and cleanup | Passed |
| Global shortcut registration | Passed using Ctrl+Alt+V |
| Isolated clipboard integration suite | Previously blocked by host permission; unchanged bridge code was not retested end-to-end |

Snippet-storage checks use temporary files under `artifacts` and cover create/reload, Unicode and multiline text, stable identity after editing, deletion, validation, failed writes, corrupt/unsupported files, stale external changes, capacity limits, and atomic replacement cleanup. They do not access the user's real snippet library.

Window checks cover snippet creation/editing/validation, title and content search, quick-copy event routing, saving from history without duplicates, preservation of snippet drafts during incoming captures, and minimum-size layout. Pin checks verify that older pinned clips move above unpinned entries, new and repeated captures stay below pins, filtering respects the order, unpinning restores recency, and the editor keeps its selection and caret. History storage remains chronological, preserving the tested 20-entry and oldest-unpinned eviction behavior. Existing image/file preview, text editing, transparency, resizing, hide/reopen, and cleanup checks continue to pass. Demo copying is deliberately suppressed and verified to leave the real clipboard untouched.

Production startup is tested with an in-memory snippet store and capture paused before processing clipboard events. During v1.0 validation, Windows refused private window-station creation with Win32 error 5 (Access denied). Actual clipboard capture/copy round trips, image/file interoperability, contention retries, and privacy markers remain unverified end-to-end on this host. The isolated suite is included for a Windows environment that permits private window stations.

The executable is unsigned. No installer, automatic startup registration, or updater is included.
