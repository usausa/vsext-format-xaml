namespace BeaverKnife.FormatXaml.Core.Schemas;

using System.Text.Json.Nodes;

using BeaverKnife.FormatXaml.Core.Cli;
using BeaverKnife.FormatXaml.Core.Configuration;

public sealed class CliResultSchemaTests
{
    private const string Formatted = "<Grid A=\"1\" B=\"2\" />\n";

    private const string Unformatted = "<Grid   A=\"1\"\n   B=\"2\"/>\n";

    [Theory]
    [InlineData("check", "--format", "json")]
    [InlineData("format", "--dry-run", "--format", "json")]
    [InlineData("format", "--write", "--format", "json")]
    [InlineData("check", "Generated/Page.xaml", "--format", "json")]
    [InlineData("check", "Missing.xaml", "--format", "json")]
    [InlineData("format", "--format", "json")]
    public async Task OutputMatchesSchema(params string[] args)
    {
        using var temp = CreateFiles();

        var result = await CliRunner.RunAsync(temp.Path, args);

        SchemaValidator.AssertValid(SchemaValidator.CliResult, result.Output);
    }

    [Fact]
    public async Task EncodingChangeMatchesSchema()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "encoding": "utf-8-bom" }""");
        temp.Write("A.xaml", Formatted);
        temp.Write("B.xaml", "<Grid>\n");

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "json");

        SchemaValidator.AssertValid(SchemaValidator.CliResult, result.Output);
    }

    [Theory]
    [InlineData("MainPage.xaml")]
    [InlineData("Generated/Page.xaml")]
    [InlineData("Invalid/Page.xaml")]
    public async Task ConfigShowMatchesSchema(params string[] args)
    {
        using var temp = CreateFiles();

        var result = await CliRunner.RunAsync(temp.Path, ["config", "show", .. args, "--format", "json"]);

        SchemaValidator.AssertValid(SchemaValidator.ConfigShow, result.Output);
    }

    [Theory]
    [InlineData("summary", null)]
    [InlineData("command", "\"config\"")]
    [InlineData("files/0/status", "\"unchanged\"")]
    [InlineData("files/0/sourceTextHash", "\"sha256:0\"")]
    [InlineData("files/0/edits/0/offset", "-1")]
    [InlineData("files/0/sourceEncoding", null)]
    [InlineData("files/0/outputEncoding", "\"utf-16\"")]
    [InlineData("files/0/outputEncoding", "null")]
    [InlineData("files/1/outputEncoding", "\"utf-8\"")]
    [InlineData("files/1/diagnostics/0/code", "\"XAML100\"")]
    [InlineData("files/1/diagnostics/0/line", "0")]
    public async Task InvalidOutputIsRejected(string location, string? value)
    {
        using var temp = CreateFiles();
        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "json");
        var validator = SchemaValidator.Create(SchemaValidator.CliResult);
        Assert.True(validator.Validate(result.Output).IsValid);

        Assert.False(validator.Validate(Modify(result.Output, location, value)).IsValid);
    }

    [Theory]
    [InlineData("command", "\"check\"")]
    [InlineData("command", "\"config\"")]
    [InlineData("excluded", null)]
    [InlineData("values/0/value", "{}")]
    [InlineData("values/0/value", "[1]")]
    [InlineData("values/0/key", "\"unknown\"")]
    [InlineData("values/0/origin", "\"file\"")]
    [InlineData("values/0/path", "\"x\"")]
    [InlineData("values/1/line", "null")]
    public async Task InvalidConfigShowIsRejected(string location, string? value)
    {
        using var temp = CreateFiles();
        var result = await CliRunner.RunAsync(temp.Path, "config", "show", "MainPage.xaml", "--format", "json");
        var validator = SchemaValidator.Create(SchemaValidator.ConfigShow);
        Assert.True(validator.Validate(result.Output).IsValid);

        Assert.False(validator.Validate(Modify(result.Output, location, value)).IsValid);
    }

    private static TempDirectory CreateFiles()
    {
        var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, "{\n  \"indentSize\": 4,\n  \"exclude\": [ \"Generated\" ]\n}\n");
        temp.Write("A.xaml", Unformatted);
        temp.Write("B.xaml", "<Grid>\n");
        temp.Write("C.xaml", Formatted);
        temp.Write("Generated/Page.xaml", Unformatted);
        temp.Write("Invalid/.format-xaml.json", "{\n  \"indentSize\": 0\n}\n");
        temp.Write("Invalid/Page.xaml", Formatted);
        return temp;
    }

    private static string Modify(string json, string location, string? value)
    {
        var root = JsonNode.Parse(json)!;
        var segments = location.Split('/');
        var parent = segments[..^1].Aggregate(root, static (node, segment) => Int32.TryParse(segment, out var index) ? node[index]! : node[segment]!);
        var name = segments[^1];
        if (value is null)
        {
            parent.AsObject().Remove(name);
        }
        else if (Int32.TryParse(name, out var index))
        {
            parent[index] = JsonNode.Parse(value);
        }
        else
        {
            parent[name] = JsonNode.Parse(value);
        }

        return root.ToJsonString();
    }
}
