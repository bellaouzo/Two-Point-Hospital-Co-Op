using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TH20;
using TH20.Analytics;

namespace TphCoop.Plugin.Mirror;

/// <summary>
/// Everything in the game that decides or counts something, and so only runs on the host. When a guest applies a result, the
/// game tells all its parts about it. Those in this list then stay quiet, because the host sends what they would have done.
/// What only shows something keeps running, and so does bookkeeping that comes out the same on both sides.
/// </summary>
internal static class HostOnly
{
    /// <summary>Stands for all event handlers of a class: its own methods that start with "On" and cannot be overridden.</summary>
    private const string Handlers = "*";

    private static readonly Dictionary<Type, string> s_methods = new()
    {
        // Once per frame.
        [typeof(LevelScriptManager)] = "Update",
        [typeof(ChallengeManager)] = "Update OnTimelineUpdated",
        [typeof(BehaviourTreePool)] = "Tick",
        [typeof(MonoBeast)] = "Update",
        [typeof(TimerManager)] = "Update",
        [typeof(JobApplicantManager)] = "Update",
        [typeof(AttributesManager)] = "Update",
        [typeof(HospitalPlot)] = "Update OnObjectiveCompleted",
        [typeof(MetagameObjectiveManager)] = "Update",

        // Unity's walking system would pull people to another place.
        [typeof(NavPath)] = "PutBackInNavWorld BecomeKinematic StopBeingKinematic WarpInternal",

        // Dice for what somebody does while they stand, walk or use something.
        [typeof(SMB_CharacterController)] = "ChooseIdle ChooseWalk",
        [typeof(SMB_RandomTransition)] = "OnStateEnter",

        // Using an item changes needs and money.
        [typeof(ObjectInteraction)] = "ApplyAttributeModifiers",

        // An unanswered message answers itself after a while.
        [typeof(Notifications)] = "Update",

        // Called by animations: a new Mono Beast, and the people who get out of a vehicle.
        [typeof(MonoBeastSpawnEventListener)] = "SpawnBeast",
        [typeof(VehicleAnimationEventListener)] = "ArrivedEvent",

        // Money. FinanceManager.ModifyBalance has its own patch, because a guest should see the amount.
        [typeof(FinanceManager)] = "ModifyBalanceFromObjectInteraction OnPatientReceivedDiagnosis OnPatientReceivedTreatment PayBillsAndWages",
        [typeof(LoanManager)] = "OnTimelineUpdated OnMonthlyStatsUpdated OnReputationChangedEvent",
        [typeof(HospitalFailState)] = Handlers,

        // Numbers and records.
        [typeof(ReputationTracker)] = "Update AwardReputation *",
        [typeof(PrestigeTracker)] = "Modify",
        [typeof(LevelStatsDatabase)] = Handlers,
        [typeof(GameplayStatsTracker)] = Handlers,
        [typeof(StaffRecordManager)] = Handlers,
        [typeof(HospitalAwardsManager)] = "OnResearchPointsAdded OnResearchProjectComplete",
        [typeof(YearlyTargetsManager)] = "OnYearCompleted",
        [typeof(HospitalEventLog)] = "AddEvent",
        [typeof(NextPatientSelector)] = Handlers,
        [typeof(LevelAnalyticsManager)] = Handlers,

        // The career listens to the hospital through this one.
        [typeof(LevelEventsIntermediary)] = "OnLevelLoaded",

        // Research, marketing and training.
        [typeof(ResearchManager)] = "CheckProjectPrerequisites OnGhostCaptured OnPatientReceivedDiagnosis OnPatientReceivedTreatment OnRoomItemDestroyed",
        [typeof(MarketingCampaignComponent)] = "OnTimelineUpdated",
        [typeof(RoomLogicMarketing)] = "OnRoomClosed OnRoomOpened OnStaffDrop",
        [typeof(RoomLogicResearch)] = "OnStaffDrop",
        [typeof(RoomLogicTrainingRoom)] = Handlers,
        [typeof(GuestTrainers)] = "OnStaffReadyToStartTraining",
        [typeof(GuestTrainer)] = "OnRoomDeleted",

        // Mostly passes on news, but these also roll for a ghost, make others react and mark who got stuck.
        [typeof(CharacterEvents)] = "CharacterNavFailure InteractionNavFailure PatientDied StaffQualificationComplete TriggerGlobalCharacterAction",

        // What people do next. The scheduler still knows who works here.
        [typeof(WorkLifeBalanceManager)] = "Update OnStaffAssignedJob",
        [typeof(StaffWorkScheduler)] = "Update AddPriorityStaff AddRoomJobs CancelUpgradeJob CreateFireJob CreateMaintenanceJob "
            + "CreateUpgradeJob OnEnterEditFloorPlanState OnGhostCaptured OnGhostDestroyed OnGhostSpawned OnRoomItemAdded "
            + "OnRoomItemCancelRepair OnRoomItemDestroyed OnRoomItemRemoved OnRoomItemRequestRepair OnStaffDrop OnStaffFired "
            + "OnStaffPickup OnStaffTakeBreak RemoveClosedRoomJobs RemoveFireJob RemoveMaintenanceJob RemoveRoomJobs RemoveUpgradeJob",
        [typeof(JobFire)] = "OnRoomItemAdded",
        [typeof(Character)] = "OnEnterEditFloorPlanState OnRoomBuiltEvent",
        [typeof(SatisfyNeedsComponent)] = Handlers,
        [typeof(RoomItemReceptionComponent)] = "OnStaffCompletedJob",
        [typeof(MonoBeastManager)] = "OnCursorSelectObject OnRoomBuiltEvent",
        [typeof(MonoBeastHide)] = "OnRoomItemRemoved",

        // Events and challenges.
        [typeof(ChallengeEarthquakePatients)] = Handlers,
        [typeof(ChallengeEpidemic)] = Handlers,
        [typeof(ChallengeHorde)] = Handlers,
        [typeof(ChallengeSpecialPatient)] = Handlers,
        [typeof(ChallengeVIP)] = Handlers,
        [typeof(StaffChallenge)] = Handlers,
        [typeof(StaffChallengeResignation)] = Handlers,

        // The adviser would say it twice, because the host sends what he says.
        [typeof(Advisor)] = "OnCampaignEnded OnResearchProjectComplete OnTrainingCourseFinished",

        // Saving by date.
        [typeof(Level)] = "OnTimelineUpdated",
    };

