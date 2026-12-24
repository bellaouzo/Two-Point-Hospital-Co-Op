using System;
using System.Collections;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TphCoop.Plugin;

/// <summary>
/// Starts loading at once, instead of after the SEGA video, the logo and the legal notice. The game prepares nothing while it
/// shows them. This is the only patch that also changes singleplayer, so a setting turns it off.
/// </summary>
[HarmonyPatch(typeof(SplashScreen), "StartIntro")]
internal static class SkipIntroPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        ref IEnumerator __result, Image ____twoPointSplash, GameObject ____legalSplash, Image ____masterFadeObject, Image ____splashFadeObject,
        RawImage ___m_videoTarget, Transform ____loadingIcon, Camera ____camera)
    {
        try
        {
            if (!ModSettings.SkipIntro)
            {
                return true;
            }

            foreach (var part in new Component[] { ____twoPointSplash, ____masterFadeObject, ____splashFadeObject, ___m_videoTarget })
            {
                part.gameObject.SetActive(false);
            }

            ____legalSplash.SetActive(false);
            ____loadingIcon.gameObject.SetActive(true);
            __result = Load(____camera.gameObject, ____loadingIcon.gameObject);
            return false;
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(SkipIntroPatch), exception);
            return true;
        }
    }

    private static IEnumerator Load(GameObject camera, GameObject icon)
    {
        yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
        camera.SetActive(false);
        icon.SetActive(false);
        yield return SceneManager.UnloadSceneAsync("SplashScreen");
    }
}
