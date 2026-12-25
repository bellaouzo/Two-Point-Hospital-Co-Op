using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace TphCoop.Core.Development;

/// <summary>One step of a test run, such as "load 901".</summary>
public sealed class DevStep
{
    internal DevStep(string name, string argument)
    {
        Name = name;
        Argument = argument;
    }

    public string Name { get; }

    /// <summary>Empty for steps that take none.</summary>
    public string Argument { get; }

    public float Seconds => float.Parse(Argument, CultureInfo.InvariantCulture);

    public override string ToString() => Argument.Length == 0 ? Name : $"{Name} {Argument}";
}

/// <summary>
/// Steps that a test copy carries out by itself, separated by semicolons: "load 901; wait 5; dump before; quit".
/// Everything is checked before the game starts, so a typing mistake does not cost a full start.
/// </summary>
public static class DevScript
{
    private static readonly Regex Word = new("^[A-Za-z0-9_-]{1,64}$");
    private static readonly Regex Size = new("^[0-9]{3,4}x[0-9]{3,4}$");

    private static readonly Regex Film = new("^[A-Za-z0-9_-]{1,64} [0-9]{1,3}$");

    private static readonly Dictionary<string, Func<string, bool>> Steps = new(StringComparer.Ordinal)
    {
        // Start a new career and open this hospital.
        ["new"] = Word.IsMatch,
        // Open this hospital from the career in slot 1, or from the map or hospital that is already open.
        ["load"] = Word.IsMatch,
        ["save"] = IsEmpty,
        ["autosave"] = IsEmpty,
        ["pause"] = IsEmpty,
        ["resume"] = IsEmpty,
        // Start or end the pause of a story message.
        ["hold"] = IsEmpty,
        ["speed"] = value => value is "0" or "1" or "2",
        ["wait"] = IsSeconds,
        // Write the hospital and career to dumps\<name>.level.json and .career.json.
        ["dump"] = Word.IsMatch,
        // The same, but at the exact moment the next hospital has finished loading.
        ["dump-on-load"] = Word.IsMatch,
        // Write the list of types that saves refer to by ID instead of writing them out.
        ["dump-assets"] = IsEmpty,
        ["screenshot"] = Word.IsMatch,
        // Another window size, such as 1920x1080.
        ["window"] = Size.IsMatch,
        ["status"] = IsEmpty,
        // Write the layout of all menus to dumps\<name>.ui.txt.
        ["dump-ui"] = Word.IsMatch,
        // Write which content belongs to a DLC and what is available now to dumps\<name>.content.txt.
        ["dump-content"] = Word.IsMatch,
        // Put an outfit of a DLC on the first staff member that can wear one.
        ["give-dlc-outfit"] = IsEmpty,
        ["pause-menu"] = IsEmpty,
        ["quit-to-menu"] = IsEmpty,
        // Use the menus like a player: click a button by its text, fill a box ("Port=28018"), press a key.
        ["click"] = IsText,
        ["type"] = value => value.IndexOf('=') > 0,
        ["key"] = value => value is "tab" or "up" or "down" or "enter" or "escape",
        // Wait until this text is on the screen.
        ["wait-text"] = IsText,
        // Take a snapshot the way a joining player gets it, and put it into slot 1 as a normal save.
        ["snapshot"] = Word.IsMatch,
        ["use-snapshot"] = Word.IsMatch,
        // Situations a snapshot has to cope with.
        ["add-patients"] = value => int.TryParse(value, out var count) && count is > 0 and <= 1000,
        ["pick-up-staff"] = IsEmpty,
        ["edit-room"] = IsEmpty,
        // Let the camera glide to this person in the list of the hospital's people, starting at 0.
        ["look-at-person"] = value => int.TryParse(value, out var index) && index >= 0,
        // Follow the next patient who arrives until they are gone, or for so many seconds: "film visit 60". Pictures and a list of what everybody
        // does go to film\<name>. scripts\compare-films.py puts those of both copies side by side.
        ["film"] = Film.IsMatch,
        // Let something happen that would take long to wait for.
        ["make"] = value => value is "ghost" or "visitor" or "staff" or "fired" or "deaths" or "angry" or "sick" or "vehicles",
        // Write who is here and what they look like to dumps\<name>.people.txt.
        ["dump-people"] = Word.IsMatch,
        // From the next connection on: as slow and unreliable as in the table in docs/TESTING.md. Give it to both copies.
        ["network"] = value => SlowTransport.Find(value) != null,
        // Wait for a second player, on this PC only.
        ["host"] = IsEmpty,
        ["host-with-password"] = Word.IsMatch,
        // Connect to the other copy and wait for the result, good or bad.
        ["join"] = IsEmpty,
        ["join-with-password"] = Word.IsMatch,
        // Wait until the other player is in, or gone.
        ["wait-joined"] = IsEmpty,
        ["wait-ended"] = IsEmpty,
        // Wait until the client is in the host's hospital.
        ["wait-together"] = IsEmpty,
        ["leave"] = IsEmpty,
        // Give up on bringing the client in, like Esc on the host.
        ["stop-joining"] = IsEmpty,
        // Like accepting a Steam invite, from wherever this copy is. The friend is the other copy.
        ["accept-invite"] = IsEmpty,
        // Give a wrong answer in the handshake from now on, or the real one again.
        // For a client in the host's hospital: tell the game that this event happened, or every event it has.
        ["raise-event"] = Word.IsMatch,
        // Write the ID and type of everything that is saved to dumps\<name>.ids.txt.
        ["dump-ids"] = Word.IsMatch,
        // Write a line to the log whenever a day begins.
        ["log-days"] = IsEmpty,
        ["pretend"] = value => value is "protocol" or "mod" or "game" or "code" or "content" or "nothing",
        ["quit"] = IsEmpty,
        // Close the game the way a player does, with everything that belongs to it.
        ["quit-game"] = IsEmpty,
        // End the game as if it had crashed.
        ["crash"] = IsEmpty,
    };

    /// <exception cref="ArgumentException">A step is unknown or has a bad value.</exception>
    public static IReadOnlyList<DevStep> Parse(string script)
    {
        var steps = script.Split(';').Select(s => s.Trim()).Where(s => s.Length > 0).Select(ParseStep).ToList();
        return steps.Count > 0 ? steps : throw new ArgumentException("The script has no steps.");
    }

    private static DevStep ParseStep(string text)
    {
        var parts = text.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
        var argument = parts.Length > 1 ? parts[1].Trim() : "";
        if (!Steps.TryGetValue(parts[0], out var isValid))
        {
            throw new ArgumentException($"Unknown step '{parts[0]}'. Known steps: {string.Join(", ", Steps.Keys)}.");
        }

        return isValid(argument)
            ? new DevStep(parts[0], argument)
            : throw new ArgumentException($"The step '{text}' has a missing or wrong value.");
    }

    private static bool IsEmpty(string value) => value.Length == 0;

    private static bool IsText(string value) => value.Length > 0;

    private static bool IsSeconds(string value) =>
        float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) && seconds <= 3600;
}
