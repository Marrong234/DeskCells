namespace DeskCells.Tests;

public sealed class ZoneStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("DeskCellsTests").FullName;
    private string File_ => Path.Combine(_folder, "sub", "zones.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void ThemeRoundTripsAndIsOptional()
    {
        Write("""{"version":1,"zones":[]}""");
        var store = new ZoneStore(File_);
        store.Load();
        Assert.Null(store.Theme);
        store.Theme = "Paper";
        store.Save([]);
        var again = new ZoneStore(File_);
        again.Load();
        Assert.Equal(("Paper", null), (again.Theme, again.BackupPath));
    }

    [Fact]
    public void LanguageRoundTripsAndIsOptional()
    {
        Write("""{"version":1,"zones":[],"theme":"Paper"}""");
        var store = new ZoneStore(File_);
        store.Load();
        Assert.Null(store.Language);
        store.Language = Texts.Korean;
        store.Save([]);
        var again = new ZoneStore(File_);
        again.Load();
        Assert.Equal((Texts.Korean, "Paper", null), (again.Language, again.Theme, again.BackupPath));
    }

    [Fact]
    public void MissingFileIsEmpty()
    {
        var store = new ZoneStore(File_);
        Assert.Empty(store.Load());
        Assert.Null(store.BackupPath);
    }

    [Fact]
    public void RoundTrips()
    {
        var zone = new Zone { Name = "작업 \"A\"", Color = "#FF8800", Thickness = 7, Style = "Neon", Corners = ZoneTests.Parse("6,2 11,2 11,5 9,5 9,4 6,4") };
        var store = new ZoneStore(File_);
        store.Save([new Zone { Name = "old", Corners = ZoneTests.Parse("0,0 1,0 1,1") }]);
        store.Save([zone]);

        var loaded = Assert.Single(new ZoneStore(File_).Load());
        Assert.Equal((zone.Name, zone.Color, zone.Thickness, zone.Style), (loaded.Name, loaded.Color, loaded.Thickness, loaded.Style));
        Assert.Equal(zone.Corners, loaded.Corners);
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(File_)!)); // No temporary or backup file left.
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ broken")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"version":99,"zones":[]}""")]
    [InlineData("""{"version":1,"zones":null}""")]
    [InlineData("""{"version":1,"zones":[null]}""")]
    [InlineData("""{"version":1,"zones":[{"name":null,"color":null,"corners":null}]}""")]
    public void UnreadableFileIsKeptAside(string content)
    {
        Write(content);
        var store = new ZoneStore(File_);
        Assert.Empty(store.Load());
        store.Save([]);
        Assert.Equal(content, File.ReadAllText(store.BackupPath!));
    }

    [Theory]
    [InlineData("", "Solid")]
    [InlineData("\"style\":\"from a newer version\",", "from a newer version")]
    public void OlderAndNewerStylesLoad(string json, string style)
    {
        Write($$"""{"version":1,"zones":[{{{json}}"name":"a","corners":[{"column":0,"row":0},{"column":2,"row":0},{"column":2,"row":2}]}]}""");
        var store = new ZoneStore(File_);
        Assert.Equal(style, Assert.Single(store.Load()).Style);
        Assert.Null(store.BackupPath);
        Assert.Equal("Solid", BorderStyle.Find(style).Name);
    }

    [Theory]
    [InlineData("Yet R", "Segoe UI")]
    [InlineData("Malgun Gothic", "Malgun Gothic")]
    public void RestrictedFontBecomesTheDefault(string saved, string expected)
    {
        Write($$"""{"version":1,"zones":[{"name":"a","fontFamily":"{{saved}}","corners":[{"column":0,"row":0},{"column":2,"row":0},{"column":2,"row":2}]}]}""");
        var store = new ZoneStore(File_);
        Assert.Equal(expected, Assert.Single(store.Load()).FontFamily);
        Assert.Null(store.BackupPath);
    }

    [Fact]
    public void InvalidZoneIsDroppedAndOthersKept()
    {
        const string content = """
            {"version":1,"zones":[
              {"name":"ok","color":"#112233","thickness":2,"corners":[{"column":0,"row":0},{"column":2,"row":0},{"column":2,"row":2}]},
              {"name":"bad","color":"#112233","thickness":2,"corners":[{"column":0,"row":0},{"column":2,"row":0}]}]}
            """;
        Write(content);
        var store = new ZoneStore(File_);
        Assert.Equal("ok", Assert.Single(store.Load()).Name);
        Assert.Equal(content, File.ReadAllText(store.BackupPath!));
    }

    private void Write(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, content);
    }
}
