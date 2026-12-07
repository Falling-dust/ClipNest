# Changelog

## 1.2.2 — 2026-12-07

- Identify the version already running when opening another executable, including when its window is hidden in the tray.
- Show an explicit version-conflict notice instead of silently returning to an older build. Preserve the existing session until the user exits it.
- Display the running version in the header, window title, tray tooltip, and Help.
- Add regression tests that launch the actual old and new executables and exercise pinning through UI Automation.
- Retain the pinned-first ordering from 1.2.1, the snippet library, transparency, and the 20-entry history limit.

## 1.2.1 — 2026-12-05

- Keep pinned history clips above unpinned clips, including when new or repeated clipboard items arrive.
- Apply pin ordering to search results and type filters while preserving recency within each group.
- Move clips immediately when pinning or unpinning while preserving selection and the text editor's caret.
- Keep the existing 20-entry limit and oldest-unpinned eviction behavior.

## 1.2.0 — 2026-12-02

- Add a persistent local library for frequently used text, with titles, full-text search, and one-click Copy buttons.
- Create, edit, save, and delete snippets; save text directly from clipboard history without creating duplicate snippets.
- Add Ctrl+Shift+S to open snippets, Ctrl+S to save, and Ctrl+Enter to copy the current clip or snippet.
- Keep saved snippets separate from temporary history, with atomic saves, input limits, corrupt-file protection, and stale-write detection.
- Preserve snippet drafts while new clipboard items arrive and check unsaved changes before leaving or exiting.

## 1.1.0 — 2026-11-11

- Adjust the floating window's transparency instantly from 0% to 70% with a slider below the editor.
- Restore a fully opaque window with Reset or the tray's Reset transparency action.
- Keep transparency when hiding and reopening the window; start fully opaque in a new session.
- Preserve native resizing and clipboard selection while adjusting transparency.
- Build and test into a separate output folder while an earlier version is running.

## 1.0.0 — 2026-11-11

- Temporary history of up to 20 text, image, and file clips.
- Floating window, text editing, search, pinning, pause, and tray controls.
- Global show/hide shortcut with automatic fallback.
