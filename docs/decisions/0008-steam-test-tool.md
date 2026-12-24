# 0008: Test Steam with Valve's example app, outside the game

**Date:** 2026-12-24
**Status:** Accepted. Card M1.19.

## Context

The Steam connection needs two PCs, two accounts and, inside the game, the game on Steam for both. That is hard to arrange, so the code stayed untested. Most of it has nothing to do with the game: lobbies, packets and their limits.

Valve gives every developer an example app for this, Spacewar with the ID 480. Every Steam account may use it.

## Decision

`tools/TphCoop.SteamTest` is a small program of its own that signs in to Steam as Spacewar. It compiles the mod's own `SteamRoom` and `SteamPeerNetwork`, so it tests the real code. It downloads Steamworks.NET and Valve's library from the official release and checks them against a fixed checksum.

The ID 480 is used there and nowhere else:

- The game never runs under another ID, and the mod and the launcher do not contain one. That would get around the check whether someone owns the game.
- The tool holds nothing of the game, refuses to start in a game folder, and is not part of a release.

## Consequences

- `SteamRoom` and `SteamPeerNetwork` must not use Unity or the game.
- The tool cannot show whether Steam starts the game with the launcher's switch, or whether an invite works inside the game. Both still need the game on Steam.
- The tool uses a newer version of Steam's library than the game. The calls are the same, but the limits could in theory differ.
