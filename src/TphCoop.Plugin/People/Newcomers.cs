using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Core.Messages;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Mirror;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>Describes somebody new on the host, and makes the same person on the guest.</summary>
internal static class Newcomers
{
    private static readonly ManualLogSource s_log = PluginLog.For("People");
    private static readonly MethodInfo s_levelComponents = AccessTools.Method(typeof(CharacterManager), "ApplyLevelComponents");
    private static readonly AccessTools.FieldRef<Staff, int> s_salary = AccessTools.FieldRefAccess<Staff, int>("_salary");
    private static readonly AccessTools.FieldRef<CharacterTraits, List<CharacterTraitDefinition>> s_traits =
        AccessTools.FieldRefAccess<CharacterTraits, List<CharacterTraitDefinition>>("_traits");

    public static PersonArrived Describe(Character person, float time)
    {
        var level = person.Level;
        var kind = person switch
        {
            Patient => PersonKind.Patient,
            Staff => PersonKind.Staff,
            Visitor => PersonKind.Visitor,
            _ => PersonKind.Ghost,
        };
        return new PersonArrived(
            time,
            person.ID,
            kind,
            GameContent.IdOf(level, person.GetDefinition<CharacterDefinition>()),
            GameContent.IdOf(level, (person as Patient)?.Illness),
            person.Gender == Character.Sex.Female,
            person.CharacterName.FirstName.Term ?? "",
            person.CharacterName.LastName.Term ?? "",
            PeopleSender.PlaceOf(person),
            PersonLooks.Read(person),
            person is Staff staff ? Describe(staff) : null);
    }

    public static void Create(Level level, in PersonArrived arrived)
    {
        if (Entities.Find<Character>(level, arrived.Id) != null)
        {
            return;
        }

        if (GameContent.Find<CharacterDefinition>(level, arrived.Definition) is not { } definition)
        {
            s_log.LogWarning($"Person {arrived.Id} is of a kind that this game does not know");
            return;
        }

        var news = arrived;
        Entities.Create(new[] { news.Id }, () =>
        {
            var people = level.CharacterManager;
            var person = Make(level, definition, news);
            person.RotationY = news.Place.Heading;
            MirrorPeople.Hold(person.NavPath, person);
            people.AllCharacters.Add(person);
            Announce(level, person);
            if (person is not (Patient or Staff or Visitor))
            {
                // The game does not give these to ghosts.
                return;
            }

            s_levelComponents.Invoke(people, new object[] { person });
        });
        s_log.LogDebug($"{news.Kind} {news.Id} arrived");
    }

    private static Character Make(Level level, CharacterDefinition definition, in PersonArrived news)
    {
        var name = new CharacterName { FirstName = new LocalisedString(news.FirstName), LastName = new LocalisedString(news.LastName) };
        var sex = news.IsFemale ? Character.Sex.Female : Character.Sex.Male;
        var place = new Vector3(news.Place.X, news.Place.Y, news.Place.Z);
        switch (news.Kind)
        {
            case PersonKind.Patient:
                var illness = GameContent.Find<IllnessDefinition>(level, news.Illness) ?? throw new InvalidOperationException("Unknown illness.");
                var patient = new Patient(
                    (PatientDefinition)definition, illness, level, level.VisualManager, sex, name, news.Id, place, navDisabled: true, delayedVisualCreation: true);
                PersonLooks.AddIllness(patient, news.Looks);
                return patient;
            case PersonKind.Staff:
                var career = news.Career!.Value;
                var staff = new Staff(Apply(level, (StaffDefinition)definition, name, sex, career, news.Looks), level, level.VisualManager, news.Id, place, navDisabled: true);
                s_salary(staff) = career.Salary;
                PersonLooks.Build(staff, news.Looks);
                return staff;
            case PersonKind.Visitor:
                var visitor = new Visitor((VisitorDefinition)definition, level, level.VisualManager, news.Id, place);
                PersonLooks.Build(visitor, news.Looks);
                return visitor;
            default:
                return new Character(definition, level, level.VisualManager, sex, name, news.Id, place, navDisabled: true);
        }
    }

