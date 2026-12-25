# Sync matrix

Every system in the base game and how it will sync. The generated inventory ([tools/state/inventory.csv](../tools/state/inventory.csv)) lists the exact fields: 2,508 in 64 systems. Behaviour trees save their inner state as one unreadable block, and only the host needs it. This table is the overview for people.

**How it syncs**
- **Results:** the host sends each change.
- **Stream:** the host sends regular updates.
- **Derived:** the client works it out from other synced state.
- **Personal:** each player has their own.

**Status:** Planned, Building, Testing, Done.

## Session and time

| System | Main classes | How | Player actions | Card | Status |
|---|---|---|---|---|---|
| Connection and invites | `SteamManager`, `SteamMatchmaking`, `SteamNetworking` | Not synced state | Invite, join, leave | M1.1, M1.2, M1.4, M1.11 | Built, Steam not tested on two PCs |
| Level and career snapshot | `SaveSystem`, `Level`, `Metagame` | Full copy on join | | M1.5 to M1.7 | Testing |
| Entity IDs | `EntityManager`, `Entity` | Assigned by host | | M2.3 | Testing |
| Clock, speed, pause | `GameTime`, `TimelineManager` | Stream | Pause, change speed | M2.4 | Testing |
| Timers | `TimerManager`, `Timer` | Results | | M6.13 | Planned |

## World and building

| System | Main classes | How | Player actions | Card | Status |
|---|---|---|---|---|---|
| Rooms | `Room`, `FloorPlan`, `BuildingLogic`, `WorldState` | Results | Build, edit, move, copy, delete, open, close, rename | M3.3 to M3.5, M3.9 | Planned |
| Items | `RoomItem`, `CursorRoomItem` | Results | Place, move, rotate, sell | M3.6 | Planned |
| Wall and floor styles | `RoomCustomisations` | Results | Restyle | M3.7 | Planned |
| Plots | `HospitalPlot`, `HospitalMap` | Results | Buy | M3.8 | Planned |
| Room templates | `RoomTemplatesManager` | Personal | Placing one builds a normal room | M3.10 | Planned |
| Navigation | `WorldState`, `NavMesh`, `RoomBuildingNavMesh` | Derived | | M3.11 | Planned |
| Machines | `RoomItemMaintenanceComponent`, `RoomItemUpgradeComponent`, `RoomItemFlammableComponent` | Results, slow stream for wear | Repair, upgrade, cancel | M4.16 | Planned |
| Litter and hygiene | `ItemSpawnLimits`, `HospitalAttributeMap` | Results | | M4.15 | Planned |
| Environment maps | `HospitalAttributeMap`, `EnvironmentRatingCalculator` | Derived, to be tested | | M5.9 | Planned |
| Custom items | `UGCDefinitionsFixUp`, `RoomItemDefinitionUGC` | To be decided | | M8.9 | Planned |

## People

| System | Main classes | How | Player actions | Card | Status |
|---|---|---|---|---|---|
| Spawn and despawn | `CharacterManager`, `ArrivalsManager`, `DeparturesManager` | Results | | M2.6, M4.9 | Testing |
| Movement | `NavPath`, `Character` | Stream | | M2.7 | Testing |
| Animation and interactions | `CharacterAnimationController`, `ObjectInteraction` | Results | | M2.8, M2.9 | Animations testing, interactions building |
| Looks and names | `CharacterVisual`, `CharacterNameGenerator` | Results | Rename, change outfit | M2.10, M4.8 | Building, only when somebody arrives |
| Queues | `Room`, `QueuePathManager`, `ReceptionManager` | Results | Reorder, move, call in | M2.11, M4.12 | Planned |
| Applicants | `JobApplicantManager`, `JobApplicantPool` | Results | Hire | M4.1 | Planned |
| Carrying staff | `CursorStaffHeld`, `StaffPickedUpState` | Stream while held | Pick up, drop | M4.2 | Planned |
| Staff records | `Staff`, `StaffRecordManager`, `CharacterTraits` | Results | Fire, promote, change pay | M4.3, M4.7 | Planned |
| Jobs | `StaffWorkScheduler`, `Job` | Results | Assign jobs, set priority | M4.4 | Planned |
| Needs, mood and breaks | `CharacterAttributes`, `WorkLifeBalanceManager` | Slow stream | Break policy | M4.5, M4.11 | Planned |
| Training | `RoomLogicTrainingRoom`, `GuestTrainers` | Results | Start a course | M4.6 | Planned |
| Diagnosis and treatment | `Patient`, `Treatment` | Results | Choose treatment, send home | M4.10, M4.12 | Planned |
| Deaths and ghosts | `GhostComponent`, `JobGhost` | Results | | M4.13 | Planned |
| Visitors and VIPs | `Visitor`, `VIPComponent`, `VIPAppraisal` | Results | | M4.14, M6.8 | Planned |
| Mono Beasts | `MonoBeastManager`, `MonoBeast` | Stream | Shoot | M4.17 | Planned |

