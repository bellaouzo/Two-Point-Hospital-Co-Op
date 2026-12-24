using System;
using HarmonyLib;
using TH20;
using TMPro;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;
using TphCoop.Plugin.Steam;
using UnityEngine;
using UnityEngine.UI;

namespace TphCoop.Plugin.Menu;

/// <summary>Shows the connection in the pause menu, with a button to end it. Does nothing outside a session.</summary>
[HarmonyPatch(typeof(PauseMenu), nameof(PauseMenu.Setup))]
internal static class PauseMenuPatch
{
    private const float RowHeight = 40;

    public static SessionRunner? Runner { get; set; }

    public static SteamLobby? Steam { get; set; }

    [HarmonyPostfix]
    private static void Postfix(
        App app, Button ____resumeButton, Button ____quickSaveButton, Button ____quickLoadButton, Button ____restartLevelButton,
        Button ____quitToMapButton, Button ____quitToMenuButton, Button ____quitToDesktopButton)
    {
        try
        {
            if (Runner?.Current is { } session)
            {
                AddRows(app, Runner, session, ____resumeButton);
                if (!session.IsHost)
                {
                    // These belong to the host's career. "Leave co-op" leads to the main menu.
                    foreach (var button in new[] { ____quickSaveButton, ____quickLoadButton, ____restartLevelButton, ____quitToMapButton, ____quitToMenuButton })
                    {
                        button.gameObject.SetActive(false);
                    }

                    // The game's own question offers to save.
                    ____quitToDesktopButton.onClick.RemoveAllListeners();
                    ____quitToDesktopButton.onClick.AddListener(() => app.MessageBox.ShowAsYesNo(
                        "Co-op", "Leave your friend's hospital and close the game?", "Yes", "Cancel", app.QuitGameDontSave));
                }
            }
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(PauseMenuPatch), exception);
        }
    }

    private static void AddRows(App app, SessionRunner runner, CoopSession session, Button resume)
    {
        var list = resume.transform.parent;
        var panel = (RectTransform)list.parent;
        KeepAtTop((RectTransform)panel.Find("Title text"), panel);
        var canInvite = Steam?.CanInvite == true;
        panel.sizeDelta += new Vector2(0, RowHeight * (!session.IsHost ? -3 : canInvite ? 3 : 2));

        var status = UnityEngine.Object.Instantiate(resume, list);
        status.name = "Coop status";
        status.transform.SetSiblingIndex(0);
        status.interactable = false;
        status.transform.Find("Background").gameObject.SetActive(false);
        var label = status.GetComponentInChildren<TMP_Text>(true);
        MenuParts.SetText(label, "");
        label.color = Color.white;
        status.gameObject.AddComponent<StatusLine>().Prepare(runner, label);

        var leave = AddButton(resume, session.IsHost ? "Stop hosting" : "Leave co-op");
        if (canInvite)
        {
            AddButton(resume, "Invite friend").onClick.AddListener(Steam!.Invite);
        }

        leave.onClick.AddListener(() => app.MessageBox.ShowAsYesNo(
            "Co-op",
            session.IsHost ? "Stop hosting? Your friend leaves, and you play on alone." : "Leave your friend's hospital?",
            "Yes",
            "Cancel",
            () =>
            {
                session.Leave();
                leave.gameObject.SetActive(false);
            }));
    }

    /// <summary>Goes right below "Resume". Copies do not take over the action that the game gave to the original.</summary>
    private static Button AddButton(Button resume, string text)
    {
        var button = UnityEngine.Object.Instantiate(resume, resume.transform.parent);
        button.name = $"Coop {text}";
        button.transform.SetSiblingIndex(resume.transform.GetSiblingIndex() + 1);
        MenuParts.SetText(button.GetComponentInChildren<TMP_Text>(true), text);
        return button;
    }

    /// <summary>The title takes a share of the panel's height, so another height would stretch or squash it.</summary>
    private static void KeepAtTop(RectTransform title, RectTransform panel)
    {
        var height = title.rect.height;
        var top = panel.rect.yMax - title.localPosition.y - title.rect.yMax;
        title.anchorMin = new Vector2(0, 1);
        title.anchorMax = Vector2.one;
        title.sizeDelta = new Vector2(title.sizeDelta.x, height);
        title.anchoredPosition = new Vector2(title.anchoredPosition.x, -top - (height * (1 - title.pivot.y)));
    }

    private sealed class StatusLine : MonoBehaviour
    {
        private SessionRunner _runner = null!;
        private TMP_Text _label = null!;

        public void Prepare(SessionRunner runner, TMP_Text label)
        {
            _runner = runner;
            _label = label;
        }

        private void Update()
        {
            var session = _runner.Current;
            var text = session == null ? "Not connected"
                : session.FriendName == null ? "Waiting for your friend"
                : session.RoundTrip == null ? session.FriendName
                : $"{session.FriendName}, {session.RoundTrip} ms";
            if (_label.text != text)
            {
                _label.text = text;
            }
        }
    }
}