    /// <summary>The same news as in the methods of <see cref="CharacterManager"/> that make people.</summary>
    private static void Announce(Level level, Character person)
    {
        var (people, events) = (level.CharacterManager, level.CharacterEvents);
        switch (person)
        {
            case Patient patient:
                people.Patients.Add(patient);
                events.OnPatientSpawned.InvokeSafe(patient);
                break;
            case Staff staff:
                people.StaffMembers.Add(staff);
                events.OnStaffSpawned.InvokeSafe(staff);
                break;
            case Visitor visitor:
                people.Visitors.Add(visitor);
                events.OnVisitorSpawned.InvokeSafe(visitor);
                break;
            default:
                events.OnGhostSpawned.InvokeSafe(person);
                break;
        }
    }

    private static Career Describe(Staff staff)
    {
        var level = staff.Level;
        var traits = staff.Traits == null ? new List<CharacterTraitDefinition>() : s_traits(staff.Traits);
        return new Career(
            (byte)staff.Rank,
            staff.XP.Value(),
            staff.Happiness?.Value() ?? 0,
            s_salary(staff),
            staff.GuiltTripFlavourText.Term ?? "",
            traits.Select(trait => GameContent.IdOf(level, trait)).ToArray(),
            staff.Qualifications.Select(slot => new Career.Skill(GameContent.IdOf(level, slot.Definition), slot.TrainingPoints)).ToArray());
    }

    /// <summary>Staff are made from an application. The game's own constructors for one roll dice, so it is filled in by hand.</summary>
    private static JobApplicant Apply(
        Level level, StaffDefinition definition, CharacterName name, Character.Sex sex, in Career career, in Looks looks)
    {
        var skills = new List<QualificationSlot>();
        foreach (var skill in career.Skills)
        {
            if (GameContent.Find<QualificationDefinition>(level, skill.Id) is { } known)
            {
                var slot = new QualificationSlot(known, complete: skill.Points >= known.TrainingPoints);
                Set(slot, nameof(QualificationSlot.TrainingPoints), skill.Points);
                skills.Add(slot);
            }
        }

        var traits = career.Traits.Select(id => GameContent.Find<CharacterTraitDefinition>(level, id)).Where(trait => trait != null).ToList();
        var applicant = (JobApplicant)FormatterServices.GetUninitializedObject(typeof(JobApplicant));
        Set(applicant, nameof(JobApplicant.Definition), definition);
        Set(applicant, nameof(JobApplicant.Name), name);
        Set(applicant, nameof(JobApplicant.Sex), sex);
        Set(applicant, nameof(JobApplicant.Rank), (int)career.Rank);
        Set(applicant, nameof(JobApplicant.Experience), career.Experience);
        Set(applicant, nameof(JobApplicant.Happiness), career.Happiness);
        Set(applicant, nameof(JobApplicant.GuiltTripFlavourText), new LocalisedString(career.QuitText));
        Set(applicant, nameof(JobApplicant.Qualifications), skills);
        Set(applicant, nameof(JobApplicant.Traits), new CharacterTraits(traits!, ""));
        Set(applicant, nameof(JobApplicant.CharModuleAssets), PersonLooks.Find(level, looks.Body));
        Set(applicant, nameof(JobApplicant.SkinMaterial), GameContent.Find<Material>(level, looks.Skin));
        Set(applicant, nameof(JobApplicant.EyeMaterial), GameContent.Find<Material>(level, looks.Eyes));
        Set(applicant, nameof(JobApplicant.HairMeshMaterialBindings), GameContent.Find<ModularMeshMaterialBindings>(level, looks.Hair));
        return applicant;
    }

    private static void Set(object target, string property, object? value) =>
        AccessTools.PropertySetter(target.GetType(), property).Invoke(target, new[] { value });
}
