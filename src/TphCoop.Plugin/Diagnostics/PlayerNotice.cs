using UnityEngine;

namespace TphCoop.Plugin.Diagnostics;

/// <summary>
/// Tells the player that something is wrong, such as why co-op is off. It uses only Unity itself, because the game's own menus may not work as expected
/// on an unsupported build.
/// </summary>
internal sealed class PlayerNotice : MonoBehaviour
{
    private const float Width = 640;

    private string _message = "";

    public static void Show(GameObject host, string message)
    {
        // One at a time: a new message replaces the old one.
        var notice = host.GetComponent<PlayerNotice>();
        (notice != null ? notice : host.AddComponent<PlayerNotice>())._message = message;
    }

    /// <summary>Removes a message that is no longer true.</summary>
    public static void Hide(GameObject host) => Destroy(host.GetComponent<PlayerNotice>());

    private void OnGUI()
    {
        // Drawn for a 1080p screen and scaled from there, or it would be tiny on a large one.
        var scale = Mathf.Max(1f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));

        // The default window is see-through, and unreadable on top of the game's logo.
        var area = new Rect((Screen.width / scale - Width) / 2, 20, Width, 120);
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.1f, 0.12f, 0.15f), 0, 0);
        GUILayout.BeginArea(area, GUI.skin.window);
        GUILayout.Label(_message);
        if (GUILayout.Button("OK"))
        {
            Destroy(this);
        }

        GUILayout.EndArea();
    }
}
