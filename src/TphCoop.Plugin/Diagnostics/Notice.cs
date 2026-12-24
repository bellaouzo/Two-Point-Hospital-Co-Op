using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TH20;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TphCoop.Plugin.Diagnostics;

/// <summary>
/// The mod's messages during play, made of the game's own parts. What the player has to read comes in the game's message
/// window. Short news shows at the top for a few seconds and never gets in the way of a click.
/// </summary>
internal sealed class Notice : MonoBehaviour
{
    public const string Title = "Co-op";

    private const string Outline = "T_UI_Panel_o16px_i14px_t2px_2x_border";

    private const float SecondsToRead = 5, FadeTime = 0.25f;
    private const float WidestText = 620, PaddingX = 28, PaddingY = 14;

    // Below the bar that the game shows at the top while a room is built.
    private const float FromTop = 96;

    // In the main menu, the logo and the buttons take the left part.
    private const float CentreInMenu = 0.71f;

    // The window's own colour is see-through, and white text on it cannot be read above a bright loading screen.
    private static readonly Color s_panelColor = new(0.12f, 0.2f, 0.24f, 0.94f);

    private static Notice? s_notice;

    private readonly Queue<string> _toRead = new();
    private App? _app;
    private string? _reading;
    private int _boxSeenAt;
    private CanvasGroup? _news;
    private RectTransform _panel = null!;
    private TMP_Text _text = null!;
    private float _until;

    public static void Prepare(GameObject host)
    {
        s_notice = host.AddComponent<Notice>();
        MainMenuPatch.Reached += app => s_notice._app = app;
    }

    /// <summary>For what the player must know, such as why it ended. Waits until the game can show a window.</summary>
    public static void Read(string text)
    {
        if (s_notice is { } notice && notice._reading != text && !notice._toRead.Contains(text))
        {
            notice._toRead.Enqueue(text);
        }
    }

    /// <summary>For news, such as a friend who joined.</summary>
    public static void Say(string text) => s_notice?.ShowNews(text, Time.unscaledTime + SecondsToRead);

    /// <summary>Like news, but stays until <see cref="Release"/>.</summary>
    public static void Hold(string text) => s_notice?.ShowNews(text, float.PositiveInfinity);

    public static void Release()
    {
        if (s_notice is { } notice && float.IsPositiveInfinity(notice._until))
        {
            notice._until = 0;
        }
    }

    /// <summary>Takes back everything, because the co-op menu shows by itself how things are.</summary>
    public static void Withdraw()
    {
        if (s_notice is not { } notice)
        {
            return;
        }

        notice._toRead.Clear();
        notice._until = 0;
        if (notice._reading != null)
        {
            notice._reading = null;
            notice._app!.MessageBox.Hide();
        }
    }

