# Game internals

Notes on how Two Point Hospital works, from reading version **1.29.52+2022-06-10.1022**. Names only: never paste game code here.

Each section says how sure we are. *Read* means seen in the code. *Guess* means it still needs a test in the running game.

## Basics (read)

| | |
|---|---|
| Engine | Unity 2020.3.12f1, 64-bit, Mono |
| Main code | `TPH_Data/Managed/Assembly-CSharp.dll`, namespace `TH20` |
| Runtime libraries | `mscorlib` 4.x style, with no `netstandard.dll` shipped |
| Behaviour trees | Behavior Designer (`BehaviourDesignerRuntime.dll`) |
| Serializer | Full Inspector's `fsSerializer`, with `MessagePack.dll` also present |
| Input | Rewired |
| Text | I2 Localization, TextMesh Pro |
| Online | Steamworks.NET 11.0.0 (SDK 1.42), PlayFab |

## Start and main loop (read)

- `MainScript` is the Unity object. It creates `App` and forwards `Update` and `LateUpdate`.
- `App` owns the save system, the game mode and level loading (`LoadLevel`, `UnloadLevelIfLoaded`).
- `GameMode` is `GameModeCareer` or `GameModeSandbox`, and it owns `Metagame` (the career) and `MetagameMap`.
- `Level` is one running hospital. It creates every manager in its constructor and updates them in a fixed order.
- When the career map is visible, `Level.Update` only updates the radio.

### Startup order (tested)

1. `Bootstrapper.Awake` starts a coroutine that sets up the platform, then calls `Directories.Initialise` and loads the preferences.
2. The first use of `Directories` runs its static constructor, which asks Unity for the data path.
3. That call is what starts BepInEx, so **plugins wake up while the static constructor of `Directories` is still running**. Anything a plugin writes to that class in `Awake` is overwritten a moment later.
4. A prefix on `Directories.Initialise` is the first safe moment. It runs before the game reads or writes any file.

The next scene, `SplashScreen`, shows a video, a logo and a legal notice, and starts to load the main scene only after that. It prepares nothing meanwhile, so `SkipIntroPatch` loads at once. That is the only change outside a session, and `SkipIntro` in the mod's settings file (`BepInEx\config`) turns it off.

About 30 seconds after the start, or 12 without the intro (measured), `App` creates the game's own log and deletes old ones, and then the main menu (`OpeningScreen.Show`) appears.

Running without focus is fine: `Application.runInBackground` keeps an unfocused copy at full speed. Measured with two copies side by side, both at about 145 fps with clocks that advanced equally.

General lesson: do not change static fields of game classes in `Awake` without checking them again later.

## Why the simulation is not repeatable (read)

- Movement and timers use Unity's variable frame time.
- `RandomUtils.GlobalRandomInstance` is a `System.Random` with no fixed seed, shared by the whole game. `UnityEngine.Random` is also used in many places.
- Walking uses Unity's `NavMeshAgent`, through `NavPath`.
- `BehaviourTreePool` can limit how many trees it ticks per frame, so character decisions depend on frame rate. A debug variable, `EnableBehaviourTreeTickSlicing`, controls this.
- Many places loop over dictionaries, whose order is not guaranteed.

## Time (read)

- `GameTime` holds the clock, the speed index and three pause reasons: by user, by menu and "super paused".
- It sets `Time.timeScale` directly.
- `HUD.IsPauseTimeMenuOpen` pauses the game while certain menus are open. This is what co-op has to change.
- `TimelineManager.OnTimelineUpdated` announces day, month and year changes. Month end and autosave hang off it.

`GameTime.IsSuperPaused` is the pause that the player cannot end. The career map, story windows and the mod all use it, and each sets it back to off when it closes. `UpdateTimeScale` runs after every change, so `TimeFreeze` hooks in there.

- A day is 4 seconds at normal speed (`GameAlgorithms.Config.SecondsPerDay`).
- Ordinary menus pause in two ways: menus with `IPauseTimeMenu` are counted by the HUD, and `TrainingMenu` sets `IsPausedByMenu`. Story messages (`MessagePresenter`) and the career map use `IsSuperPaused`.
- The month end runs inside `LevelStatsDatabase.OnTimelineUpdated`, which also pays bills and wages.

## Events (read)

