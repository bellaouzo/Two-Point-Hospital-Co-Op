# Architecture

This is the design the code will follow. So far the projects, the loader, the test tools, the direct IP connection, the message format, the handshake and joining a hospital exist. M1 and M2 will test the riskier parts. When the code and this file disagree, fix one of them in the same change.

## The model

```
        HOST                                       CLIENT
  real simulation                             mirrored copy
        |                                          |
        |  <------------ command ------------  player clicks
   check, apply                                    |
        |  ------------- result ------------>  apply, show
        |  ------------- movement ---------->  smooth, show
        |  ------------- hashes ------------>  compare, log
```

- **Command:** something a player wants to do, such as "build this room". It may be refused.
- **Result:** something that happened on the host. It is a fact and is never refused.
- **Movement:** fast, replaceable updates. A lost one does not matter.
- **Hash:** a fingerprint of one system's state, used to find desyncs.

The host's own clicks produce the same results as a client's commands, so both paths stay tested.

## Projects

| Project | Contains | May reference |
|---|---|---|
| `src/TphCoop.Core` | Messages, session state, transport interface, locks, hashing helpers | Nothing from Unity or the game |
| `src/TphCoop.Plugin` | BepInEx entry point, Harmony patches, sync systems, UI | Core, Unity, game |
| `tests/TphCoop.Core.Tests` | Unit tests | Core |
| `tools/TphCoop.StateTool` | State inventory and save diff, on .NET 10 | Reads the game's assemblies, but never runs them |
| `tools/TphCoop.SteamTest` | Tries the Steam connection between two PCs without the game ([0008](decisions/0008-steam-test-tool.md)) | Core, and the plugin's `SteamRoom` and `SteamPeerNetwork` |
| `src/TphCoop.Launcher` | What players start: installs the mod, holds the settings and starts the game ([0006](decisions/0006-launcher.md), [design](design/launcher/README.md)). `Logic` has no window code, `Flow` decides which page shows | Core. Carries the plugin and the mod loader inside the program |
| `tests/TphCoop.Launcher.Tests` | Unit tests | Launcher |

`ITransport` and both transports live in Core. For Steam, `PeerTransport` does everything that can be tested without Steam. Only the calls into the game's Steamworks library are in the plugin (`SteamPeerNetwork`, `SteamRoom`). `SteamLobby` connects them with the game.

From the bottom up:

| Part | Job |
|---|---|
| `ITransport` | Moves bytes on three channels, and says why a connection ended |
| `MessageLink` | Turns bytes into checked messages and hands each to the code that asked for it |
| `CoopSession` | Connects, does the handshake, measures the delay and notices the end |
| `TrafficReport` | Only with verbose logging: sits between `ITransport` and `MessageLink` and writes down what goes through |
| `SessionRunner` (plugin) | Calls the session once per frame and shows messages to the player |

Inside the plugin, code is grouped by system (building, people, economy, story, career), not by file type.

## Sync systems

Each game system gets one class that owns its sync. All of them have the same parts:

| Part | Runs on | Job |
|---|---|---|
| Capture | Host | Hook the game and turn changes into results |
| Apply | Client | Put a result into the game and update visuals |
| Commands | Both | Client sends, host checks and applies |
| Hash | Both | Fingerprint of the shared state |
| Resync | Both | Send and load a full copy of this one system |

A system is not finished until it has all five, a row in [SYNC-MATRIX.md](SYNC-MATRIX.md) and its fields marked in the inventory.

## The client: what runs and what does not

`Level.Update()` calls the managers one by one. While `VisitGuard.IsActive` is on, the patches in `Mirror/MirrorPatches.cs` skip what decides something and leave the rest running. That is from before the host's career opens until the client is back in the main menu. *Split* means that the class does both, so only a part of it is skipped.

