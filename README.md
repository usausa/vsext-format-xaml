# BeaverKnife.FormatXaml

[![NuGet](https://img.shields.io/nuget/v/BeaverKnife.FormatXaml.Tool.svg)](https://www.nuget.org/packages/BeaverKnife.FormatXaml.Tool)

## What is this?

XAML formatter for Visual Studio 2026 and the command line.  
It formats line breaks and spaces between the attributes of start tags in `.xaml` and `.axaml` files.  
Attribute values, attribute order, element content, line endings and encoding are not changed.

```xml
<!-- Before -->
<Button Name="Save"
    Grid.Row="1" Margin="4"   Content="Save"/>
<TextBlock Text="Title"
           FontSize="20" >Hello</TextBlock>

<!-- After -->
<Button Name="Save"
        Grid.Row="1"
        Margin="4"
        Content="Save" />
<TextBlock Text="Title" FontSize="20">Hello</TextBlock>
```

## Visual Studio extension

For Visual Studio 2026 18.12 or later (x64).

- Formats XAML files on save
- `Tools > Format XAML Document` formats the active document
- Errors are shown in the Error List, and the log in the `Format XAML` pane of the Output window

| Setting | Default | Description |
|---|---|---|
| Format on save | `true` | Format `.xaml` and `.axaml` files when they are saved |
| Save timeout (ms) | `1000` | Skip formatting on save when it takes longer than this time (100-10000) |

## .NET tool

```
dotnet tool install -g BeaverKnife.FormatXaml.Tool
```

```
format-xaml check src
format-xaml format src --dry-run --format diff
format-xaml format src --write
format-xaml config show src/MainPage.xaml
```

| Command | Description |
|---|---|
| `check <paths>` | Check whether files need formatting |
| `format <paths>` | Format files. Specify `--write` or `--dry-run` |
| `config show <path>` | Show the resolved configuration for a file |

| Option | Description |
|---|---|
| `--write` | Write formatted files |
| `--dry-run` | Report changes without writing files |
| `--format <text\|json\|diff>` | Report format. `diff` is only available with `format --dry-run` |
| `--dialect <auto\|xml\|maui11\|avalonia>` | XAML dialect |
| `--exclude <pattern>` | Glob pattern of paths to exclude |
| `--stdin-filename <path>` | Path used for configuration when reading from stdin (`-`) |

| Exit code | Meaning |
|---|---|
| `0` | Success |
| `1` | Files need formatting (`check`) |
| `2` | Error |
| `130` | Canceled |

JSON report schemas: [cli-result](https://github.com/usausa/vsext-format-xaml/blob/main/schemas/cli-result.schema.json), [config-show](https://github.com/usausa/vsext-format-xaml/blob/main/schemas/config-show.schema.json)

## Configuration

`.format-xaml.json` ([schema](https://github.com/usausa/vsext-format-xaml/blob/main/schemas/format-xaml.schema.json)) is searched from the folder of the target file to the parent folders, and the first one is used.  
Comments and trailing commas are allowed. The command-line options take precedence over the file.

```json
{
  "indentStyle": "space",
  "indentSize": 4,
  "wrapMode": "attributes",
  "maxAttributesOnOneLine": 2,
  "maxAttributesPerLine": 1,
  "firstAttributeOnSameLine": true,
  "attributeIndent": "align",
  "noWrapElements": [ "Setter" ],
  "separateAttributeGroups": true,
  "attributeGroups": [ "xmlns, xmlns:*", "x:Key, x:Name, Name", "Grid.*", "*", "*:*" ],
  "maxLineLength": 120,
  "closingBracketOnNewLine": false,
  "spaceBeforeClosingSlash": true,
  "dialect": "auto",
  "exclude": [ "Generated", "**/*.g.xaml" ]
}
```

| Key | Default | Description |
|---|---|---|
| `indentStyle` | `space` | `space` or `tab` |
| `indentSize` | `4` | Indent size of continuation lines |
| `tabWidth` | `indentSize` | Tab width |
| `wrapMode` | `attributes` | `none`: put attributes on one line, `attributes`: wrap by the number of attributes |
| `maxAttributesOnOneLine` | `2` | Wrap when the number of attributes exceeds this value |
| `maxAttributesPerLine` | `1` | Attributes per line after wrapping (`null` for unlimited) |
| `firstAttributeOnSameLine` | `true` | Keep the first attribute on the element line |
| `attributeIndent` | `align` | `align`: align with the first attribute, `indent`: one indent from the element line |
| `noWrapElements` | `[]` | Element names (as written, e.g. `Setter`, `x:Array`) whose attributes are put on one line |
| `separateAttributeGroups` | `false` | Start a new line when the attribute group changes. Requires `attributeGroups` |
| `attributeGroups` | `[]` | Comma-separated attribute name patterns per group. `*` and `?` are wildcards, and the prefix is matched separately (`*` does not match `x:Name`; use `*:*`). The most specific pattern wins. Attributes are not reordered |
| `maxLineLength` | `null` | Start a new line when a continuation line exceeds this length. Does not wrap elements by itself |
| `closingBracketOnNewLine` | `false` | Put `>` or `/>` of wrapped elements on a new line |
| `spaceBeforeClosingSlash` | `true` | Put a space before `/>` |
| `dialect` | `auto` | `auto`, `xml`, `maui11` (MAUI 11 implicit namespaces) or `avalonia` |
| `exclude` | `[]` | Glob patterns relative to the configuration file. A pattern without `/` matches a name at any level |

See [configuration examples](https://github.com/usausa/vsext-format-xaml/blob/main/docs/configuration-examples.md) for the output of each setting.