    /// <summary>These are different in each derived class.</summary>
    private static readonly (Type Base, string Method)[] s_overridden =
    {
        (typeof(Character), "OnRoomBecameInvalid"),
        (typeof(LevelObjective), "OnTimelineUpdated"),
        (typeof(Challenge), "OnChallengeTimelineUpdated"),
    };

    /// <exception cref="MissingMethodException">A method in the list is not in this version of the game.</exception>
    public static IReadOnlyList<MethodBase> FindMethods()
    {
        var types = AccessTools.GetTypesFromAssembly(typeof(Level).Assembly);
        var found = new HashSet<MethodBase>();
        foreach (var (type, names) in s_methods.Select(pair => (pair.Key, pair.Value.Split(' '))))
        {
            foreach (var name in names)
            {
                found.UnionWith(name == Handlers ? HandlersOf(type) : Named(type, name));
            }
        }

        foreach (var (type, method) in s_overridden)
        {
            found.UnionWith(Named(type, method));
            found.UnionWith(types.Where(other => other.IsSubclassOf(type))
                .SelectMany(other => other.GetMethods(AccessTools.allDeclared)).Where(other => other.Name == method));
        }

        // Every goal of a task counts by itself, and there are more than fifty kinds.
        found.UnionWith(types.Where(type => type.IsSubclassOf(typeof(ObjectiveSubGoal)) && !type.ContainsGenericParameters)
            .SelectMany(HandlersOf));
        return found.ToList();
    }

    private static IEnumerable<MethodBase> Named(Type type, string name)
    {
        var methods = type.GetMethods(AccessTools.allDeclared).Where(method => method.Name == name).ToList();
        return methods.Count > 0 && methods.All(method => method.ReturnType == typeof(void))
            ? methods
            : throw new MissingMethodException(type.FullName, name);
    }

    private static IEnumerable<MethodBase> HandlersOf(Type type) =>
        type.GetMethods(AccessTools.allDeclared).Where(method => method.Name.StartsWith("On", StringComparison.Ordinal)
            && method.ReturnType == typeof(void) && !method.IsStatic && !method.IsAbstract && (!method.IsVirtual || method.IsFinal));
}
