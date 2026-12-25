# Protocol

This describes protocol version **6**. The session, snapshot, clock and people messages exist in code, and a test compares their table with it. Everything from *Commands* on is still a plan.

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

| | Direct IP | Steam | Our limit |
|---|---|---|---|
| Movement | 1,020 bytes | 1,200 bytes | 1,000 bytes |
| Main and Bulk | No useful limit | 1 MB | 64 KB |

The Steam limits are the ones that Valve documents. They are not measured yet, because that needs two PCs. `tools/TphCoop.SteamTest` measures them.

Direct IP uses UDP port **28018** unless the players choose another one.

### Steam packets

Steam delivers single packets and knows no connections, so `PeerTransport` adds them. Every packet starts with the number of the connection (32-bit), which the client picks at random. Packets with another number are left over from an earlier connection and are ignored.

| Channel | After the number | Then |
|---|---|---|
| Main | 1 byte: 0 data, 1 open, 2 opened, 3 closed, 4 full | The message, for data |
| Movement | 32-bit number that counts up. A lower one than the last is dropped | The message. Empty means "still here" |
| Bulk | Nothing | The message |

The client sends *open* and the host answers *opened* or *full*. Each side sends something at least once per second. After 20 seconds of silence the connection counts as lost, and an attempt to connect also gives up after 20 seconds. Time in which the own game stood still, for example while loading, does not count.

## Common types

