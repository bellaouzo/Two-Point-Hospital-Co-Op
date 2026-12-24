# Protocol

Draft for protocol version **1**. M1.3 turns this into code. After that, this file describes exactly what the code sends.

## Rules

- `ProtocolVersion` is one whole number in `TphCoop.Core`. Any change to a message raises it.
- Both players must have the same protocol version, mod version and game build.
- Messages are hand-written binary, little-endian, with no reflection. Each has a round-trip test and a truncated-data test.
- Every read is checked against the bytes that are left. Every list and string has a maximum length. Bad data closes the connection with a reason and never crashes the game.
- The host treats all commands as untrusted.

## Channels

| Channel | Delivery | Used for |
|---|---|---|
| Main | Reliable, in order | Session, commands, results, hashes |
| Movement | Latest only, may be lost | Character positions, cursors, held staff |
| Bulk | Reliable, in order, separate | Snapshots and resyncs |

Commands and results share one ordered channel, so a result can never arrive before the thing it refers to. Movement can arrive early, so updates for an unknown ID are ignored.

### How each transport provides them

| Channel | Direct IP (LiteNetLib) | Steam (`SteamNetworking`) |
|---|---|---|
| Main | Reliable ordered | Reliable send, channel 0 |
| Movement | Sequenced | Unreliable send, channel 1, with our own sequence number to drop old updates |
| Bulk | Reliable ordered, second channel | Reliable send, channel 2 |

The two transports have different message size limits, so everything must fit the smaller one. Larger messages are split. M1.11 records the exact Steam limits here.

## Common types

| Type | Format | Note |
|---|---|---|
| Entity ID | Variable-length integer | Host-assigned. IDs in the local range are never sent |
| Content ID | 32-bit integer | The save system's asset ID for rooms, items, illnesses and so on |
| Position | Fixed-point X and Z, optional Y | Precision set in M2.7 |
| Heading | 1 byte | |
| Text | UTF-8 with a length limit | |
| State number | 32-bit counter | Goes up with every result. Hashes refer to it |

## Message groups

Numbers are fixed once used. Leave gaps for growth.

| Range | Group | Direction | Examples |
|---|---|---|---|
| 1-19 | Session | Both | Hello, Accept, Reject, Ready, Goodbye, Ping |
| 20-39 | Snapshot | Host to client | Begin, Chunk, End, Cancel |
| 40-49 | Commands | Client to host | Command, CommandReply |
| 50-59 | Checks | Both | Hashes, ResyncRequest, ResyncData |
| 60-69 | Presence | Both | Cursor, Blueprint, Marker, Activity |
| 70-89 | Time and locks | Host to client | Clock, Speed, PauseReason, LockChanged |
| 100-129 | World results | Host to client | RoomBuilt, ItemPlaced, PlotBought |
| 130-169 | People results | Host to client | Spawned, Movement, Animation, Interaction |
| 170-199 | Money results | Host to client | Transaction, LoanChanged, ResearchProgress |
| 200-229 | Story results | Host to client | ObjectiveChanged, MessageAdded, ChallengeChanged |
| 230-249 | Career results | Host to client | StarAwarded, KudoshChanged, ItemUnlocked |

## Handshake

1. Client sends **Hello**: protocol version, mod version, game build, game assembly hash, base content hash, player name, optional password (direct IP only).
2. Host replies **Accept** (session ID, settings) or **Reject** (reason code and details).
3. Snapshot follows.
4. Client sends **Ready**.

Reject reasons: wrong protocol, wrong mod version, different game build, different content, wrong password, session full, host busy.

**Steam:** the host accepts a session only from the Steam account that is in its lobby, so there is no password.

**Direct IP:** a password protects against strangers who find the port. Traffic is not encrypted, so the guide must say not to reuse a real password.

## Commands

A command has a number that counts up, a type and its data. The host replies once per number:

- **Done**, with the state number of the result.
- **Refused**, with a reason such as locked, not enough money, invalid placement or target gone.

A repeated number gets the same reply and is not applied again. The client may show a preview while it waits, and removes the preview if the command is refused.

## Hashes

Every few seconds the host sends one hash per system with a state number. The client compares when it reaches the same state number. A mismatch is logged with the system name, and then that system is resynced.

Fast-changing values (positions, needs) are left out or rounded, so small timing differences are not reported.

## Bandwidth target

At most **50 KB per second** to the client with 300 characters at normal speed, and 100 KB per second at the highest normal speed. This is a goal to test in M2.7 and M9.4, not a measurement.
