using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.People;
using UnityEngine;

namespace TphCoop.Plugin.Development;

/// <summary>
/// Follows one patient with the camera and writes down what everybody does. Both copies choose the same patient, and every
/// picture and line has the time of the shared stage clock, so the two can be compared moment by moment.
/// </summary>
internal sealed class DevFilm
{
    private const float PictureInterval = 1 / 12f;
    private const float LineInterval = 0.1f;
    private const float Zoom = 0.13f;

    private static readonly AccessTools.FieldRef<TopDownCameraLogic, float> s_zoom = AccessTools.FieldRefAccess<TopDownCameraLogic, float>("_targetZoomScalar");

    private static readonly AccessTools.FieldRef<Character, CharacterAnimationEvents> s_events =
        AccessTools.FieldRefAccess<Character, CharacterAnimationEvents>("_characterAnimationEvents");

    private static readonly AccessTools.FieldRef<CharacterAnimationEvents, System.Collections.Generic.List<GameObject>> s_props =
        AccessTools.FieldRefAccess<CharacterAnimationEvents, System.Collections.Generic.List<GameObject>>("_extraGameObjects");

    private readonly ManualLogSource _log = PluginLog.For("Film");
    private readonly App _app;
    private readonly string _folder;
    private Texture2D? _picture;

    public DevFilm(App app, string folder)
    {
        _app = app;
        _folder = folder;
    }

    public IEnumerator Run(int seconds)
    {
        var level = _app.Level;
        var people = level.CharacterManager;
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }

        Directory.CreateDirectory(_folder);
        using var lines = new StreamWriter(Path.Combine(_folder, "people.csv")) { NewLine = "\n" };
        lines.WriteLine("time,id,x,y,z,heading,speed,graph,state,progress,item,interaction,shown,bodyx,bodyy,bodyz,seen,extras");

        var newest = people.AllCharacters.Max(person => person.ID);
        Patient? star = null;
        var (end, nextPicture, nextLine) = (Time.realtimeSinceStartup + seconds, 0f, 0f);
        var endOfFrame = new WaitForEndOfFrame();
        while (Time.realtimeSinceStartup < end && _app.Level == level)
        {
            if (star == null)
            {
                star = people.Patients.Where(patient => patient.ID > newest).OrderBy(patient => patient.ID).FirstOrDefault();
                if (star != null)
                {
                    File.WriteAllText(Path.Combine(_folder, "followed.txt"), star.ID.ToString(CultureInfo.InvariantCulture));
                    _log.LogInfo($"Following patient {star.ID} from {Now:0.00}");
                }
            }
            else if (star.HasBeenDestroyed())
            {
                _log.LogInfo($"Patient {star.ID} left at {Now:0.00}");
                break;
            }
            else
            {
                level.CameraLogic.SetFocalPoint(star.Transform.position, snap: true);
                s_zoom(level.CameraLogic) = Zoom;
            }

            yield return endOfFrame;
            var time = Time.realtimeSinceStartup;
            if (time >= nextLine)
            {
                nextLine = time + LineInterval;
                WriteLines(lines, people);
            }

            if (star != null && time >= nextPicture)
            {
                nextPicture = time + PictureInterval;
                TakePicture();
            }
        }

        UnityEngine.Object.Destroy(_picture);
    }

    private static float Now => PeopleSync.Current?.Now ?? 0;

    private static void WriteLines(StreamWriter lines, CharacterManager people)
    {
        foreach (var person in people.AllCharacters)
        {
            if (person.HasBeenDestroyed() || Animations.FindActor(person, Animations.Person) is not { } animator)
            {
                continue;
            }

            // An animation can move the body away from the person's place, so the place alone proves nothing.
            var body = (person.Visual.SpineSocket ?? person.Transform).position;
            var (position, state) = (person.Transform.position, Animations.ReadState(animator, out _));
            lines.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0:0.000},{1},{2:0.000},{3:0.000},{4:0.000},{5:0.0},{6:0.00},{7},{8},{9:0.000},{10},{11},{12},{13:0.000},{14:0.000},{15:0.000},{16},{17}",
                Now,
                person.ID,
                position.x,
                position.y,
                position.z,
                person.RotationY,
                person.MovementSpeed,
                animator.runtimeAnimatorController.name,
                state.fullPathHash,
                state.normalizedTime,
                person.Interaction?.ParentRoomItem?.ID ?? 0,
                person.Interaction?.Name ?? "",
                person.Visual.IsActive() ? 1 : 0,
                body.x,
                body.y,
                body.z,
                IsSeen(person) ? 1 : 0,
                ExtrasOf(person)));
        }
    }

    /// <summary>What animations put into somebody's hand or over their body.</summary>
    private static string ExtrasOf(Character person)
    {
        var props = s_props(s_events(person));
        var visual = person.Visual;
        return string.Join(" ", props.Where(prop => prop != null).Select(prop => prop.name)
            .Append(person.GetComponent<AttachActorToCharacterComponent>() == null ? "" : "attached")
            .Append($"mask{GameContent.IdOf(person.Level, visual.Mask)}")
            .Append($"{(visual.XRayModeEnabled ? "xray" : "")}{(visual.ShockModeEnabled ? "shock" : "")}{(visual.GreyAnatomyModeEnabled ? "grey" : "")}"))
            .Trim();
    }

    /// <summary>Unity does not move the body of somebody whom the camera cannot see.</summary>
    private static bool IsSeen(Character person) =>
        person.Visual.ModuleInstances.Any(part => part.Renderer != null && part.Renderer.isVisible);

    private void TakePicture()
    {
        if (_picture == null || _picture.width != Screen.width || _picture.height != Screen.height)
        {
            UnityEngine.Object.Destroy(_picture);
            _picture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, mipChain: false);
        }

        _picture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, recalculateMipMaps: false);
        File.WriteAllBytes(Path.Combine(_folder, $"{Now * 1000:0000000}.jpg"), _picture.EncodeToJPG(70));
    }
}
