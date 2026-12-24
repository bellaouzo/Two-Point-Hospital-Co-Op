using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using TphCoop.Plugin.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TphCoop.Plugin.Development;

/// <summary>The steps of a scripted test run that use the menus like a player.</summary>
internal static class DevUi
{
    /// <summary>
    /// Clicks in the middle of the button with this text. Like with a real mouse, whatever is on top gets the click, so a
    /// covered button is a problem.
    /// </summary>
    /// <returns>Null when it worked, otherwise what is wrong.</returns>
    public static string? TryClick(string text)
    {
        var button = FindText(text)?.GetComponentInParent<Selectable>();
        if (button == null)
        {
            return $"There is no button '{text}' on the screen.";
        }

        var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        var rect = (RectTransform)button.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center)),
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(button.transform))
        {
            return $"'{text}' cannot be clicked. On top of it is {(hits.Count == 0 ? "nothing" : hits[0].gameObject.name)}.";
        }

        pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = hits[0];
        var target = button.gameObject;
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        return null;
    }

    /// <summary>"Address=127.0.0.1" fills the box next to the label "Address".</summary>
    public static void Type(string entry)
    {
        var parts = entry.Split(new[] { '=' }, 2);
        var field = FindText(parts[0])?.transform.parent.GetComponentInChildren<TMP_InputField>()
            ?? throw new InvalidOperationException($"There is no text box '{parts[0]}' on the screen.");
        field.text = parts[1];
    }

    public static void Key(string name) => UnityEngine.Object.FindObjectOfType<CoopMenu>().PressKey(name switch
    {
        "tab" => KeyCode.Tab,
        "up" => KeyCode.UpArrow,
        "down" => KeyCode.DownArrow,
        "enter" => KeyCode.Return,
        _ => KeyCode.Escape,
    });

    /// <summary>True when this text is somewhere on the screen.</summary>
    public static bool Shows(string text) =>
        UnityEngine.Object.FindObjectsOfType<TMP_Text>().Any(label => label.text.IndexOf(text, StringComparison.Ordinal) >= 0);

    private static TMP_Text? FindText(string text) =>
        UnityEngine.Object.FindObjectsOfType<TMP_Text>().FirstOrDefault(label => label.text == text);
}
