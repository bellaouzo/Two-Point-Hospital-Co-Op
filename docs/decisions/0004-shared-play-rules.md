# 0004: How two players share one game

**Date:** 2026-12-24
**Status:** Accepted. Change these freely after playing.

## Decision

| Topic | Rule |
|---|---|
| Permissions | Both players can do everything, except host-only save and restart |
| Money, staff, research, unlocks, Kudosh | Shared |
| Camera, selection, menus, overlays, audio, settings, room templates | Personal |
| Pause and speed | Either player, last change wins |
| Ordinary menus | Do not pause the game |
| Story popups, ceremonies, cutscenes | Pause both until both have finished or skipped |
| Letters and decisions | Both see them, and the first answer counts |
| Editing a room, item or staff member | Locked for the other player until finished |
| Changing hospital | One proposes, the other confirms |
| Career map | One player can look while the other keeps playing |
| Saving | Host only. The client can ask for a save or export a copy |
| DLC | Off for both |

## Consequences

- One difference from singleplayer is deliberate: menus that pause the singleplayer game do not pause co-op, because one player reading a menu should not stop the other.
- Every "wait for both" moment needs a timeout, so a disconnect cannot freeze the host.
