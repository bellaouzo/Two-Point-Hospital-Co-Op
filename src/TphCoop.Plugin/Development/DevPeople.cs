using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.People;

namespace TphCoop.Plugin.Development;

/// <summary>Brings people into the hospital, or out of it, without waiting for the right moment.</summary>
internal static class DevPeople
{
    private const int Many = 6;

    public static void Make(Level level, string what)
    {
        var people = level.CharacterManager;
        var patients = people.Patients.Where(patient => patient.CurrentMode == Patient.Mode.Normal).Take(Many).ToList();
        switch (what)
        {
            case "ghost":
                AccessTools.Method(typeof(CharacterManager), "Debug_SpawnGhost").Invoke(people, new object[] { Array.Empty<string>() });
                break;
            case "visitor":
                var definition = level.App.AssetIDs.Values.OfType<VisitorDefinition>().First(visitor => visitor.RootModule != null);
                people.SpawnVisitor(definition, people.GetDefaultArrivalMethod(), null);
                break;
            case "staff":
                // The same as hiring, without the cursor.
                foreach (var type in new[] { StaffDefinition.Type.Doctor, StaffDefinition.Type.Nurse, StaffDefinition.Type.Janitor })
                {
                    var applicant = level.JobApplicantManager.GetJobApplicantPool(type).Applicants[0];
                    var place = RoomAlgorithms.GetRandomSpawnPositionForCharacter(level.WorldState.HospitalMaps[0].CorridorFloorPlan);
                    var staff = people.SpawnStaff(applicant, place, navDisabled: false);
                    staff.OnNewHireStaffHired();
                    level.JobApplicantManager.GetJobApplicantPool(type).RemoveApplicant(applicant);
                }

                break;
            case "fired":
                people.StaffMembers.Last().Fire();
                break;
            case "deaths":
                patients.ForEach(patient => patient.Health.SetValue(0, callCallbacks: true));
                break;
            case "angry":
                patients.ForEach(patient => patient.Happiness!.SetValue(0, callCallbacks: true));
                break;
            case "sick":
                AccessTools.Method(typeof(CharacterManager), "Debug_MakeAllCharactersSick").Invoke(people, new object[] { Array.Empty<string>() });
                break;
            case "vehicles":
                for (var i = 0; i < Many; i++)
                {
                    people.SpawnPatient(people.RandomIllness(), people.GetDefaultArrivalMethod(), null, bAllowPatientTypeOverrides: true);
                }

                break;
        }
    }

    /// <summary>One line for each person, with everything that has to be the same on both sides.</summary>
    public static void Write(Level level, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var people = level.CharacterManager;
        File.WriteAllLines(path, people.AllCharacters.OrderBy(person => person.ID).Select(person => Describe(level, person)).Concat(new[]
        {
            $"patients {string.Join(" ", people.Patients.Select(person => person.ID).OrderBy(id => id))}",
            $"staff {string.Join(" ", people.StaffMembers.Select(person => person.ID).OrderBy(id => id))}",
            $"visitors {string.Join(" ", people.Visitors.Select(person => person.ID).OrderBy(id => id))}",
            $"vehicles {people.ArrivalsManager.Arrivals.OfType<ArrivalMethodVehicle>().Count()}",
        }));
    }

    private static string Describe(Level level, Character person)
    {
        var news = Newcomers.Describe(person, 0);
        var looks = news.Looks;
        var parts = looks.Body.Concat(looks.MaskParts).Select(part => $"{part.Shape}/{part.Material0}/{part.Material1}/{part.Use0}{part.Use1}{part.Tags}");
        var career = news.Career is { } job
            ? $" rank {job.Rank} pay {job.Salary} traits {string.Join(",", job.Traits)} skills {string.Join(",", job.Skills.Select(skill => $"{skill.Id}:{skill.Points:0}"))}"
            : "";
        return $"{news.Id} {news.Kind} {news.Definition} {news.Illness} {(news.IsFemale ? "f" : "m")} {news.FirstName} {news.LastName}{career}"
            + $" looks {looks.Skin} {looks.Eyes} {looks.Hair} {looks.Mask} {looks.Outfit} {string.Join(" ", parts)}";
    }
}
