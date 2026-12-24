using System;
using HarmonyLib;
using I2.Loc;
using TH20;
using TH20.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TphCoop.Plugin.Menu;

/// <summary>Builds menu parts out of copies of the main menu's own, so they look, sound and move the same.</summary>
internal sealed class MenuParts
{
    private static readonly Color s_fieldColor = new(0.13f, 0.16f, 0.19f, 1);
    private static readonly Color s_selectedColor = new(1, 0.85f, 0.25f, 1);

    private readonly GameObject _button;
    private readonly TMP_Text _text;
    private readonly Image _panel;
    private readonly Image _border;

    public MenuParts(OpeningScreenMenu menu)
    {
        var settings = Part<DynamicButton>(menu, "_settingsButton");
        _button = settings.transform.parent.gameObject;
        _text = settings.GetComponentInChildren<TMP_Text>(true);

        var screenshot = Part<Image>(menu, "_screenshotImage").transform;
        while (screenshot.name != "Screenshot")
        {
            screenshot = screenshot.parent != null ? screenshot.parent : throw new MissingMemberException("The main menu has no screenshot panel.");
        }

        _panel = screenshot.Find("Mask").GetComponent<Image>();
        _border = screenshot.Find("Border").GetComponent<Image>();
        Content = (RectTransform)_button.transform.parent;
    }

    /// <summary>The part of the main menu that holds its buttons.</summary>
    public RectTransform Content { get; }

    /// <summary>
    /// Makes the main menu's buttons lower, so that the list is as high as it was without the added button. Otherwise it
    /// would run under the logo and over the icons below it.
    /// </summary>
    public void MakeRoomInMainMenu()
    {
        const float height = 55;
        foreach (Transform row in Content)
        {
            if (row.name.StartsWith("Coop ", StringComparison.Ordinal)
                || row.name is "SaveSlotsButtonLayout" or "SandboxButtonLayout" or "SettingsButtonLayout" or "QuitButtonLayout")
            {
                SetHeight(row.gameObject, height);
            }
        }

        // This one stands at the bottom of a larger panel with the career's picture.
        var button = (RectTransform)Content.Find("ContinueButtonLayout/ContinueButton");
        button.anchoredPosition -= new Vector2(0, (button.sizeDelta.y - height) / 2);
        button.sizeDelta = new Vector2(button.sizeDelta.x, height);
    }

    /// <summary>A copy of the Settings button, with its outer layout object. Works in the main menu's own list.</summary>
    public DynamicButton Button(Transform parent, string text, Action onPress)
    {
        var outer = UnityEngine.Object.Instantiate(_button, parent);
        outer.name = $"Coop {text}";
        outer.SetActive(true);
        var button = outer.GetComponentInChildren<DynamicButton>(true);
        button.onPrimaryDown.AddListener(() => onPress());
        SetText(button.GetComponentInChildren<TMP_Text>(true), text);
        return button;
    }

    public TMP_Text Text(Transform parent, string text, float size, float height, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var label = UnityEngine.Object.Instantiate(_text, parent);
        SetText(label, text);
        label.enableAutoSizing = false;
        label.fontSize = size;
        label.alignment = alignment;
        label.enableWordWrapping = true;
        label.raycastTarget = false;
        SetHeight(label.gameObject, height);
        return label;
    }

    /// <summary>A label with a box to type in.</summary>
    public TMP_InputField Field(Transform parent, string label, string value, int maxLength, bool isPassword = false)
    {
        var row = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
        row.SetParent(parent, false);
        SetHeight(row.gameObject, 58);

        var name = Text(row, label, 26, 58, TextAlignmentOptions.MidlineLeft);
        Place(name.rectTransform, 0, 0.36f);

        var box = Image(row, "Box", _panel, s_fieldColor);
        box.raycastTarget = true;
        Place(box.rectTransform, 0.36f, 1);
        box.gameObject.SetActive(false);

        var area = new GameObject("Text area", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        area.SetParent(box.transform, false);
        Stretch(area, 14, 6);
        var text = Text(area, "", 28, 46, TextAlignmentOptions.MidlineLeft);
        text.enableWordWrapping = false;
        Stretch(text.rectTransform, 0, 0);

        // Added while the box is off, because the field needs its text part before it starts.
        var field = box.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = area;
        field.textComponent = text;
        field.fontAsset = text.font;
        field.pointSize = 28;
        field.characterLimit = maxLength;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.contentType = isPassword ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        field.customCaretColor = true;
        field.caretColor = Color.white;
        field.caretWidth = 3;
        field.selectionColor = new Color(0.07f, 0.66f, 0.78f, 0.7f);
        field.text = value;
        box.gameObject.SetActive(true);
        return field;
    }

    /// <summary>An empty copy of the main menu's button list, in the same place.</summary>
    public RectTransform Page(string name)
    {
        var page = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        page.SetParent(Content.parent, false);
        page.SetSiblingIndex(Content.GetSiblingIndex() + 1);
        page.anchorMin = Content.anchorMin;
        page.anchorMax = Content.anchorMax;
        page.pivot = Content.pivot;
        page.anchoredPosition = Content.anchoredPosition;
        page.sizeDelta = Content.sizeDelta;

        var backing = UnityEngine.Object.Instantiate(Content.Find("Backing"), page);
        (backing.GetComponent<LayoutElement>() ?? backing.gameObject.AddComponent<LayoutElement>()).ignoreLayout = true;

        var layout = page.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(30, 30, 10, 10);
        layout.spacing = 12;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        page.gameObject.SetActive(false);
        return page;
    }

    /// <summary>The mark around the part that the keyboard acts on.</summary>
    public RectTransform SelectionFrame(Transform parent)
    {
        var frame = Image(parent, "Selection", _border, s_selectedColor);
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return frame.rectTransform;
    }

    public static void SetHeight(GameObject part, float height)
    {
        var layout = part.GetComponent<LayoutElement>();
        layout = layout != null ? layout : part.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;
        layout.flexibleHeight = 0;
    }

    public static void Stretch(RectTransform part, float x, float y)
    {
        part.anchorMin = Vector2.zero;
        part.anchorMax = Vector2.one;
        part.offsetMin = new Vector2(x, y);
        part.offsetMax = new Vector2(-x, -y);
    }

    public static void SetText(TMP_Text label, string text)
    {
        // The game's translation component would put the old text back.
        if (label.GetComponent<Localize>() is { } localize && localize != null)
        {
            UnityEngine.Object.DestroyImmediate(localize);
        }

        label.richText = false;
        label.text = text;
    }

    public static T Part<T>(object owner, string field) where T : class =>
        AccessTools.Field(owner.GetType(), field)?.GetValue(owner) as T
            ?? throw new MissingFieldException(owner.GetType().Name, field);

    private static Image Image(Transform parent, string name, Image like, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = like.sprite;
        image.type = UnityEngine.UI.Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Place(RectTransform part, float left, float right)
    {
        part.anchorMin = new Vector2(left, 0);
        part.anchorMax = new Vector2(right, 1);
        part.offsetMin = part.offsetMax = Vector2.zero;
    }
}
