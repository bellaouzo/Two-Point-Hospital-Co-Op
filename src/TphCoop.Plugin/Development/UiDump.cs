using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TphCoop.Plugin.Development;

/// <summary>Writes the layout of every menu that is loaded. The game's menus are only complete while it runs.</summary>
internal static class UiDump
{
    public static void Write(string path)
    {
        var text = new StringBuilder();
        foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>().Where(canvas => canvas.transform.parent == null || canvas.isRootCanvas))
        {
            text.Append("=== ").Append(canvas.gameObject.scene.name).Append(" order ").Append(canvas.sortingOrder).Append('\n');
            Add(text, canvas.transform, 0);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ToString());
    }

    private static void Add(StringBuilder text, Transform item, int depth)
    {
        text.Append(' ', depth * 2).Append(item.gameObject.activeSelf ? "" : "(off) ").Append(item.name);
        if (item is RectTransform rect)
        {
            text.Append(string.Format(
                CultureInfo.InvariantCulture,
                " [{0:0},{1:0} size {2:0}x{3:0} anchors {4:0.##},{5:0.##}-{6:0.##},{7:0.##}]",
                rect.anchoredPosition.x, rect.anchoredPosition.y, rect.rect.width, rect.rect.height,
                rect.anchorMin.x, rect.anchorMin.y, rect.anchorMax.x, rect.anchorMax.y));
        }

        foreach (var component in item.GetComponents<Component>().Where(part => part != null && part is not Transform and not CanvasRenderer))
        {
            text.Append(' ').Append(component.GetType().Name);
            switch (component)
            {
                case TMP_Text label:
                    text.Append($"('{label.text.Replace("\n", "\\n")}' {label.font.name} {label.fontSize:0})");
                    break;
                case Text label:
                    text.Append($"('{label.text.Replace("\n", "\\n")}' {(label.font != null ? label.font.name : "?")} {label.fontSize})");
                    break;
                case Image image:
                    text.Append($"({(image.sprite != null ? image.sprite.name : "-")} #{ColorUtility.ToHtmlStringRGBA(image.color)})");
                    break;
            }
        }

        text.Append('\n');
        foreach (Transform child in item)
        {
            Add(text, child, depth + 1);
        }
    }
}