- Most events are public delegates in `BuildEvents`, `CharacterEvents`, `ObjectiveEvents`, `ChallengeEvents` and in the managers. A few, such as `OnStaffHired` and `OnStarAwarded`, are a `GameEvent_Base` with a list of listeners, and call a method with a fixed name (`OnStaffHiredEvent`).
- `Level.AddTimelineUpdateListener` is a second way to hear about each day.
- Chains are common: `OnPatientReceivedTreatment` makes `FinanceManager` charge, and its own event then reaches statistics, reputation and staff records.
- `BuildEvents` and `CharacterEvents` also listen to themselves and carry out orders, for example `DestroyCharacter`, `StaffFired`, `RoomItemDestroy`.

## What moves without `Level.Update` (read)

- `NavMeshAgent`: `NavPath` only gives it a target. Unity then moves the person as long as `Time.timeScale` is above 0. `NavPath.RemoveFromNavWorld` switches the agent off.
- Animations: `AnimationEventListener.Event` hands events to callbacks by name. "Modify" changes needs and takes money for a vending machine, "SpawnRoomItem" and "SpawnRandomItem" drop litter, "TriggerCharacterAction" makes others react.
- `VehicleAnimationEventListener.ArrivedEvent` lets people out of a vehicle, and `MonoBeastSpawnEventListener.SpawnBeast` creates a Mono Beast.
- People have root motion on, so an animation can shift them a little: up to 0.7 units on a client that stood still for a minute (tested). With `Animator.applyRootMotion` off, the same movement goes into the body, which then sits beside the person's place (tested).
- `SMB_CharacterController` chooses walking or standing from `Character.MovementSpeed`, which is saved.
- Behaviour trees are set to manual, so only `BehaviourTreePool.Tick` and `LevelScriptManager.Update` run them.
- `TimerManager` is only filled by the behaviour tree task `WaitNamed`.

## Entities (read)

- `Entity` has an ID and a list of `EntityComponent`. Components derived from `EntityTickComponent` are ticked by `EntityManager`.
- The ID is set once in the constructor, from `EntityManager.AddEntity`, which counts up. It is saved.
- `EntityManager.GetEntityByID` searches a list, which is slow for frequent lookups.
- `RoomItem`, `Room` and `Character` types are entities. An item exists as a `RoomItem` as soon as it is on the cursor, before it is placed.
- `ShouldSave()` separates saved entities from temporary ones.
- **Scenery is not saved** (`LandscapeRoomItem`), but it does get entity IDs. Loading creates it again with **new** IDs and moves `EntityManager._currentID` on, by 1,740 in one test. So the host and a client that just joined have different IDs for scenery, and different next IDs. On a client, scenery therefore gets IDs from a range of its own. All saved entities keep their IDs (tested).

## Saving (read)

- `SaveData` holds the `Level`. `MetagameSaveData` holds the `Metagame`. The whole object graph is serialized.
- Members are saved unless marked `DontSave`. That makes the save a complete list of the game's lasting state.
- Game content is stored by numeric asset ID instead of being written out.
- `App.AssetIDs` holds all of these IDs, 66,539 in this build. They are made once when the game starts, from asset IDs, asset names and paths, and nothing adds to them later (read). Two copies get the same list (tested), so its hash is what the handshake compares. *Guess:* it is also the same when the two players own different DLC. Card M1.9 can check that.
- There are 3 slots under `Cloud/<account>/Saves/Slot1..3`. Hospitals use `.sav`, the career uses `career.csav`, and room templates use `.tsav`.
- `Directories.CachedPersistentDataPath` is the root of every data path. `SaveSystem` copies paths from it into static fields, so a redirect must happen before `SaveSystem` is first used (tested).
- Using `SaveSystem` before the platform is set up makes its static constructor fail, and the class stays broken for the rest of the run: the game then loads forever (tested). **Patching one of its methods at start-up counts as using it.** Install such patches when the main menu opens.
- All file access goes through `PlatformFileManager`, which hands it to `StandaloneSave`. That is the lowest place, and `VisitGuard` blocks writes there. Only local preferences, the radio playlist's folder and the Workshop list are written elsewhere.
- `SaveLocationForSlot` is the start of every path into a save slot.
- A loaded career changes more than its save (read): `UserProfile` (`user_profile.sav`, shared by all slots, also kept in memory), Steam statistics, achievements (`MetagameMap.CheckForAchievements` runs whenever the career map opens) and the online summary for friends (`OnlineMetadataManager`, only if `GameMode.OnlineFeaturesEnabled`).
- `GameMode.AllowGameToBeSaved` is asked by quick save, quick load, their keys and saving the career. Autosave and the saves when quitting do not ask.
- `Level.RestoreFromSave` rebuilds the unsaved managers and restores the rest in a fixed order.

