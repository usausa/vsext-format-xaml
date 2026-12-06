namespace VSExtensions.FormatXaml.Core.Fixtures;

using System.Text.Json;
using System.Text.Json.Serialization;

using VSExtensions.FormatXaml.Core.Formatting;
using VSExtensions.FormatXaml.Core.Options;

internal sealed record FixtureCase(
    string Name,
    string Input,
    string Expected,
    FormatterOptions Options,
    FormatStatus Status,
    IReadOnlyList<string> Diagnostics)
{
    private const string InputFileName = "input";

    private const string ExpectedFileName = "expected";

    private const string SettingsFileName = "fixture.json";

    private static readonly string[] Extensions = [".xaml", ".axaml"];

    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Cases");

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static TheoryData<string> Discover()
    {
        var data = new TheoryData<string>();
        foreach (var directory in Directory.EnumerateDirectories(Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            if (FindInput(directory) is not null)
            {
                data.Add(Path.GetRelativePath(Root, directory).Replace(Path.DirectorySeparatorChar, '/'));
            }
        }

        return data;
    }

    public static FixtureCase Load(string name)
    {
        var directory = Path.Combine(Root, name);
        var inputPath = FindInput(directory) ?? throw new FileNotFoundException(null, directory);
        var input = File.ReadAllText(inputPath);

        var expectedPath = Path.Combine(directory, ExpectedFileName + Path.GetExtension(inputPath));
        var expected = File.Exists(expectedPath) ? File.ReadAllText(expectedPath) : input;

        var settingsPath = Path.Combine(directory, SettingsFileName);
        var settings = File.Exists(settingsPath)
            ? JsonSerializer.Deserialize<FixtureSettings>(File.ReadAllText(settingsPath), SerializerOptions) ?? new FixtureSettings()
            : new FixtureSettings();

        return new FixtureCase(name, input, expected, settings.Options ?? FormatterOptions.Default, settings.Status, settings.Diagnostics);
    }

    public override string ToString() => Name;

    private static string? FindInput(string directory)
    {
        return Extensions
            .Select(x => Path.Combine(directory, InputFileName + x))
            .FirstOrDefault(File.Exists);
    }
}