| Called from `Level.Update` | Client | Note |
|---|---|---|
| `GameTime` | Split | Runs, but pause, speed and counters follow the host (`HospitalClock`) |
| `TopDownCameraLogic`, `LevelCameraManager` | Runs | Personal |
| `AudioListenerManager`, `HospitalAudioMixerManager`, `HospitalAudioAmbienceManager` | Runs | |
| `CursorManager` | Runs | Previews are local, confirmed actions become commands |
| `LevelScriptManager` | Off | Story runs on the host. Objectives and staff challenges hang off it |
| `ChallengeManager` | Off | |
| `Advisor` | Split | Shows messages that are waiting, looks for none |
| `WorkLifeBalanceManager`, `StaffWorkScheduler` | Off | |
| `EntityManager.Tick`, `LateTick` | Split | `MirrorComponents` sorts every component, see below |
| `BehaviourTreePool` | Off | No character thinks for itself |
| `QueuePathManager` | Runs | Only calculates where a queue stands. Who is in it comes from the host (M2.11) |
| `CharacterManager` | Split | People do what `PeopleReceiver` got from the host. `MirrorPeople` updates looks and status icons. No needs or behaviour |
| `AutomaticSlidingDoorsCollision` | Runs | Uses character positions |
| `MonoBeastManager` | Split | The cursor changes, the beasts stand still |
| `CharacterLookAtManager` | Runs | Visual only |
| `TimerManager` | Off | Only behaviour trees make timers |
| `TimelineManager` | Split | Goes to the host's date and still counts each day itself, so menus hear about it. What else listens is in `HostOnly` |
| `TutorialManager` | Runs | Points at this player's own menus. The step comes from the host (M6.6) |
| `InWorldMessages`, `StatusIconManager` | Runs | |
| `JobApplicantManager` | Off | Pools come from the host. Until M4.1 the hire list says "XX Days" |
| `Radio` | Runs | Personal |
| `TannoyManager` | Runs | Changes nothing. M8.1 decides whether both hear the same |
| `AttributesManager` | Off | |
| `WorldState` | Split | Plots are not built, the marks for blocked ways fade |
| `ReputationTracker` | Off | |
| `DataViewManager`, `VisualManager`, `HospitalHUDManager` | Runs | |
| `Notifications` | Off | An unanswered message would answer itself |
| `HospitalEventLog` | Runs | Drops old entries by date, and the date comes from the host |
| `LevelStatsCapture` | Runs | A developer's log that is off in this build |
| Autosave | Runs | Hangs off the date, and `VisitGuard` stops the saving |

These do not go through `Level.Update` and need their own patch:

| | Client | Note |
|---|---|---|
| `NavPath` | Off | Unity moves a `NavMeshAgent` by itself, so people are taken out of it. Where they are comes from the host |
| Animation events | Split | Those that change needs, money, effects or items are blocked by name in `MirrorPeople`. Sounds, props and looks run |
| Vehicles that bring people | Split | They drive, but nobody gets out by their animation. People come from the host |
| New Mono Beasts | Off | An animation creates them |
| `MetagameObjectiveManager` | Off | Career goals |
| `EnvironmentRatingCalculator` | Runs | A coroutine that recalculates from the map. To be tested in M5.9 |

**Components.** `MirrorComponents` has three lists: visual ones run, a few show only their icon, and simulation ones do not run. One that is in no list does not run, and the self-test fails. When a system is finished, look there first if something does not move on the client.

Menus and buttons are not blocked yet. What a client does in them changes its own copy until the card of that system turns it into a command.

**Events.** The game has about 720 event handlers in 280 classes. Applying a result raises the same events as on the host, so each handler has one of three jobs:

| The handler | On the client | Examples |
|---|---|---|
| Shows something | Runs | Menus, `SFXManager`, `StatusIconManager`, `RoomLightingManager` |
| Keeps lists that come out the same on both sides, or cleans up after something that is gone | Runs | `Room`, `ReceptionManager`, `ItemSpawnLimits`, the energy bill |
| Decides or counts something | Blocked, the host sends the outcome | `LevelStatsDatabase`, `ReputationTracker`, `StaffWorkScheduler`, goals, challenges |

`HostOnly` lists everything that is blocked. A new sync system looks there first: whatever it covers has to arrive as a result. `FinanceManager.ModifyBalance` shows the amount in the world and leaves the balance alone. The career listens through `LevelEventsIntermediary`, which is cut off as a whole.