    private void Update()
    {
        if (_app == null)
        {
            return;
        }

        try
        {
            _reading = _app.MessageBox.IsVisible && _app.MessageBox.BodyText == _reading ? _reading : null;
            PressWithKeyboard(_app.MessageBox);
            FadeNews();
            if (_toRead.Count > 0 && CanShowWindow(_app))
            {
                _reading = _toRead.Dequeue();
                _app.MessageBox.Show(Title, _reading, "OK");
            }
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(Notice), exception);
        }
    }

    private static bool CanShowWindow(App app) =>
        !app.IsLoading && !App.IsQuitting && !app.MessageBox.IsVisibleOrClosing && !app.LoadSaveProgressScreen.IsVisible
        && (app.OpeningScreen.IsVisible || app.Level != null || app.MetagameMap is { IsVisible: true });

    /// <summary>The game closes its window with Esc, but has no key for the button. This only acts on the mod's own windows.</summary>
    private void PressWithKeyboard(MessageBox box)
    {
        if (!box.IsVisible || box.TitleText != Title)
        {
            _boxSeenAt = 0;
        }
        else if (_boxSeenAt == 0)
        {
            // The key that opened the window must not close it at once.
            _boxSeenAt = Time.frameCount;
        }
        else if (Time.frameCount > _boxSeenAt && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            Part<Button>(box, "_acknowledgeButton").onClick.Invoke();
        }
    }

    /// <summary>Called in the middle of other work, which must go on when a message cannot be shown.</summary>
    private void ShowNews(string text, float until)
    {
        try
        {
            if (_app != null)
            {
                ShowNews(_app, text, until);
            }
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(Notice), exception);
        }
    }

    private void ShowNews(App app, string text, float until)
    {
        if (_news == null)
        {
            BuildNews(app.MessageBox);
        }

        _text.text = text;
        var size = _text.GetPreferredValues(text, WidestText, float.PositiveInfinity);
        _panel.sizeDelta = new Vector2(Mathf.Min(size.x, WidestText) + (2 * PaddingX), size.y + (2 * PaddingY));
        _panel.anchorMin = _panel.anchorMax = new Vector2(app.OpeningScreen.IsVisible ? CentreInMenu : 0.5f, 1);
        _until = until;
    }

    private void FadeNews()
    {
        if (_news == null)
        {
            return;
        }

        var target = Time.unscaledTime < _until ? 1 : 0;
        _news.alpha = Mathf.MoveTowards(_news.alpha, target, Time.unscaledDeltaTime / FadeTime);
        _news.gameObject.SetActive(_news.alpha > 0 || target > 0);
    }

    private void BuildNews(MessageBox box)
    {
        var like = box.GetComponentInParent<Canvas>().rootCanvas;
        var canvas = new GameObject("Coop news", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        if (like.GetComponent<CanvasScaler>() is { } scale && scale != null)
        {
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = scale.uiScaleMode;
            scaler.referenceResolution = scale.referenceResolution;
            scaler.screenMatchMode = scale.screenMatchMode;
            scaler.matchWidthOrHeight = scale.matchWidthOrHeight;
            scaler.scaleFactor = scale.scaleFactor;
        }

        _news = canvas.gameObject.AddComponent<CanvasGroup>();
        _news.alpha = 0;
        _news.blocksRaycasts = _news.interactable = false;

        var back = Part<Image>(box, "_bgPanelImage");
        var panel = new GameObject("Panel", typeof(RectTransform)).AddComponent<Image>();
        panel.transform.SetParent(canvas.transform, false);
        panel.sprite = back.sprite;
        panel.type = back.type;
        panel.color = s_panelColor;
        _panel = panel.rectTransform;
        _panel.pivot = new Vector2(0.5f, 1);
        _panel.anchoredPosition = new Vector2(0, -FromTop);

        // All panels of the game have a white line around them.
        if (Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(sprite => sprite.name == Outline) is { } outline)
        {
            var border = new GameObject("Border", typeof(RectTransform)).AddComponent<Image>();
            border.transform.SetParent(_panel, false);
            border.sprite = outline;
            border.type = Image.Type.Sliced;
            border.rectTransform.anchorMin = Vector2.zero;
            border.rectTransform.anchorMax = Vector2.one;
            border.rectTransform.offsetMin = border.rectTransform.offsetMax = Vector2.zero;
        }

        _text = Instantiate(Part<TextMeshProUGUI>(box, "_bodyText"), _panel);
        _text.richText = false;
        _text.enableAutoSizing = false;
        _text.margin = Vector4.zero;
        _text.fontSize = 26;
        _text.enableWordWrapping = true;
        _text.alignment = TextAlignmentOptions.Center;
        _text.rectTransform.anchorMin = Vector2.zero;
        _text.rectTransform.anchorMax = Vector2.one;
        _text.rectTransform.offsetMin = new Vector2(PaddingX, PaddingY);
        _text.rectTransform.offsetMax = new Vector2(-PaddingX, -PaddingY);
    }

    private static T Part<T>(MessageBox box, string field) where T : class =>
        AccessTools.Field(typeof(MessageBox), field)?.GetValue(box) as T ?? throw new MissingFieldException(nameof(MessageBox), field);
}
