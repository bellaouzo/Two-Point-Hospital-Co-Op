using System;
using System.Runtime.Serialization;
using HarmonyLib;
using TH20;
using TphCoop.Core.Messages;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>Looks into the game's vehicles, and makes one that drives and brings nobody.</summary>
internal static class Vehicles
{
    private static readonly AccessTools.FieldRef<ArrivalMethodVehicle, GameObject?> s_instance = Field<GameObject?>("_vehicleInstance");
    private static readonly AccessTools.FieldRef<ArrivalMethodVehicle, Animator?> s_animator = Field<Animator?>("_vehicleAnimator");
    private static readonly AccessTools.FieldRef<ArrivalMethodVehicle, VehicleAnimationEventListener?> s_listener =
        Field<VehicleAnimationEventListener?>("_animationEventListener");

    private static readonly AccessTools.FieldRef<ArrivalMethodVehicle, int> s_stop = Field<int>("_spawnID");

    /// <summary>Null when it has driven away.</summary>
    public static GameObject? Instance(ArrivalMethodVehicle vehicle) => s_instance(vehicle) is { } instance && instance != null ? instance : null;

    public static Animator? Animator(ArrivalMethodVehicle vehicle) =>
        s_animator(vehicle) is { } animator && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null
            ? animator
            : null;

    public static int Stop(ArrivalMethodVehicle vehicle) => s_stop(vehicle);

    /// <summary>Unity names a copy after what it was copied from.</summary>
    public static byte ModelOf(ArrivalMethodVehicle vehicle)
    {
        var models = ((ArrivalMethodVehicleDefinition)vehicle.Definition).RandomVehiclePrefabs;
        var name = Instance(vehicle)?.name ?? "";
        for (var i = 0; models != null && i < models.Length; i++)
        {
            if (name.StartsWith(models[i].name, StringComparison.Ordinal))
            {
                return (byte)i;
            }
        }

        return 0;
    }

    /// <summary>The game's constructor picks a model by itself and wants a passenger, so this does its work.</summary>
    public static ArrivalMethodVehicle? Create(ArrivalMethodVehicleDefinition definition, in VehicleActed acted)
    {
        if (!definition.ValidArrivalComponent(acted.Stop))
        {
            return null;
        }

        var stop = definition.GetArrivalComponent(acted.Stop);
        var models = definition.RandomVehiclePrefabs;
        var instance = definition is ArrivalMethodItemDefinition
            ? definition.SetupVehicle(stop)
            : UnityEngine.Object.Instantiate(models is { Length: > 0 } ? models[acted.Model % models.Length] : definition.VehiclePrefab, stop.GetTransform());
        var animator = instance.GetComponentInChildren<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.runtimeAnimatorController = definition.VehicleAnimGraph;

        var vehicle = (ArrivalMethodVehicle)FormatterServices.GetUninitializedObject(typeof(ArrivalMethodVehicle));
        AccessTools.Field(typeof(ArrivalMethodVehicle), "_definition").SetValue(vehicle, definition);
        AccessTools.Field(typeof(ArrivalMethodVehicle), "_spawnID").SetValue(vehicle, acted.Stop);
        s_instance(vehicle) = instance;
        s_animator(vehicle) = animator;

        // Its animation says when it is out of sight.
        var listener = animator.gameObject.AddComponent<VehicleAnimationEventListener>();
        listener.Method = vehicle;
        s_listener(vehicle) = listener;
        return vehicle;
    }

    private static AccessTools.FieldRef<ArrivalMethodVehicle, T> Field<T>(string name) =>
        AccessTools.FieldRefAccess<ArrivalMethodVehicle, T>(name);
}
