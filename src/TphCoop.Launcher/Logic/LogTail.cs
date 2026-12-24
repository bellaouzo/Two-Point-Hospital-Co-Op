using System;
using System.IO;
using System.Text;

namespace TphCoop.Launcher.Logic;

/// <summary>Reads what is new in a log since the last look, also while a game writes it.</summary>
internal sealed class LogTail(string path, int maxLength = 1024 * 1024)
{
    private long _position;

    /// <summary>True when the last <see cref="Read"/> started from the beginning, because a new log took the place of the old one.</summary>
    public bool IsNewFile { get; private set; }

    /// <summary>Whole new lines, or an empty text. Of a very long log only the end is read.</summary>
    public string Read()
    {
        IsNewFile = false;
        try
        {
            if (!File.Exists(path))
            {
                IsNewFile = _position > 0;
                _position = 0;
                return "";
            }

            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length < _position)
            {
                _position = 0;
                IsNewFile = true;
            }

            var isCut = file.Length - _position > maxLength;
            var start = isCut ? file.Length - maxLength : _position;
            var bytes = new byte[file.Length - start];
            file.Seek(start, SeekOrigin.Begin);
            var count = 0;
            for (int read; count < bytes.Length && (read = file.Read(bytes, count, bytes.Length - count)) > 0;)
            {
                count += read;
            }

            // Half a line stays for the next time. A cut also begins in the middle of one.
            var end = Array.LastIndexOf(bytes, (byte)'\n', Math.Max(0, count - 1)) + 1;
            var begin = isCut ? Array.IndexOf(bytes, (byte)'\n') + 1 : 0;
            _position = start + end;
            return end > begin ? Encoding.UTF8.GetString(bytes, begin, end - begin) : "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }
}
