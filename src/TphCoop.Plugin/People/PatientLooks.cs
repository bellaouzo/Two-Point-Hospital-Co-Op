using System;
using System.Collections.Generic;
using HarmonyLib;
using TH20;
using TphCoop.Core.Messages;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>Takes a patient's looks apart into content IDs, and puts the same looks together again.</summary>
internal static class PatientLooks
{
    private static readonly AccessTools.FieldRef<CharacterVisual, Material?> s_skin = Field<Material?>("_skinToneMaterial");
    private static readonly AccessTools.FieldRef<CharacterVisual, Material?> s_eyes = Field<Material?>("_eyeMaterial");
    private static readonly AccessTools.FieldRef<CharacterVisual, Material?> s_eyelids = Field<Material?>("_eyeLidMaterial");
    private static readonly AccessTools.FieldRef<CharacterVisual, ModularMeshMaterialBindings?> s_hair = Field<ModularMeshMaterialBindings?>("_hairMeshMaterialBindings");
    private static readonly AccessTools.FieldRef<CharacterVisual, CharModule.Mask?> s_mask = Field<CharModule.Mask?>("_mask");
    private static readonly AccessTools.FieldRef<CharacterVisual, List<CharModule.CharModuleAssets>?> s_maskParts = Field<List<CharModule.CharModuleAssets>?>("_maskModuleAssets");

    public static Looks Read(Patient patient)
    {
        var (level, visual) = (patient.Level, patient.Visual);
        return new Looks(
            GameContent.IdOf(level, s_skin(visual)),
            GameContent.IdOf(level, s_eyes(visual)),
            GameContent.IdOf(level, s_hair(visual)),
            GameContent.IdOf(level, s_mask(visual)),
            Read(level, visual.CharModuleAssets),
            Read(level, s_maskParts(visual)));
    }

    /// <summary>Does what <see cref="Patient.CreateVisuals"/> does, but without rolling dice.</summary>
    public static void Build(Patient patient, in Looks looks)
    {
        var (level, visual, illness) = (patient.Level, patient.Visual, patient.Illness);
        if (illness.particleFX != null)
        {
            visual.SetParticleFX(illness.particleFX, illness.particleRoot);
        }

        var skin = GameContent.Find<Material>(level, looks.Skin);
        s_skin(visual) = skin;
        s_eyes(visual) = GameContent.Find<Material>(level, looks.Eyes);
        s_hair(visual) = GameContent.Find<ModularMeshMaterialBindings>(level, looks.Hair);
        s_eyelids(visual) = patient.Definition.EyeLidsSkinMaterialSelection.FindMatchingMaterial(skin);
        s_mask(visual) = GameContent.Find<CharModule.Mask>(level, looks.Mask);
        s_maskParts(visual) = Find(level, looks.MaskParts);
        visual.CharModuleAssets.Clear();
        visual.CharModuleAssets.AddRange(Find(level, looks.Body));
        visual.RestoreModules();
        if (illness.SkinSelectionOverride != null)
        {
            visual.SetSkinSelectionOverride(illness.SkinSelectionOverride);
        }

        foreach (var component in illness._components ?? Array.Empty<EntityComponent>())
        {
            patient.AddComponent(MustCallDestroyOnInstance.CreateInstance(component));
        }
    }

    private static AccessTools.FieldRef<CharacterVisual, T> Field<T>(string name) => AccessTools.FieldRefAccess<CharacterVisual, T>(name);

    private static Looks.Part[] Read(Level level, List<CharModule.CharModuleAssets>? parts)
    {
        var result = new Looks.Part[parts?.Count ?? 0];
        for (var i = 0; i < result.Length; i++)
        {
            var part = parts![i];
            result[i] = new Looks.Part(
                GameContent.IdOf(level, part.Prefab),
                GameContent.IdOf(level, part.Material0),
                GameContent.IdOf(level, part.Material1),
                (byte)part.MaterialMode0,
                (byte)part.MaterialMode1,
                (byte)part.Tags);
        }

        return result;
    }

    private static List<CharModule.CharModuleAssets> Find(Level level, IReadOnlyList<Looks.Part> parts)
    {
        var result = new List<CharModule.CharModuleAssets>(parts.Count);
        foreach (var part in parts)
        {
            if (GameContent.Find<GameObject>(level, part.Shape) is { } shape)
            {
                result.Add(new CharModule.CharModuleAssets(
                    shape,
                    (CharModule.Tags)part.Tags,
                    GameContent.Find<Material>(level, part.Material0),
                    GameContent.Find<Material>(level, part.Material1),
                    (CharModule.MaterialMode)part.Use0,
                    (CharModule.MaterialMode)part.Use1));
            }
        }

        return result;
    }
}
