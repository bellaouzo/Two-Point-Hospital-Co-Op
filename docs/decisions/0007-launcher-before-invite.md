# 0007: Start from the launcher, then accept the invite

**Date:** 2026-12-24
**Status:** Accepted. Adds to [0006](0006-launcher.md). Cards M1.11 and M1.13 test it.

## Context

The mod loader is installed switched off, and the launcher switches it on for one start (0006). When a player accepts a Steam invite while the game is closed, Steam starts the game itself. The loader then stays off, so the normal game opens and the invite does nothing.

## Decision

The loader stays off by default. To join through Steam, a player starts the game from the launcher first and then accepts the invite. The launcher's Join screen says so in two steps.

Not chosen: a loader that is always on. Invites would then work from a closed game, but starting from Steam would no longer give the unmodified game, and a problem in the loader would affect singleplayer too.

## Consequences

- An invite works from the main menu and from inside a hospital, but not from a closed game.
- A player who accepts too early gets the normal game. They quit, start from the launcher and accept again. The player guide must say this.
- To confirm on M1.13: at start the game calls `SteamAPI.RestartAppIfNecessary`, which can make Steam start it again without our switch. The launcher may have to start the game through Steam and pass the switch along.
- To confirm on M1.11: that an invite can be accepted a second time.