### File format (tested)

A 24-byte header (signature, version, header size, unused, packed size, full size), then a small MessagePack header with a thumbnail, then the body: **JSON packed with LZ4**. The JSON is not quite standard (`NaN`, `\a`, `\0`).

- `$id` and `$ref` connect objects that are used more than once. The numbers depend on writing order and mean nothing between two saves.
- `$type` is written only when the real type differs from the declared one. It is written where the object is defined, not where it is referred to.
- Negative IDs are game content, from `AssetIDMapping`. They are the same in every copy of the same build.
- Nesting follows the first reference found, so most of a hospital is written somewhere under `_buildingLogic`. The path in the file says nothing about which system owns something.

### Which fields are saved (tested)

`SaveSchema` in the state tool repeats the rules of `fsMetaType`. It matches every save checked so far exactly, with no field missing or left over. In short: all fields, private ones too, and automatic properties with a getter and a setter. Not saved: `DontSave`, static, delegates, and get-only properties.

### Measured

| | Medium hospital (12 staff, 12 patients) | The same with 150 more patients | With 300 more |
|---|---|---|---|
| Hospital, packed | 354 KB | 690 KB | 991 KB |
| Hospital, as JSON | 1.8 MB | 4.2 MB | |
| Hospital, time the game stands still | 0.2 seconds | 0.4 seconds, the first time up to 0.6 | 0.4 seconds, the first time 0.5 |
| Career, packed | 37 KB in 0.02 seconds | 38 KB in 0.02 seconds | 35 KB in 0.02 seconds |
| Load, with the scene already loaded once | About 4 seconds | | |

The extra patients come from the game's own debug command. A hospital that is also large in rooms and items has not been measured yet, because there is no such test save.

### What loading changes (tested)

Saving, loading and saving again gives the same state except for a few fields. `tools/state/allowed-differences.csv` lists them with reasons. Two copies that load the same save are the same as each other, apart from that list.

- Props in a character's hands disappear until their next animation.
- Reloading a hospital does not reload the career. Its state in memory goes on.

### Saving to memory (tested)

`SaveSystem.SaveLevelImplementationInner` and `SaveMetagameImplementationInner` build the whole file and hand it to `PlatformFileManager.Save` in one call. `SnapshotCapture` stops the bytes there, so nothing reaches the disk. The result is a complete `.sav` and `.csav`, and singleplayer loads them as normal saves. All of it happens within one frame, so time cannot go on in between.

Serializing works at any moment. The game's autosave does not check for one either. What differs is how well the result loads:

| Moment | After loading |
|---|---|
| Normal play, also with 150 extra patients | The same hospital, apart from two animation values |
| Staff member in the hand | They are put down and lose their job. Two patients lost what they were doing |
| Room being edited | `BuildingLogic.RestoreFromSave` cancels the edit. The room opens again, and its door gets a **new ID** |

So a snapshot for a joining player has to wait until the host has finished: `BuildingLogic.CurrentState` is `Null` and `CursorSelect` is the active cursor mode. `SnapshotCapture.IsGoodMoment` checks this.

## Events (read)

Most changes are announced through plain C# delegates on these objects, reachable from `Level`:

| Hub | Covers |
|---|---|
| `BuildEvents` | Rooms, items, plots, upgrades, repairs, fires, cursor |
| `CharacterEvents` | Hiring, staff changes, patients, visitors, ghosts, training |
| `ObjectiveEvents` | Objectives and sub-goals |
| `ChallengeEvents` | Challenge start and end |
| `HospitalEvents` | Hospital opened and closed |
| `HUDEvents` | Menus opening and closing |

- Managers also have their own, such as `FinanceManager.OnBalanceUpdated` and `Metagame.OnStarAwarded`.
- Some events are **requests** that do the work (`OnStaffPickup`, `OnRequestStaffDrop`), and others are **announcements**. Check which before hooking one.
- The money logic listens to these events. `FinanceManager` charges for a room when the room-built event fires.

## Building (read)

- `BuildingLogic` is a state machine with one current state: new room, edit blueprint, edit objects or none.
- Accepting a room ends in `ApplyRoomChanges`. That adds up the cost, initialises the `Room`, adds items to the world, calls `WorldState.AddRoom`, closes and opens the room, and calls `WorldState.BuildRoom`.
- `WorldState.BuildRoom` updates navigation and lighting, then fires `OnRoomBuiltEvent` with the cost.
- The player's tool is a stack of `CursorMode` objects in `CursorManager`: `CursorSelect`, `CursorRoomBuild`, `CursorRoomItem`, `CursorRoomMove`, `CursorStaffHeld`, `CursorVaccinate`, `CursorMovePatientToQueue`.
- Item placement checks use a separate `RoomBuildingNavMesh`.

