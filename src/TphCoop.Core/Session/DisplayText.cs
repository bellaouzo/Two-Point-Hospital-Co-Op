using System.Text;

namespace TphCoop.Core.Session;

/// <summary>Text from another PC, made safe to show and to log.</summary>
public static class DisplayText
{
    public const int MaxNameLength = 32;

    /// <summary>
    /// Removes line breaks and other control characters, which could fake log lines, and angle brackets, which the game's
    /// text system reads as formatting.
    /// </summary>
    public static string Clean(string text, int maxLength, string ifEmpty = "Player")
    {
        var result = new StringBuilder(maxLength);
        for (var i = 0; i < text.Length; i++)
        {
            var isPair = i + 1 < text.Length && char.IsSurrogatePair(text[i], text[i + 1]);
            if (result.Length + (isPair ? 2 : 1) > maxLength)
            {
                break;
            }

            if (isPair)
            {
                result.Append(text[i++]).Append(text[i]);
            }
            else if (!char.IsControl(text[i]) && !char.IsSurrogate(text[i]) && text[i] is not ('<' or '>' or '\u2028' or '\u2029'))
            {
                result.Append(text[i]);
            }
        }

        var clean = result.ToString().Trim();
        return clean.Length > 0 ? clean : ifEmpty;
    }
}
