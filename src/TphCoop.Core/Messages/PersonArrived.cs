using System.Collections.Generic;

namespace TphCoop.Core.Messages;

public enum PersonKind : byte
{
    Patient = 1,
    Staff = 2,
    Visitor = 3,
    Ghost = 4,
}

/// <summary>Somebody new in the hospital. What the game picks at random for them is in it, so nothing is picked again.</summary>
public readonly struct PersonArrived : IMessage
{
    public const int MaxNameBytes = 128;

    public PersonArrived(
        float time,
        int id,
        PersonKind kind,
        int definition,
        int illness,
        bool isFemale,
        string firstName,
        string lastName,
        Place place,
        Looks looks,
        Career? career)
    {
        Time = time;
        Id = id;
        Kind = kind;
        Definition = definition;
        Illness = illness;
        IsFemale = isFemale;
        FirstName = firstName;
        LastName = lastName;
        Place = place;
        Looks = looks;
        Career = career;
    }

    /// <summary>On the host's stage clock, see <see cref="Sync.Playhead"/>.</summary>
    public float Time { get; }

    public int Id { get; }

    public PersonKind Kind { get; }

    public int Definition { get; }

    /// <summary>Only for patients, otherwise 0.</summary>
    public int Illness { get; }

    public bool IsFemale { get; }

    /// <summary>The game's key for the name, because both players can use different languages.</summary>
    public string FirstName { get; }

    public string LastName { get; }

    public Place Place { get; }

    public Looks Looks { get; }

    /// <summary>Only for staff.</summary>
    public Career? Career { get; }

    public void Write(MessageWriter writer)
    {
        writer.Single(Time);
        writer.EntityId(Id);
        writer.Byte((byte)Kind);
        writer.ContentId(Definition);
        writer.ContentId(Illness);
        writer.Bool(IsFemale);
        writer.Text(FirstName, MaxNameBytes);
        writer.Text(LastName, MaxNameBytes);
        Place.Write(writer);
        Looks.Write(writer);
        writer.Bool(Career != null);
        Career?.Write(writer);
    }

    internal static PersonArrived Read(MessageReader reader)
    {
        var arrived = new PersonArrived(
            reader.Single(),
            reader.EntityId(),
            (PersonKind)reader.Byte(),
            reader.ContentId(),
            reader.ContentId(),
            reader.Bool(),
            reader.Text(MaxNameBytes),
            reader.Text(MaxNameBytes),
            Place.Read(reader),
            Looks.Read(reader),
            reader.Bool() ? Messages.Career.Read(reader) : null);
        return arrived.Kind is >= PersonKind.Patient and <= PersonKind.Ghost && arrived.Kind == PersonKind.Staff == (arrived.Career != null)
            ? arrived
            : throw new BadMessageException("There is no such kind of person.");
    }
}

/// <summary>What a staff member can do.</summary>
public readonly struct Career
{
    public const int MaxTraits = 32;
    public const int MaxSkills = 16;
    public const int MaxRank = 4;

    public Career(byte rank, float experience, float happiness, int salary, string quitText, IReadOnlyList<int> traits, IReadOnlyList<Skill> skills)
    {
        Rank = rank;
        Experience = experience;
        Happiness = happiness;
        Salary = salary;
        QuitText = quitText;
        Traits = traits;
        Skills = skills;
    }

    public byte Rank { get; }

    public float Experience { get; }

    public float Happiness { get; }

    public int Salary { get; }

    /// <summary>The game's key for what they say when somebody fires them.</summary>
    public string QuitText { get; }

    public IReadOnlyList<int> Traits { get; }

    public IReadOnlyList<Skill> Skills { get; }

    internal void Write(MessageWriter writer)
    {
        writer.Byte(Rank);
        writer.Single(Experience);
        writer.Single(Happiness);
        writer.Int32(Salary);
        writer.Text(QuitText, PersonArrived.MaxNameBytes);
        writer.Count(Traits.Count, MaxTraits);
        foreach (var trait in Traits)
        {
            writer.ContentId(trait);
        }

        writer.Count(Skills.Count, MaxSkills);
        foreach (var skill in Skills)
        {
            writer.ContentId(skill.Id);
            writer.Single(skill.Points);
        }
    }

    internal static Career Read(MessageReader reader)
    {
        var (rank, experience, happiness, salary) = (reader.Byte(), reader.Single(), reader.Single(), reader.Int32());
        var text = reader.Text(PersonArrived.MaxNameBytes);
        var traits = new int[reader.Count(MaxTraits)];
        for (var i = 0; i < traits.Length; i++)
        {
            traits[i] = reader.ContentId();
        }

        var skills = new Skill[reader.Count(MaxSkills)];
        for (var i = 0; i < skills.Length; i++)
        {
            skills[i] = new Skill(reader.ContentId(), reader.Single());
        }

        return rank <= MaxRank
            ? new Career(rank, experience, happiness, salary, text, traits, skills)
            : throw new BadMessageException($"There is no rank {rank}.");
    }

    public readonly struct Skill
    {
        public Skill(int id, float points)
        {
            Id = id;
            Points = points;
        }

        public int Id { get; }

        /// <summary>How much of it they have learned.</summary>
        public float Points { get; }
    }
}
