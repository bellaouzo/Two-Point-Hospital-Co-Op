using System;
using HarmonyLib;
using TH20;
using TMPro;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;
using UnityEngine;
using UnityEngine.UI;

namespace TphCoop.Plugin.Menu;

/// <summary>Shows the connection in the pause menu, with a button to end it. Does nothing outside a session.</summary>
[HarmonyPatch(typeof(PauseMenu), nameof(PauseMenu.Setup))]
internal static class PauseMenuPatch
{
    private const float RowHeight = 40;

    public static SessionRunner? Runner { get; set; }

    [HarmonyPostfix]
    private static void Postfix(App app, Button ____resumeButton)
    {
        try
        {
            if (Runner?.Current is { } session)
            {
                AddRows(app, Runner, session, ____resumeButton);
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
        panel.sizeDelta += new Vector2(0, RowHeight * 2);

        var status = UnityEngine.Object.Instantiate(resume, list);
        status.name = "Coop status";
        status.transform.SetSiblingIndex(0);
        status.interactable = false;
        status.transform.Find("Background").gameObject.SetActive(false);
        var label = status.GetComponentInChildren<TMP_Text>(true);
        MenuParts.SetText(label, "");
        label.color = Color.white;
        status.gameObject.AddComponent<StatusLine>().Prepare(runner, label);

        var leave = UnityEngine.Object.Instantiate(resume, list);
        leave.name = "Coop leave";
        leave.transform.SetSiblingIndex(resume.transform.GetSiblingIndex() + 1);
        MenuParts.SetText(leave.GetComponentInChildren<TMP_Text>(true), session.IsHost ? "Stop hosting" : "Leave co-op");

        // The copy is made after the game added its own action to the original, but copies do not take that over.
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
