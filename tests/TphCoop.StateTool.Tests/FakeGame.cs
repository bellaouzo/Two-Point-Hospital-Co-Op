using System;
using System.Collections.Generic;

#pragma warning disable CS0169, CS0649, CS0414 // Never used: only their declarations matter.

// Small stand-ins for the game's own types, under the same names, so the tests run without the game.
namespace TH20
{
    [AttributeUsage(AttributeTargets.All)]
    internal sealed class DontSaveAttribute : Attribute;

    internal class Entity
    {
        [FullSerializerSave.fsProperty]
        private readonly int _ID;

        public List<object> Components = [];
    }
}

namespace FullSerializerSave
{
    [AttributeUsage(AttributeTargets.All)]
    internal sealed class fsPropertyAttribute(string? name = null) : Attribute
    {
        public string? Name = name;
        public Type? Converter;
    }
}

namespace TphCoop.StateTool.Tests
{
    internal class Hospital
    {
        public int Balance;
        public List<TH20.Entity> People = [];
        public HashSet<string> Unlocked = [];
        public Dictionary<int, string> Names = [];
        public Room? First;
        public Room? Second;
        public List<Part> Parts = [];
    }

    internal class Room
    {
        public string Title = "";
    }

    internal abstract class Part;

    internal class Door : Part
    {
        public int Width;
    }

    internal class Window : Part
    {
        public int Panes;
    }

    internal class Nurse : TH20.Entity
    {
        public int Energy;
    }

    internal class Rules
    {
        public int Plain;
        private int _private;
        public static int Shared;
        public Action? Callback;

        [TH20.DontSave]
        public int Hidden;

        [NonSerialized]
        public int AlsoHidden;

        [FullSerializerSave.fsProperty("renamed")]
        private int _original;

        public TransientThing? Transient;

        public int Auto { get; private set; }

        public int ReadOnly { get; }

        public int Calculated
        {
            get => Plain;
            set => Plain = value;
        }
    }

    [TH20.DontSave]
    internal class TransientThing;

    internal class DerivedRules : Rules
    {
        // The base class has a field with the same name, and only one of them fits in the save.
        private int _private;
        public int Extra;
    }
}
