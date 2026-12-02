# Changelog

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
