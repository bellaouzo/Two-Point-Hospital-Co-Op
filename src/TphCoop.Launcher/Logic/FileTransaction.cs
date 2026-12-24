using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TphCoop.Launcher.Logic;

/// <summary>Changes files in the game folder so that everything can be put back if one step fails.</summary>
internal sealed class FileTransaction(string gameFolder)
{
    private readonly Stack<Action> _undo = new();

    public void Write(string relative, byte[] content)
    {
        var path = SafePath.Resolve(gameFolder, relative);
        CreateFolder(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
        {
            Remember(path);
        }
        else
        {
            _undo.Push(() => File.Delete(path));
        }

        File.WriteAllBytes(path, content);
        LauncherLog.Detail("Files", $"Wrote {relative}, {content.Length} bytes");
    }

    public void Delete(string relative)
    {
        var path = SafePath.Resolve(gameFolder, relative);
        if (File.Exists(path))
        {
            Remember(path);
            File.Delete(path);
            LauncherLog.Detail("Files", $"Deleted {relative}");
        }
    }

    public void DeleteFolderIfEmpty(string relative)
    {
        var path = SafePath.Resolve(gameFolder, relative);
        if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
        {
            _undo.Push(() => Directory.CreateDirectory(path));
            Directory.Delete(path);
        }
    }

    /// <summary>Puts everything back, the last change first. Returns false when something could not be put back.</summary>
    public bool RollBack()
    {
        var isComplete = true;
        while (_undo.Count > 0)
        {
            try
            {
                _undo.Pop()();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                isComplete = false;
            }
        }

        return isComplete;
    }

    private void Remember(string path)
    {
        // The files are small, so memory is the simplest safe place.
        var content = File.ReadAllBytes(path);
        var attributes = File.GetAttributes(path);
        var time = File.GetLastWriteTimeUtc(path);
        _undo.Push(() =>
        {
            // The step that failed usually left its own file as it was, and that file may still be in use.
            if (File.Exists(path) && File.GetLastWriteTimeUtc(path) == time && File.ReadAllBytes(path).SequenceEqual(content))
            {
                File.SetAttributes(path, attributes);
                return;
            }

            File.WriteAllBytes(path, content);
            File.SetLastWriteTimeUtc(path, time);
            File.SetAttributes(path, attributes);
        });

        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
    }

    private void CreateFolder(string folder)
    {
        if (Directory.Exists(folder))
        {
            return;
        }

        CreateFolder(Path.GetDirectoryName(folder)!);
        _undo.Push(() => Directory.Delete(folder));
        Directory.CreateDirectory(folder);
    }
}
