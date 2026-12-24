using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace TphCoop.SteamTest;

/// <summary>Shows what happens, and writes the part without names and account numbers to a file.</summary>
internal sealed class Report
{
    private readonly string? _path;
    private readonly List<string> _failed = new();
    private int _passed;

    /// <param name="path">Null writes no file.</param>
    public Report(string? path)
    {
        _path = path;
        if (path != null)
        {
            File.WriteAllText(path, "");
        }
    }

    public int Failures => _failed.Count;

    /// <summary>Only on the screen, because it may hold a name.</summary>
    public static void Say(string text) => Console.WriteLine(text);

    /// <summary>On the screen and in the file.</summary>
    public void Write(string text)
    {
        var line = $"{DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}  {text}";
        Console.WriteLine(line);
        if (_path != null)
        {
            File.AppendAllText(_path, line + Environment.NewLine);
        }
    }

    public void Check(bool isGood, string what)
    {
        if (isGood)
        {
            _passed++;
        }
        else
        {
            _failed.Add(what);
        }

        Write($"{(isGood ? "PASSED" : "FAILED")}  {what}");
    }

    /// <summary>For something that the players can still try. That is not a failure.</summary>
    public void Expect(bool isDone, string what)
    {
        if (isDone)
        {
            Check(true, what);
        }
        else
        {
            Write($"NOT TRIED  {what}");
        }
    }

    public void Finish()
    {
        Write($"{_passed} checks passed, {_failed.Count} failed");
        _failed.ForEach(what => Write($"  failed: {what}"));
        if (_path != null)
        {
            Say($"\nThe report is in {_path}. It holds no names, accounts or addresses.");
        }
    }
}
