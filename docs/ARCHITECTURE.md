# Architecture

This is the design the code will follow. So far the projects, the loader, the test tools, the direct IP connection, the message format and the handshake exist. M1 and M2 will test the riskier parts. When the code and this file disagree, fix one of them in the same change.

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
| Launcher, planned | What players start: installs the mod, settings, host and join ([0006](decisions/0006-launcher.md), [design](design/launcher/README.md)) | Core |

`ITransport` and the direct IP transport live in Core. The Steam transport goes in the plugin, because it uses the game's Steamworks library.

From the bottom up:

| Part | Job |
|---|---|
| `ITransport` | Moves bytes on three channels, and says why a connection ended |
| `MessageLink` | Turns bytes into checked messages and hands each to the code that asked for it |
| `CoopSession` | Connects, does the handshake, measures the delay and notices the end |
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

`Level.Update()` calls the managers one by one. This is the plan for the client. *Split* means the class mixes visuals and simulation, so parts of it must be switched off separately.

| Called from `Level.Update` | Client | Note |
|---|---|---|
| `GameTime` | Split | Clock and speed follow the host |
| `TopDownCameraLogic`, `LevelCameraManager` | Runs | Personal |
| `AudioListenerManager`, `HospitalAudioMixerManager`, `HospitalAudioAmbienceManager` | Runs | |
| `CursorManager` | Runs | Previews are local, confirmed actions become commands |
| `LevelScriptManager` | Off | Story runs on the host |
| `ChallengeManager` | Off | |
| `Advisor` | Split | Triggers off, display on |
| `WorkLifeBalanceManager`, `StaffWorkScheduler` | Off | |
| `EntityManager.Tick` | Split | Components need sorting into visual and simulation |
| `BehaviourTreePool` | Off | No character thinks for itself |
| `QueuePathManager` | Split | Lists come from the host |
| `CharacterManager` | Split | No spawning or attribute changes, visuals still update |
| `AutomaticSlidingDoorsCollision` | Runs | Uses character positions |
| `MonoBeastManager` | Split | |
| `CharacterLookAtManager` | Runs | Visual only |
| `TimerManager` | Split | Shared timers off, visual timers on |
| `TimelineManager` | Split | Date follows the host, and each listener needs a decision |
| `TutorialManager` | Split | Step comes from the host |
| `InWorldMessages`, `StatusIconManager` | Runs | |
| `JobApplicantManager` | Off | Pools come from the host |
| `Radio` | Runs | Personal |
| `TannoyManager` | Split | Plays what the host sends |
| `AttributesManager` | Off | |
| `WorldState` | Split | |
| `ReputationTracker` | Off | |
| `DataViewManager`, `VisualManager`, `HospitalHUDManager` | Runs | |
| `Notifications` | Split | Messages come from the host |
| `HospitalEventLog` | Split | Entries come from the host |
| `LevelStatsCapture` | Off | |
| Autosave | Off | |

Managers that are not in `Level.Update` but react to events (`FinanceManager`, `ResearchManager`, `PrestigeTracker`, `LevelStatsDatabase`, `GameplayStatsTracker` and others) need their event handlers sorted in the same way. That is card M2.2.

While the career map is visible, `Level.Update` returns without running the hospital. In co-op the hospital must keep running for the other player (card M7.2).

## Applying results

Applying a result should call the game's own methods where possible, because they also update visuals, sounds and menus. The danger is that they also change money, stats and reputation. So:

1. While a result is applied, a flag marks the code as "applying from network".
2. Simulation handlers are switched off on the client at the point where they write state. `FinanceManager.ModifyBalance` is the model example: on the client it does nothing, and the balance arrives as its own result.
3. A debug build reports any write to synced state that happens without that flag.

## Entity IDs

- Loaded entities already share IDs, because the save stores them.
- Scenery is the exception. It is not saved, so each side numbers it differently ([GAME-INTERNALS.md](GAME-INTERNALS.md)).
- When the client creates an entity for a result, `EntityManager.AddEntity` returns the ID that the host sent.
- Everything else the client creates (blueprints, an item on the cursor) gets an ID from a reserved high range and is never sent.
- When the host confirms a placement, the client's preview is replaced by the real entity.

Game content such as room types and illnesses is not an entity. It is sent by the asset ID that the save system already uses.

## Building

`BuildingLogic` has one current state for the room being edited. If the host applied a client's room through it, the host's own editing would break. So a remote room is applied by a separate path that performs the same steps as `BuildingLogic.ApplyRoomChanges` and leaves the current state alone.

Editing takes a **lock** on a room, item or staff member. The host owns all locks, and releases them on finish, cancel, timeout or disconnect.

## Joining

1. Connect: a Steam invite or "Join game" opens the lobby and starts a peer-to-peer session, or the player enters an address. Then the handshake checks versions, game build and base content.
2. Host waits until nobody edits a room or carries something, because the game drops both when it loads (`docs/GAME-INTERNALS.md`). Then it pauses and serializes `Metagame` and `Level` to memory, plus co-op state the game does not save (locks, open decisions).
3. Host sends it in chunks and queues every result that happens afterwards.
4. Client loads it from a temporary folder, using the game's normal loading.
5. Client reports ready, receives the queued results, and play continues.

Rejoining, changing hospital and full resync all use these steps.

## Must always be true

- Outside a co-op session, every patch does nothing.
- The host never waits on the client during normal play. Joining, travelling, cutscenes and ceremonies are the only exceptions, and each has a timeout.
- The client's real save folder is never written.
- A result carries everything needed to apply it. The client never rolls its own random numbers for shared state.
- A resync is logged as a bug, even when it repairs the problem.
