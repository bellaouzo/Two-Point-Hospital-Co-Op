using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;

namespace TphCoop.StateTool;

/// <summary>Opens the game's code for reading, without running any of it.</summary>
public sealed class GameAssemblies : IDisposable
{
    private static readonly string[] GameCode = ["Assembly-CSharp", "Assembly-CSharp-firstpass", "BehaviourDesignerRuntime"];

    private readonly MetadataLoadContext _context;
    private readonly List<Assembly> _assemblies;
    private readonly Dictionary<string, Type?> _byName = [];

    public GameAssemblies(string managedFolder)
    {
        _context = new MetadataLoadContext(new PathAssemblyResolver(Directory.GetFiles(managedFolder, "*.dll")), "mscorlib");
        _assemblies = [.. GameCode.Select(name => _context.LoadFromAssemblyPath(Path.Combine(managedFolder, name + ".dll")))];
        Types = [.. _assemblies.SelectMany(a => a.GetTypes())];
    }

    public IReadOnlyList<Type> Types { get; }

    /// <summary>Finds the game folder that is set for the build.</summary>
    public static string FindManagedFolder(string start)
    {
        for (var folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
        {
            var settings = Path.Combine(folder.FullName, "TphCoop.local.props");
            if (!File.Exists(settings))
            {
                continue;
            }

            var game = XDocument.Load(settings).Descendants("GameDir").FirstOrDefault()?.Value ?? "";
            var managed = Path.Combine(game, "TPH_Data", "Managed");
            return Directory.Exists(managed)
                ? managed
                : throw new DirectoryNotFoundException($"No game found in '{game}'. Check GameDir in {settings}.");
        }

        throw new FileNotFoundException("TphCoop.local.props was not found. Copy TphCoop.local.props.example and set GameDir.");
    }

    /// <summary>Finds a type by the name that the save file uses for it.</summary>
    public Type? Find(string fullName)
    {
        if (!_byName.TryGetValue(fullName, out var type))
        {
            _byName[fullName] = type = Load(fullName);
        }

        return type;
    }

    public void Dispose() => _context.Dispose();

    private Type? Load(string fullName)
    {
        var searched = _assemblies.Append(_context.CoreAssembly!)
            .Concat(new[] { "UnityEngine.CoreModule", "System", "System.Core" }.Select(_context.LoadFromAssemblyName));
        return Type.GetType(
            fullName,
            name => _context.LoadFromAssemblyName(name),
            (assembly, name, _) => assembly != null
                ? assembly.GetType(name)
                : searched.Select(a => a.GetType(name)).FirstOrDefault(t => t != null),
            throwOnError: false);
    }
}
