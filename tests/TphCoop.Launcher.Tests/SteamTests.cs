using System.IO;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class SteamTests : TestFolder
{
    private const string Manifest = "\"AppState\"\n{\n\t\"appid\"\t\t\"535930\"\n\t\"installdir\"\t\t\"TwoPointHospital\"\n\t\"UserConfig\" { \"language\" \"english\" }\n}\n";

    private readonly string _steam;
    private readonly string _library;

    public SteamTests()
    {
        _steam = PathOf("Steam");
        _library = PathOf("Second Library");
        Write(@"Steam\steam.exe");
    }

    private string Escaped(string path) => path.Replace("\\", "\\\\");

    private string AddGame(string library, string manifest = Manifest)
    {
        File.WriteAllText(Write($@"{library}\steamapps\appmanifest_535930.acf"), manifest);
        return Path.GetDirectoryName(Write($@"{library}\steamapps\common\TwoPointHospital\TPH.exe"))!;
    }

    private Steam Steam() => new(new[] { _steam });

    [Fact]
    public void Finds_the_game_in_the_main_library_without_a_library_list()
    {
        Assert.Equal(AddGame("Steam"), Steam().FindGame());
    }

    [Fact]
    public void Finds_the_game_in_another_library()
    {
        var game = AddGame("Second Library");
        Write(@"Steam\steamapps\libraryfolders.vdf",
            $"\"libraryfolders\"\n{{\n\t\"contentstatsid\"\t\"-12\"\n\t\"0\"\n\t{{\n\t\t\"path\"\t\"{Escaped(_steam)}\"\n\t}}\n" +
            $"\t\"1\"\n\t{{\n\t\t\"path\"\t\t\"{Escaped(_library)}\"\n\t\t\"apps\"\n\t\t{{\n\t\t\t\"535930\"\t\"1\"\n\t\t}}\n\t}}\n}}\n");
        Assert.Equal(game, Steam().FindGame());
        Assert.True(Steam().Manages(game));
        Assert.True(Steam().Manages(game.ToUpperInvariant() + "\\"));
    }

    [Fact]
    public void Reads_the_old_kind_of_library_list()
    {
        var game = AddGame("Second Library");
        Write(@"Steam\steamapps\libraryfolders.vdf", $"\"LibraryFolders\" {{ \"TimeNextStatsReport\" \"16\" \"1\" \"{Escaped(_library)}\" }}");
        Assert.Equal(game, Steam().FindGame());
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"libraryfolders\"")]
    [InlineData("\"libraryfolders\" { \"0\" { \"path\" \"")]
    [InlineData("}}}} { { \"libraryfolders\" { } \" // \\")]
    [InlineData("\"libraryfolders\" { \"0\" { \"path\" \"Z:<>|\" } \"1\" { \"path\" \"relative\" } \"2\" { } \"3\" \"\" }")]
    public void Odd_library_lists_do_no_harm(string text)
    {
        Write(@"Steam\steamapps\libraryfolders.vdf", text);
        Assert.Null(Steam().FindGame());
        Assert.Equal(AddGame("Steam"), Steam().FindGame());
    }

    [Fact]
    public void Deep_nesting_does_not_use_up_the_stack()
    {
        Assert.NotNull(Vdf.Parse(new string('{', 200_000)));
        Assert.NotNull(Vdf.Parse(string.Concat(System.Linq.Enumerable.Repeat("\"a\"{", 100_000))));
    }

    [Fact]
    public void Comments_and_words_without_quotes_are_understood()
    {
        var parsed = Vdf.Parse("\uFEFF// made by hand\nlibraryfolders // the list\n{ 1 { path \"D:\\\\Games \\\"new\\\"\" } name plain }");
        Assert.Equal("D:\\Games \"new\"", parsed.Blocks["LibraryFolders"].Blocks["1"].Texts["PATH"]);
        Assert.Equal("plain", parsed.Blocks["libraryfolders"].Texts["name"]);
    }

    [Theory]
    [InlineData("\"AppState\" { }")]
    [InlineData("\"AppState\" { \"installdir\" \" \" }")]
    [InlineData("\"AppState\" { \"installdir\" \"some<|>thing\" }")]
    [InlineData("\"AppState\" { \"installdir\" \"NotThere\" }")]
    [InlineData("nonsense")]
    public void An_odd_game_entry_counts_as_not_found(string manifest)
    {
        AddGame("Steam", manifest);
        Assert.Null(Steam().FindGame());
    }

    [Fact]
    public void An_uninstalled_game_is_not_found()
    {
        var game = AddGame("Steam");
        File.Delete(Path.Combine(game, "TPH.exe"));
        Assert.Null(Steam().FindGame());
    }

    [Fact]
    public void Works_without_Steam()
    {
        var steam = new Steam(new string[0]);
        Assert.Null(steam.FindGame());
        Assert.Null(steam.Program);
        Assert.False(steam.Manages(Root));
    }

    [Fact]
    public void Another_copy_is_not_managed_by_Steam()
    {
        AddGame("Steam");
        Assert.False(Steam().Manages(PathOf("Copy")));
    }
}
