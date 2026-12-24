using System;
using System.Collections.Generic;
using System.Linq;
using TH20.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TphCoop.Plugin.Menu;

/// <summary>
/// One page of the co-op menu, and its keyboard control: Tab and the arrow keys move, Enter presses, Escape goes back.
/// The game's own main menu has no keyboard control.
/// </summary>
internal sealed class MenuPage
{
    private readonly MenuParts _parts;
    private readonly RectTransform _root;
    private readonly List<Selectable> _controls = new();
    private readonly Action? _back;
    private RectTransform? _frame;

    public MenuPage(MenuParts parts, string title, Action? back)
    {
        _parts = parts;
        _back = back;
        _root = parts.Page($"Coop page {title}");
        Title = parts.Text(_root, title, 44, 58);
    }

    public TMP_Text Title { get; }

    public bool IsVisible => _root.gameObject.activeSelf;

    /// <summary>The button that Enter presses while a text box is selected.</summary>
    public DynamicButton? Main { get; private set; }

    public TMP_Text AddText(string text, float height) => _parts.Text(_root, text, 23, height);

    public TMP_InputField AddField(string label, string value, int maxLength, bool isPassword = false)
    {
        var field = _parts.Field(_root, label, value, maxLength, isPassword);
        _controls.Add(field);
        return field;
    }

    public DynamicButton AddButton(string text, Action onPress, bool isMain = false)
    {
        var button = _parts.Button(_root, text, onPress);
        MenuParts.SetHeight(button.transform.parent.gameObject, 66);
        _controls.Add(button);
        Main = isMain ? button : Main;
        return button;
    }

    public void Show(bool visible)
    {
        _root.gameObject.SetActive(visible);
        if (visible)
        {
            Select(_controls.FirstOrDefault(control => control.isActiveAndEnabled));
        }
    }

    public void HandleKey(KeyCode key, bool shift = false)
    {
        var selected = Selected();
        switch (key)
        {
            case KeyCode.Tab:
                Move(selected, shift ? -1 : 1);
                break;
            case KeyCode.DownArrow:
                Move(selected, 1);
                break;
            case KeyCode.UpArrow:
                Move(selected, -1);
                break;
            case KeyCode.Return or KeyCode.KeypadEnter:
                var button = selected as DynamicButton ?? Main;
                if (button != null)
                {
                    ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                }

                break;
            case KeyCode.Escape:
                _back?.Invoke();
                break;
        }
    }

    /// <summary>Keeps the mark around the selected part, also after a click with the mouse.</summary>
    public void UpdateFrame()
    {
        var selected = Selected();
        if (_frame == null)
        {
            _frame = _parts.SelectionFrame(_root);
        }

        _frame.gameObject.SetActive(selected != null);
        if (selected != null && _frame.parent != selected.transform)
        {
            _frame.SetParent(selected.transform, false);
            MenuParts.Stretch(_frame, -5, -5);
        }
    }

    private Selectable? Selected()
    {
        var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        return current == null ? null : _controls.FirstOrDefault(control => control.gameObject == current);
    }

    private void Move(Selectable? from, int step)
    {
        var index = from == null ? (step > 0 ? -1 : 0) : _controls.IndexOf(from);
        for (var i = 0; i < _controls.Count; i++)
        {
            index = (index + step + _controls.Count) % _controls.Count;
            if (_controls[index].isActiveAndEnabled && _controls[index].interactable)
            {
                Select(_controls[index]);
                return;
            }
        }
    }

    private static void Select(Selectable? control)
    {
        if (EventSystem.current == null)
        {
            return;
        }

        EventSystem.current.SetSelectedGameObject(control != null ? control.gameObject : null);
        if (control is TMP_InputField field)
        {
            field.ActivateInputField();
        }
    }
}
