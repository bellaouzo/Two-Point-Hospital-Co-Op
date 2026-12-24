# Protocol

This describes protocol version **1**. The session messages exist in code, and a test compares their table with it. Everything from *Commands* on is still a plan.

## Rules

- `MessageTypes.ProtocolVersion` is one whole number in `TphCoop.Core`. Any change to a message raises it.
- Every message is one byte with its number, followed by its fields. All messages are listed in `MessageTypes`.
- A message is refused when it comes from the wrong side, on the wrong channel, or with bytes left over.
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

The two transports have different message size limits, so everything must fit the smaller one. Larger messages are split.

| | Direct IP | Steam (to confirm in M1.11) | Our limit |
|---|---|---|---|
| Movement | 1,020 bytes | 1,200 bytes | 1,000 bytes |
| Main and Bulk | No useful limit | 1 MB | 64 KB |

Direct IP uses UDP port **28018** unless the players choose another one.

## Common types

| Type | Format | Note |
|---|---|---|
| Small number | 1 to 5 bytes, 7 bits in each | Used for IDs, counts and lengths |
| Entity ID | Small number | Host-assigned. IDs in the local range are never sent |
| Content ID | 32-bit integer | The save system's asset ID for rooms, items, illnesses and so on |
| Position | Fixed-point X and Z, optional Y | Precision set in M2.7 |
| Heading | 1 byte | |
| Text | Length in bytes as a small number, then UTF-8 | Every text has its own limit |
| Hash | 32 bytes, SHA-256 | |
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

## Session messages

| Number | Message | Sender | Channel | Fields |
|---|---|---|---|---|
| 1 | **Hello** | Client | Main | Protocol (32-bit), mod version (64 bytes), game version (64), code hash, content hash, player name (128), password (128) |
| 2 | **Accept** | Host | Main | Session number (32-bit), host name (128) |
| 3 | **Reject** | Host | Main | Reason (1 byte), protocol (32-bit), mod version (64), game version (64) |
| 5 | **Goodbye** | Both | Main | Reason (1 byte): 1 left, 2 damaged data |
| 6 | **Ping** | Both | Movement | Time on the sender's clock (32-bit, milliseconds) |
| 7 | **Pong** | Both | Movement | The same time, sent back |

Number 4 is kept for Ready (M1.7).

## Handshake

1. Client sends **Hello**.
2. Host replies **Accept** or **Reject**. After a Reject the client closes the connection, because the host closing it could lose the message. The host closes it after 2 seconds if the client does not.
3. Snapshot follows (M1.5 to M1.7).
4. Client sends **Ready**.

The host checks in this order and reports the first problem:

| Number | Reason | Checked with |
|---|---|---|
| 1 | Wrong protocol | Protocol version |
| 2 | Wrong mod version | Mod version |
| 3 | Different game | Contents of `version.txt`, and the hash of `Assembly-CSharp.dll` |
| 4 | Different content | Hash of all content IDs in the save system |
| 5 | Wrong password | |
| 6 | Session full | A second client is already refused by the transport |
| 7 | Host busy | |

Both players see a text with both versions, each with their own first.

**Never change** the first two fields of Hello or anything in Reject. Two different versions need them to explain what is wrong. For the same reason the connection key of the direct IP transport stays the same.

A client that connects but does not send Hello within 10 seconds is disconnected, so a stranger cannot block the host. Names and versions from the other PC are cleaned before they are shown or logged.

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
