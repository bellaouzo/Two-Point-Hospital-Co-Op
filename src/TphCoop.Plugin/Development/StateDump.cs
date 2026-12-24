using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FullInspector.Internal;
using FullSerializerSave;
using HarmonyLib;
using TH20;

namespace TphCoop.Plugin.Development;

/// <summary>Writes the running game's state as JSON, using the same serializer as a normal save.</summary>
internal static class StateDump
{
    public static void Write(App app, string folder, string name)
    {
        if (app.Level != null)
        {
            Write(app, "_serializerLevel", new SaveData { Level = app.Level }, Path.Combine(folder, name + ".level.json"));
        }

        if (app.Metagame != null)
        {
            var career = new MetagameSaveData { Metagame = app.Metagame };
            Write(app, "_serializerMetagame", career, Path.Combine(folder, name + ".career.json"));
        }
    }

    /// <summary>Lists the types of all game content that a save refers to by ID instead of writing it out.</summary>
    public static void WriteAssetTypes(App app, string path)
    {
        var assets = Read<BiDictionary<int, object>>(app.SaveSystem, "_assetIDs");
        var types = assets.FirstToSecond.Values.Where(asset => asset != null).Select(asset => asset.GetType().FullName).Distinct();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, types.OrderBy(type => type, StringComparer.Ordinal));
    }

    private static void Write<T>(App app, string serializer, T state, string path)
    {
        // The game sets the same two flags around its own saves.
        fiSerializationManager.DisableAutomaticSerialization = true;
        fiSerializationManager.IsInSaveOrLoad = true;
        try
        {
            var result = Read<fsSerializer>(app.SaveSystem, serializer).TrySerialize(state, out var data);
            if (result.Failed)
            {
                throw new InvalidOperationException(result.FormattedMessages);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, fsJsonPrinter.CompressedJson(data));
        }
        finally
        {
            fiSerializationManager.DisableAutomaticSerialization = false;
            fiSerializationManager.IsInSaveOrLoad = false;
        }
    }

    private static T Read<T>(object owner, string field) where T : class =>
        AccessTools.Field(owner.GetType(), field)?.GetValue(owner) as T
            ?? throw new MissingFieldException(owner.GetType().Name, field);
}