To check the list, use the step `raise-event all` between two dumps (`docs/TESTING.md`). The adviser's triggers still remember what they saw. Nothing reads that on a client.

`MirrorPatches` are installed at the first visit, because they take about half a second. A singleplayer game never has them.

While the career map is visible, `Level.Update` returns without running the hospital. In co-op the hospital must keep running for the other player (card M7.2).

## Applying results

Applying a result should call the game's own methods where possible, because they also update visuals, sounds and menus. The danger is that they also change money, stats and reputation. So:

1. What decides or counts is blocked on the client, at the point where it writes (`HostOnly`).
2. The outcome arrives as its own result with the final value.
3. The hash check (M2.12) finds what slipped through.

Some of the game's events are orders at the same time: `CharacterEvents.OnStaffFired` also fires the person, and `BuildEvents.OnRoomItemAdded` also ends the player's own item editing. Read `BuildEvents` and `CharacterEvents` before raising one for a result.

## The shared clock

`HospitalClock` runs on both sides while both are in the hospital.

- The host sends the time 4 times per second and at once when something changes. The client goes on by itself in between, but never into a day that the host has not reached, so its calendar never goes back.
- Either player can pause or change speed. A client's buttons show the wish at once, and time follows when the host answers.
- A menu does not stop time while two play. It does again as soon as the friend is gone.
- A story message or the career map on the host stops time for both, and the client is told why.
- When the host is silent for a second, the client's time stands still.

## People

The host sends what people look like, and the client plays it a moment later. The reasons and the trial are in [0009](decisions/0009-people-follow-what-is-seen.md).

| Class | Runs on | Job |
|---|---|---|
| `PeopleSync` | Both | Starts the classes below with a hospital and stops them with it |
| `PeopleSender` | Host | After every frame, compares each person with what was sent before. Actions at once, places 15 times per second |
| `SeenActor` | Host | The same for one set of animations: the person, the item in use, a vehicle, or something extra |
| `Playhead`, `Walk` (Core) | Client | The moment that is shown, and where somebody is between two places |
| `Stage` | Client | Keeps everything until the playhead has reached it |
| `PeopleReceiver` | Client | Moves people, and starts and ends interactions with the game's own code |
| `ActorFollower` | Client | Keeps an animation at what the host plays |
| `Newcomers`, `PersonLooks` | Both | Describe somebody new, and make the same person from it |
| `VehicleSender`, `VehicleReceiver`, `Vehicles` | Both | The buses, taxis and ambulances that bring people |
| `Ghosts` | Client | Fading in and out |

- The playhead is 0.17 seconds behind at best. A long way to the host does not matter for it, only messages that come irregularly: then it stays further behind by itself, up to about a second.
- The client's animations run up to 25% faster or slower to stay in step with the host's. Without that, each one ends a little early or late and then the wrong one follows.
- Walking and standing follow from the speed, not from the host's animations. Otherwise people twitch when they start and stop.
- Places are set twice per frame: before the animations, which need the speed, and after them, because they also move people.
- Whatever a card adds about people gets the time of the stage clock and waits for the playhead. Otherwise it happens before the person is there.
- The step `film` shows whether it works. Look at the pictures as well: numbers about places were perfect while bodies sat beside their chairs.

Missing so far: items that appear for an interaction, such as a conversation (M2.9), outfits that change later (M2.10), a VIP's own part (M6.8). Cars that only drive by are decoration, and each game has its own.

## Entity IDs

- Loaded entities already share IDs, because the save stores them.
- `Entities.Create` makes entities for a result: `EntityManager.AddEntity` then returns the IDs that the host sent, in order.
- Everything else the client makes (scenery, blueprints, an item on the cursor) gets an ID from 1,000,000,000 up. It is never sent. The game's own counter does not move.
- `Entities.Find` looks up an entity by its ID without searching the whole list. It works on both sides and never finds local ones.
- When the host confirms a placement, the client's preview is replaced by the real entity.
- `CharacterManager.TakeNextCharacterID` works the same way for the second number that people have.