| Type | Format | Note |
|---|---|---|
| Small number | 1 to 5 bytes, 7 bits in each | Used for IDs, counts and lengths |
| Entity ID | Small number | Host-assigned. IDs from 1,000,000,000 up are the client's own and are never sent |
| Content ID | 32-bit integer | The save system's asset ID for rooms, items, illnesses and so on |
| Place | X, Y and Z in centimetres, heading (65,536 steps), all 16-bit, and speed (1 byte, 50 is this person's normal walk) | 9 bytes. To be tuned in M2.7 |
| Text | Length in bytes as a small number, then UTF-8 | Every text has its own limit |
| Hash | 32 bytes, SHA-256 | |
| State number | 32-bit counter | Goes up with every result. Hashes refer to it |

## Message groups

Numbers are fixed once used. Leave gaps for growth.

| Range | Group | Direction | Examples |
|---|---|---|---|
| 1-19 | Session | Both | Hello, Accept, Reject, Ready, Goodbye, Ping |
| 20-39 | Snapshot | Both | Begin, Chunk, HospitalStatus, Progress |
| 40-49 | Commands | Client to host | ChangeSpeed, Command, CommandReply |
| 50-59 | Checks | Both | Hashes, ResyncRequest, ResyncData |
| 60-69 | Presence | Both | Cursor, Blueprint, Marker, Activity |
| 70-89 | Time and locks | Host to client | Clock, LockChanged |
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
| 4 | **Ready** | Client | Main | Snapshot number (small number) |
| 5 | **Goodbye** | Both | Main | Reason (1 byte): 1 left, 2 damaged data, 3 joining stopped |
| 6 | **Ping** | Both | Movement | Time on the sender's clock (32-bit, milliseconds) |
| 7 | **Pong** | Both | Movement | The same time, sent back |

## Snapshot messages

| Number | Message | Sender | Channel | Fields |
|---|---|---|---|---|
| 20 | **SnapshotBegin** | Host | Bulk | Snapshot number (small number), hospital ID (64), size of the career and of the hospital (small numbers, at most 64 MB each), hash of both together |
| 21 | **SnapshotChunk** | Host | Bulk | Size (small number, at most 32 KB), data |
| 22 | **HospitalStatus** | Host | Bulk | State (1 byte): 1 closed, 2 busy, 3 not only base game |
| 23 | **SnapshotProgress** | Client | Main | Snapshot number, bytes received so far (small numbers) |

1. The host sends **SnapshotBegin** and the first 256 KB. The client confirms every piece with **SnapshotProgress**, and the host keeps at most 256 KB on its way. Both sides show this as progress.
2. The client checks the hash when the last piece is in, opens the hospital and sends **Ready**.
3. **HospitalStatus** says why there is no snapshot. It shares the channel with the pieces, so it also works as a cancel: whatever came before it is thrown away. *Closed* also ends a visit. A client that has just joined assumes *closed*.
4. A new SnapshotBegin replaces the one before. Answers with an old number are ignored.

The host gives up when nothing is confirmed for 30 seconds, or when Ready does not come within 120 seconds. Then it sends Goodbye with *joining stopped* and goes on waiting for a player.

A snapshot is a save file from the other player, and the game reads it like any other save. So joining someone means trusting them as much as opening a save file from them.

## Clock messages

| Number | Message | Sender | Channel | Fields |
|---|---|---|---|---|
| 40 | **ChangeSpeed** | Client | Main | Request number (small number, counts up from 1), paused (yes or no), speed (1 byte, 0 to 6) |
| 70 | **Clock** | Host | Main | Newest request that is answered (small number), state (1 byte): 1 running, 2 paused by a player, 3 held by the game, speed (1 byte), days since the hospital opened (small number), seconds of this day (float), then the game's five counters: time, unscaled time (floats), in-game time, paused, held (doubles) |

1. The host sends **Clock** 4 times per second while the client is inside, and at once when the state, the speed, the day or the answered request changes. Each one is complete.
2. Between two messages the client goes on by itself for at most 1 second, but never into the next day.
3. A press of pause or a speed button on the client shows at once and goes to the host as **ChangeSpeed**. Until a Clock answers that number, the client keeps showing the wish. The host uses only speeds that a player can reach, and answers in any case.
4. *Held* means that the host reads a story message or looks at the career map. A wish then counts for afterwards.

Numbers that are infinite or "not a number" are refused.

## People messages

| Number | Message | Sender | Channel | Fields |
|---|---|---|---|---|
| 130 | **PersonArrived** | Host | Main | Time (float), entity ID, kind (1 byte: 1 patient, 2 staff, 3 visitor, 4 ghost), content IDs of the definition and the illness (0 for none), female (yes or no), keys of first and last name (128 each), place, looks, career (only for staff) |
| 131 | **PersonLeft** | Host | Main | Time (float), entity ID |
| 132 | **PersonActed** | Host | Main | Time (float), entity ID, visible (yes or no), content ID of the set of animations, entity ID of the item in use or 0, number of the interaction (1 byte), at most 16 actors |
| 133 | **PeopleMoved** | Host | Movement | Time and time of the message before (floats), at most 60 steps: entity ID, kind (1 byte: 0 walked, 1 stood still until the message before, 2 jumped, and 4 more on the ground), place, which has no Y on the ground |
| 134 | **VehicleActed** | Host | Main | Time (float), vehicle number (small number), gone (yes or no), content ID of the definition, the game's number for the stop (32-bit), model (1 byte), actor or none |

- **Looks:** content IDs of skin, eyes, hair, mask and outfit (0 for none), then the parts of the body and of the mask, at most 64 each: shape and two materials (content IDs), what the materials are for and tags (1 byte each).
- **Career:** rank (1 byte, 0 to 4), experience and happiness (floats), pay (32-bit), key of the text for being fired (128), at most 32 traits (content IDs), at most 16 qualifications (content ID and learned points, float).
- **Actor:** number (1 byte: 0 the person or vehicle, 1 the item, from 2 on extra things), changed settings (number, 1 byte, and float), and, if a new animation has begun, its number (32-bit), progress, length and blend time (floats).

1. Times count game seconds since the client came in, on the host. The client shows a moment a little before the newest one, and does everything when that moment reaches it. How far before depends on how irregularly messages arrive: 0.17 seconds at best (`Playhead`).
2. When the client comes in, the host sends one PersonActed and one place for everybody, and one VehicleActed for each vehicle. From then on only changes. Vehicles are counted from 0, first the ones that were in the snapshot, in its order.
3. **PeopleMoved** comes 15 times per second, also when it is empty. Somebody who stops is sent three times, and everybody again every 5 seconds, because these messages can get lost.

## Handshake

1. Client sends **Hello**.
2. Host replies **Accept** or **Reject**. After a Reject the client closes the connection, because the host closing it could lose the message. The host closes it after 2 seconds if the client does not.
3. When a hospital is open on the host, the snapshot follows.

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

**Steam:** the lobby is for friends only and has two places. The host accepts packets only from the Steam account that is in its lobby, so there is no password. The lobby carries the entry `tphcoop`, which tells it apart from anything else.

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