## Money and management

| System | Main classes | How | Player actions | Card | Status |
|---|---|---|---|---|---|
| Balance | `FinanceManager` | Results | | M5.1, M5.4 | Planned |
| Loans | `LoanManager` | Results | Borrow, repay | M5.2 | Planned |
| Prices and policy | `PriceModifiers`, `HospitalPolicy` | Results | Change settings | M5.3 | Planned |
| Reputation | `ReputationTracker` | Results | | M5.5 | Planned |
| Prestige and hospital level | `PrestigeTracker` | Results, partly derived | | M5.6 | Planned |
| Research | `ResearchManager` | Results | Assign, remove | M5.7 | Planned |
| Marketing | `MarketingManager`, `MarketingCampaignComponent` | Results | Start, cancel | M5.8 | Planned |
| Stats and event log | `LevelStatsDatabase`, `GameplayStatsTracker`, `HospitalEventLog` | Results | | M5.10 | Planned |
| Awards and yearly targets | `HospitalAwardsManager`, `YearlyTargetsManager` | Results | | M5.11 | Planned |
| Fail state | `HospitalFailState` | Results | Host restarts | M5.12 | Planned |

## Story and events

| System | Main classes | How | Player actions | Card | Status |
|---|---|---|---|---|---|
| Hospital scripts | `LevelScriptManager` | Host only, results sent | | M6.1 | Planned |
| Objectives | `Objective`, `LevelObjective`, `ObjectiveSubGoal` | Results | | M6.2 | Planned |
| Stars | `RewardStar`, `MetagameHospitalRecord` | Results | | M6.3 | Planned |
| Inbox and decisions | `Notifications`, `InboxMenu` | Results | First answer counts | M6.4 | Planned |
| Advisor | `Advisor` | Results | Closing it is personal | M6.5 | Planned |
| Tutorials | `TutorialManager` | Results | Either player completes a step | M6.6 | Planned |
| Challenges | `ChallengeManager`, `Challenge` | Results | Accept, decline | M6.7 | Planned |
| Epidemics | `ChallengeEpidemic`, `CursorVaccinate` | Results | Vaccinate | M6.9 | Planned |
| Disasters | `ChallengeEarthquake` | Results | | M6.10 | Planned |
| Patient waves | `ChallengeHorde` | Results | | M6.11 | Planned |
| Staff challenges | `StaffChallengeManager` | Results | Accept, decline | M6.12 | Planned |

## Career

| System | Main classes | How | Player actions | Card | Status |
|---|---|---|---|---|---|
| Career state | `Metagame` | Results | | M7.1 | Planned |
| Career map | `MetagameMap` | View is personal, progress is results | | M7.2 | Planned |
| Changing hospital | `App`, `Level` | New snapshot | Propose, confirm | M7.3 | Planned |
| Unlocks and cutscenes | `MetagameCutsceneManager` | Results | Skip | M7.4 | Planned |
| Kudosh and items | `Metagame`, `RewardSilver` | Results | Unlock | M7.5 | Planned |
| Career goals, organisation | `MetagameObjectiveManager` | Results | Rename | M7.6 | Planned |
| Research between hospitals | `Metagame`, `ResearchManager` | Results | | M7.7 | Planned |
| Saving | `SaveSystem` | Host only | Client can ask for a save | M7.8 | Planned |
| Sandbox | `GameModeSandbox`, `SandboxSettings` | Results | Host sets it up | M7.11 | Planned |
| Remix hospitals | `RewardRemixBadge` | Results | | M7.12 | Planned |
| Online extras | `SuperBugProjectManager`, `CollaborativePortfolio` | To be decided | | M8.7 | Planned |
| Achievements and career stats | `PlatformStatsAndAchievements`, `CareerStatsManager` | To be decided | | M8.8 | Planned |

## Sound and screen

| System | Main classes | How | Card | Status |
|---|---|---|---|---|
| Tannoy | `TannoyManager` | Results | M8.1 | Planned |
| Radio | `Radio` | Personal | M8.1 | Planned |
| Sound effects and particles | `SFXManager`, `AudioEmitter` | Derived, plus some results | M8.2 | Planned |
| Status icons | `StatusIconManager`, `InWorldMessages` | Derived | M8.3 | Planned |
| Data views | `DataViewManager` | Personal view of synced data | M8.4 | Planned |
| Menus | `MenuBase` | Personal view of synced data | M8.5 | Planned |
| Camera, selection, settings | `TopDownCameraLogic`, `CursorSelect`, `Preferences` | Personal | | Planned |
| Partner presence | New | Stream | M3.12, M8.10 | Planned |

## DLC

Filled in by card DLC.1. Known DLC-looking systems in the code include ambulances, time portals, electricity, aliens, robot janitors and subway arrivals. Being in the code does not prove that a system is DLC-only, so check each one.