Game content such as room types and illnesses is not an entity. It is sent by the asset ID that the save system already uses.

## Building

`BuildingLogic` has one current state for the room being edited. If the host applied a client's room through it, the host's own editing would break. So a remote room is applied by a separate path that performs the same steps as `BuildingLogic.ApplyRoomChanges` and leaves the current state alone.

Editing takes a **lock** on a room, item or staff member. The host owns all locks, and releases them on finish, cancel, timeout or disconnect.

## Joining

1. Connect: the player accepts a Steam invite or chooses "Join Game" in the friends list, or enters an address. `InviteFlow` first brings them to the main menu. If that ends something it asks, and it saves their own hospital. Then the handshake checks versions, game build and base content.
2. Host waits until nobody edits a room or carries something, because the game drops both when it loads (`docs/GAME-INTERNALS.md`). Then it pauses and serializes `Metagame` and `Level` to memory, plus co-op state the game does not save (locks, open decisions).
3. Host sends it in chunks. The game's loading screen covers the host's hospital and its clock stands still, so nothing can change. Esc on the host stops the joining.
4. Client loads it from a temporary folder, using the game's normal loading. From here until it is back in the main menu, `VisitGuard` protects its own saves, profile, Steam statistics and achievements.
5. Client reports ready, and the host plays on. The client shows the hospital but does not simulate, so everything but the clock stands in the moment of the snapshot until M2 sends what happens.

From the launcher, step 1 happens by itself. The launcher writes the player's choice into `BepInEx\tphcoop-start.txt` (`StartRequest`), and the mod reads and deletes it at the start. It counts for 10 minutes and for one start. It is a file and not a command line option, because other programs can read the command line and the friend's address is private. The game has the last word about a career slot: the launcher only sees files, so an existing career is never replaced, and one that cannot be read is not taken for an empty slot.

When the host closes the hospital or loads another one, the client goes back to the main menu, stays connected and receives the next snapshot from there.

| Class | Runs on | Job |
|---|---|---|
| `SnapshotSender`, `SnapshotReceiver` (Core) | Host, client | Transfer, progress, timeouts |
| `HospitalSharing` | Host | Waits for a good moment, stops the clock, covers the screen |
| `HospitalVisit` | Client | Opens the hospital and leads back to the main menu |
| `VisitGuard`, `VisitGuardPatches` | Client | Keeps the player's own game untouched |
| `TimeFreeze` | Host | Holds the clock while the client joins |
| `PeopleSync` | Both | People, see above |
| `MirrorPatches`, `HostOnly`, `MirrorComponents`, `MirrorPeople` | Client | Keep the hospital from simulating |
| `HospitalClock` | Both | One clock, see above |
| `Entities` | Both | Shared IDs, see above |

Rejoining, changing hospital and full resync all use these steps.

## Only the base game

`ContentFilter` hides DLC, Prime items and custom items as long as there is a session or a visit. It can only turn a yes into a no. Switching works in an open hospital, so a host who stops hosting has everything back at once.

A hospital that already contains such content is not shared (`HospitalStatus` *not only base game*). The host reads what it is and can go on playing or open another hospital.

## When the connection ends

| | Host | Client |
|---|---|---|
| The other one leaves or closes the game | Plays on, reads why | Goes to the main menu, reads why |
| Network gone, or the other game crashed | The same after about 5 seconds | The same after about 5 seconds |
| The other game stands still, for example while it loads | Waits, because the connection runs on its own thread | The same |
| While the client is joining | The loading screen goes away | Finishes loading, then goes to the main menu |
| Afterwards | Waits for the next player | Can join again or play alone, without a restart |

## Must always be true

- Outside a co-op session, every patch does nothing.
- The host never waits on the client during normal play. Joining, travelling, cutscenes and ceremonies are the only exceptions, and each has a timeout.
- The client's real save folder is never written.
- A result carries everything needed to apply it. The client never rolls its own random numbers for shared state.
- A resync is logged as a bug, even when it repairs the problem.
