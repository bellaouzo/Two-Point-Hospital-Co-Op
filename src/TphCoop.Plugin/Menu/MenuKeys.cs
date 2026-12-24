using UnityEngine;

namespace TphCoop.Plugin.Menu;

/// <summary>The keys that the co-op menu reacts to.</summary>
internal static class MenuKeys
{
    private static readonly KeyCode[] s_keys =
    {
        KeyCode.Tab, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape,
    };

    public static bool TryRead(out KeyCode key, out bool shift)
    {
        shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        foreach (var candidate in s_keys)
        {
            if (Input.GetKeyDown(candidate))
            {
                key = candidate;
                return true;
            }
        }

        key = KeyCode.None;
        return false;
    }
}
