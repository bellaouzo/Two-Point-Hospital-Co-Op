using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace TphCoop.Launcher.Logic;

/// <summary>Takes names, addresses, Steam numbers and passwords out of a text before it goes into a bug report.</summary>
internal sealed class Scrubber
{
    private static readonly (Regex Pattern, string Replacement)[] s_patterns =
    {
        // Any user folder, also with doubled or forward slashes. The name may have spaces, and it ends at the next slash.
        (new(@"(?<start>[A-Za-z]:[\\/]+(?:Users|Documents and Settings)[\\/]+)[^\\/:*?""<>|\r\n]+", RegexOptions.IgnoreCase), "${start}<user>"),
        (new(@"(?<start>[\\/]userdata[\\/]+)\d+", RegexOptions.IgnoreCase), "${start}<steam-id>"),
        (new(@"(?<!\d)7656119\d{10}(?!\d)"), "<steam-id>"),
        (new(@"STEAM_\d:\d:\d+", RegexOptions.IgnoreCase), "<steam-id>"),
        (new(@"\[[A-Za-z]:\d:\d+(?::\d+)?\]"), "<steam-id>"),
        (new(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)+"), "<email>"),
        (new(@"(?<![\w:-])(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}(?![\w:-])"), "<address>"),

        // Assembly versions look the same but always follow the word Version.
        (new(@"(?<!Version=)(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?![\d.]*\d)"), "<address>"),
    };

    private static readonly Regex s_longAddress = new(@"(?<![\w:.])[0-9A-Fa-f:]*:[0-9A-Fa-f:]*:[0-9A-Fa-f:.]*(?:%\w+)?(?![\w:])");

    private readonly List<(Regex Pattern, string Replacement)> _secrets;

    /// <param name="secrets">Texts to replace wherever they are, each with what to write instead.</param>
    public Scrubber(IEnumerable<(string? Text, string Replacement)> secrets)
    {
        _secrets = secrets
            .Where(secret => !string.IsNullOrWhiteSpace(secret.Text))
            .Select(secret => (Text: secret.Text!.Trim(), secret.Replacement))
            .OrderByDescending(secret => secret.Text.Length)
            .Select(secret => (new Regex(PatternFor(secret.Text), RegexOptions.IgnoreCase), secret.Replacement))
            .ToList();
    }

    public string Clean(string text)
    {
        foreach (var (pattern, replacement) in s_patterns)
        {
            text = pattern.Replace(text, replacement);
        }

        text = s_longAddress.Replace(text, match => IsLongAddress(match.Value) ? "<address>" : match.Value);
        foreach (var (pattern, replacement) in _secrets)
        {
            text = pattern.Replace(text, replacement.Replace("$", "$$"));
        }

        return text;
    }

    // A short name like "Al" is also part of many words. Only whole words are replaced then.
    private static string PatternFor(string secret) =>
        secret.Length >= 5 ? Regex.Escape(secret) : $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(secret)}(?![\p{{L}}\p{{N}}])";

    private static bool IsLongAddress(string text) =>
        text.Length > 2 && IPAddress.TryParse(text.Split('%')[0], out var address)
        && address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6;
}
