# 0002: BepInEx 5, HarmonyX and LiteNetLib

**Date:** 2026-12-24
**Status:** Accepted, and confirmed in the running game by card M0.1.

## Context

The game is Unity 2020.3 on 64-bit Mono, with readable C# assemblies and no `netstandard.dll`. Older mods for it use Unity Mod Manager.

## Decision

- **Loader:** BepInEx 5 (Mono, x64), which includes HarmonyX for patching.
- **Language:** C#, targeting `net472`.
- **Networking:** the game's own Steamworks.NET for Steam, and LiteNetLib for direct IP ([0005](0005-steam-invites-and-direct-ip.md)).
- **Messages:** hand-written binary. The game ships MessagePack, but depending on the game's copy would tie us to its version.

## Consequences

- One language for everything, and direct access to game types.
- Networking sits behind an interface, so either library can be replaced.
- These versions are pinned and were tested in the game:

| Library | Version | Confirmed |
|---|---|---|
| BepInEx (win x64) | 5.4.23.6 | Loads, and HarmonyX patches game methods |
| LiteNetLib | 1.3.1 | Sends and receives inside the game |

- Stay on LiteNetLib 1.3.1. It is the last version with a .NET Framework build. Later ones need .NET Standard, and the game ships no `netstandard.dll`.