## People (read)

- `Character` is the base of `Patient`, `Staff` and `Visitor`. `CharacterManager` owns the lists, spawning and destruction.
- A character's look and movement come from: `CharacterVisual`, an `Animator`, a stack of animation graphs (`PushAnimationGraph`, `PopAnimationGraph`), `NavPath`, and a stack of behaviour trees.
- Using an object is an `ObjectInteraction`. It controls animation on both the character and the item, and can attach props and extra actors.
- `Character` already stores animator state for saving, which should help late joiners.
- `Character.EnableBehaviour` can turn off the behaviour tree.
- Attributes such as hunger and happiness live in `CharacterAttributes` and are updated at intervals.

Sending animations, interactions and places is enough for a client's people to look right (tested, [0009](decisions/0009-people-follow-what-is-seen.md)).

### Animations of people (read, the last three tested)

- Every use of an item is an `ObjectInteraction`, also doors, beds and conversations. `StartInteraction` gives the person and the item their animations, attaches props, creates extra actors and starts particles. `EndInteraction` undoes it and applies the effects on needs and money.
- `RoomItem.Interactions` is made from the item's definition, so an interaction can be named by its position in the list.
- `PlayAnimation`, vehicles, teleporting, turning round and a few more call `Character.PushAnimationGraph` without an item. The game blends from one set of animations to another with `BlendAnimationControllerComponent`, usually in 0.25 seconds.
- Values such as `Exit` are set in many places: behaviour trees, `ObjectInteraction`, components.
- Two animation scripts roll dice: `SMB_RandomTransition` chooses the next animation, `SMB_CharacterController` chooses how somebody stands or walks.
- A conversation is an invisible item that the game creates for it and removes afterwards.
- `App.AssetIDs` contains every animation set, material and body part of people, so all of them can be sent as content IDs.
- Unity goes on with the animations of somebody whom the camera cannot see, but does not move their body.
- `Patient` picks its looks in `CreateVisuals`. The constructor can leave that out, and `CharacterVisual.RestoreModules` builds a body from parts that are already chosen.

### Who comes and goes (read)

- There are four kinds in `CharacterManager.AllCharacters`: `Patient`, `Staff`, `Visitor`, and ghosts, which are a plain `Character` with a `GhostDefinition`. Ghosts have no body parts and no spine.
- `Staff` is made from a `JobApplicant`, and both of its useful constructors roll dice. New staff are in the list as soon as the player holds them on the cursor, before they are hired.
- `ArrivalMethodVehicle` picks a stop and a model at random. An event in the vehicle's animation lets the passengers out, and another one removes it. The number of a stop is a hash of its path in the scene.
- `GhostComponent.LateTick` fades a ghost, and also decides when it haunts, drops slime and is gone.
- People, vehicles and items have one animation layer (tested with 83 sets of animations).
- The console commands in `CharacterManager.RegsiterDebugCommands` can make people sick, angry or dead. The step `make` uses some of them.

## Story (read)

- `LevelScriptManager` runs a behaviour tree per hospital. Its action nodes create objectives, show messages, award stars and money, unlock hospitals and start challenges.
- `ChallengeManager` starts events from schedules. `Advisor` checks its own list of triggers.
- `Notifications` holds the inbox. Messages with choices have their own classes, such as `NotificationGenericDecision`.
- `MetagameCutsceneManager` plays career map cutscenes.

## Career (read)

- `Metagame` holds stars per hospital, Kudosh (called **silver** in the code), unlocked items, finished research, career goals and the organisation name.
- `LevelList` holds every hospital, including DLC ones.

## DLC (read)

- `DLCManager` keeps a set of installed DLC, filled by `DLCUtils.IsDLCInstalled`.
- Every question about DLC ends in `OSManager.IsDlcInstalled` or `IsDlcOwned`. Some code asks one, some the other. The number 0 stands for the base game.
- Rooms, items, illnesses, outfits and hospitals name their DLC in `DlcPackRequired`. Prime items are separate: `PrimeEntitlementRequired`, answered by `UserProfile.PrimeEntitlementClaimed`.
- `WorldState.SetupAvailableItems` decides what can be built. It runs when a hospital loads and can be run again at any time. Room templates decide once, when the game starts (`RoomTemplateFloorPlan.DLCItemsToRemove`).
- The save header lists the DLC of rooms and items, but not of outfits or patients.

