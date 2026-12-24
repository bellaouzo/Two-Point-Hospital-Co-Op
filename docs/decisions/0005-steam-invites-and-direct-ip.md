# 0005: Steam invites and Steam networking, plus direct IP

**Date:** 2026-12-24
**Status:** Accepted. Card M1.11 tests the Steam part.

## Context

Players should be able to invite a friend from Steam and connect without IP addresses or port forwarding.

The game bundles Steamworks.NET 11 (Steamworks SDK 1.42) and already starts Steam and handles its callbacks. That version includes:

- **Lobbies and invites:** `SteamMatchmaking`, `SteamFriends`, `GameLobbyJoinRequested_t`
- **Peer-to-peer messages with Valve's relay as fallback:** `SteamNetworking`

It does not include the newer `SteamNetworkingSockets` or `SteamNetworkingMessages`.

## Decision

Two transports behind `ITransport`:

| Transport | Used for |
|---|---|
| **Steam** | The normal way to play. A friends-only lobby for 2, Steam invites and "Join game", then `SteamNetworking` for all traffic |
| **Direct IP** (LiteNetLib) | Two copies on one PC, LAN, and playing without Steam |

The mod uses the Steam library that comes with the game and does not bundle its own.

## Consequences

- Steam players need no port forwarding, because Steam finds a route or relays the traffic.
- Both players must own the game on Steam and be signed in. The mod does not work with Steam emulators, does not change any ownership check, and does not pretend to be a different game. Without real Steam, the Steam buttons are hidden and direct IP still works.
- Steam cannot connect two copies on one PC under one account. Direct IP stays the daily test path, and Steam needs two PCs with two accounts.
- `SteamNetworking` is an older interface that Valve has marked as deprecated. It is what this game ships with. The interface keeps it replaceable.
- Steam limits message sizes (much smaller for unreliable messages than reliable ones). Snapshot chunks and movement updates must fit both transports. M1.11 confirms the exact limits.
- Only accept a peer-to-peer session from the player who is in our lobby.
- On Steam, identity comes from the Steam ID, so no password is needed. Direct IP keeps the optional password.
