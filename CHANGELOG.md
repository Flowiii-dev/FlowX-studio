# Changelog

## 1.2.7 — 2026-11-28

### Fixed

- Scope lens scaling now uses high-quality resampling to reduce jagged visual artifacts.
- System cursor assignment uses the Windows system-cursor API for supported roles, with a registry reload fallback for the remaining roles.
- Cursor packs now show a cursor thumbnail in each tile before hover; hovering still applies the cursor as a live preview.
- Cursor thumbnails refresh when the app color theme changes.

## 1.2.6 — 2026-11-28

### Fixed

- ZIP cursor packs are extracted in the background, so large imports do not freeze the app window.
- Cursor previews load in batches while the gallery remains responsive.
- Large cursor packs are paginated so the gallery renders only 48 previews at a time.
- ZIP entry extraction now checks the actual expanded size and cleans up incomplete files.

## 1.2.5 — 2026-11-28

### Added

- Custom global toggle shortcuts for Crosshair and Scope.
- A configurable Scope hold key or key combination; a single key works too. Delete clears the optional hold shortcut.
- Persistent shortcut settings. Right mouse activation remains a separate toggle.

### Fixed

- Cursor role selectors now show the role name instead of the full model record.
- Duplicated crosshair presets now retain their Scope reticle settings.
- Changing to an unavailable global shortcut restores the previous working shortcut.
- A second FlowX launch now asks the existing instance to activate asynchronously.
