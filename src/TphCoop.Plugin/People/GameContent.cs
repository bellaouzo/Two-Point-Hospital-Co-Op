using TH20;

namespace TphCoop.Plugin.People;

/// <summary>Things that belong to the game itself, by the number that the save system gives them. 0 stands for none.</summary>
internal static class GameContent
{
    public static int IdOf(Level level, object? thing)
    {
        // Something that Unity has destroyed equals null, but only for Unity's own comparison.
        if (thing == null || (thing is UnityEngine.Object asset && asset == null))
        {
            return 0;
        }

        return level.App.AssetIDs.Reverse.TryGetValue(thing, out var id) ? id : 0;
    }

    public static T? Find<T>(Level level, int id)
        where T : class
        => id != 0 && level.App.AssetIDs.TryGetValue(id, out var thing) ? thing as T : null;
}
