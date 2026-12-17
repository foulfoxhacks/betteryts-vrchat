# Changelog

## 1.1.0 (2026-12-17)

- Added: `FFHVideoTarget` reports how playback went (`_GetState`, `_GetError`, `_GetStatusText`). Adapters that don't override them keep working.
- Fixed: `FFHVrcPlayerTarget` ignored VRChat's limit of one video URL per 5 seconds, so a quick second pick failed. It now waits, and the newest pick wins.
- Fixed: `FFHVrcPlayerTarget` ignored video errors. Rate-limited loads and one failed load are retried. This needs the component on the video player's own GameObject.

## 1.0.1 (2026-11-17)

- No changes; version bumped with the other FoulFoxHacks packages.

## 1.0.0 (2026-11-15)

- First release.