**The game throws things away when DLC is missing**, and a save makes that permanent:

| What | Where |
|---|---|
| Outfits that staff wear are replaced | `Staff.RestoreFromSave` |
| Unlocked research with a DLC reward is removed, with its progress | `Metagame.RemoveExcludedResearchProjects` |

`ContentFilter` keeps both from happening to the host's career.

In numbers (tested): of 651 items 331 belong to a DLC and 71 to Prime. Hospital 901 offers 521 items with everything and 293 with the base game. No base-game hospital has an illness from a DLC.

- DLC code ships in the same assembly, so class names alone do not show whether the base game uses something. Check the level and item data.

## Steam (read)

- `SteamManager` starts Steam features and registers callbacks. `SteamLocalPlayer` and `OnlineManager` hold player information, and avatars are already loaded for friends.
- The bundled library has lobbies (`SteamMatchmaking`), invites (`GameLobbyJoinRequested_t`, `LobbyInvite_t`) and peer-to-peer packets (`SteamNetworking`), but not the newer networking sockets.
- `SteamRichPresence` already sets a presence value called `data`. Do not overwrite it.

- The game uses neither lobbies nor peer-to-peer packets itself, so the mod's three channels do not clash.
- The game runs the Steam callbacks once per frame on the main thread (`SteamOSManager.Update`). The mod must not run them a second time.
- An exception in a Steam callback goes to `Debug.LogException`, and from there to the game's developers. Catch everything inside.
- `App.QuitToMenu` saves the hospital, or the career on the map, and then opens the main menu. Sandbox hospitals can forbid saving (`GameMode.AllowGameToBeSaved`).
- `HKCU\Software\Valve\Steam\ActiveProcess` holds the process and the signed-in account of the Steam app. `SteamCheck` compares it with the account in the game, and hides the Steam buttons when they differ.

## Message window and career slots (tested)

- `App.MessageBox` is one window for the whole game, on top of the menus. `Show` does nothing while it is already open, and Esc closes it (`App.ProcessMessageBox`). It has no key for its button.
- `_bgPanelMaterialSolid` is empty in this build, so do not rely on it.
- The game's panels use the sprites `T_UI_Panel_o16px_...`. While a room is built, a bar covers the top 80 of 1080 lines.
- A career is `Cloud\<Steam account>\Saves\Slot1` to `Slot3`, with `career.csav` in it. `SaveSystem.GetMetagameSaveHeaderForSlot` is null for an empty slot and also for a career that cannot be read.

## Useful for testing (read)

The managers register many developer console commands, for example to spawn patients or ghosts, set attributes and change speed. **None of them exist in the release build**, because `ConsoleCommandsDatabase.RegisterCommand` is empty there. The methods behind them are still in the code and can be called directly. That is how the steps of `launch.ps1 -Run` work.

`UnhandledErrorReporter` sends errors in Unity's log to the game's developers. The mod must log through BepInEx and never through `Debug.LogError`, so that our mistakes do not end up in their reports.

## Menus (tested)

- The main menu is `OpeningScreen` with `OpeningScreenMenu`. Its buttons are `DynamicButton`, which acts when the mouse goes **down**. The pause menu has normal Unity buttons, and it is made anew each time it opens.
- Copied texts keep their `Localize` component, which puts the old text back. Remove it from the copy.
- Listeners added in code are not copied with a button.
- The main menu has no keyboard control. `EventSystem.sendNavigationEvents` is on, so Enter still presses a selected button.
- `OpeningScreen._currentOperationCoroutine` is set while a career is being opened. The menu's buttons do nothing then.

## Things outside the game that change its files (tested)

- **Single instance:** `TPH_Data/boot.config` contains `single-instance`, which allows only one running copy. `install-loader.ps1` removes it from the development copy.
- **Unity analytics:** the engine writes a `Unity` folder into the real data folder. It ignores the redirect and holds no game data.
- **Workshop list:** `ExtContentSourceWorkshop` rewrites `SubIDsLast.txt`, the last known Workshop subscriptions, in the real data folder. It asks Unity for the path directly, so the redirect does not catch it. So far the contents stayed the same. It is not a save.
- **Window size:** Unity stores it in the registry, in one place for every copy of the game, including a real one. `launch.ps1` puts the old values back after each run.
- **NVIDIA app:** it can rewrite the real `localpreferences.json` when it "optimizes" the game, even if the game never gets that far.
