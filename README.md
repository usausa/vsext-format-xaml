# BeaverKnife.FormatXaml

[![Visual Studio Marketplace](https://badgen.net/vs-marketplace/v/usausa.BeaverKnifeFormatXaml)](https://marketplace.visualstudio.com/items?itemName=usausa.BeaverKnifeFormatXaml)
[![NuGet](https://img.shields.io/nuget/v/BeaverKnife.FormatXaml.Tool.svg)](https://www.nuget.org/packages/BeaverKnife.FormatXaml.Tool)

## What is this?

XAML formatter for Visual Studio 2026 and the command line.  
It formats the indentation of element lines, line breaks between elements, line breaks and spaces in tags, and empty elements in `.xaml` and `.axaml` files.  
Text is not changed. In attribute values, only spaces are changed, and only with `formatMarkupExtensions` and `thicknessAttributes`. In comments, only spaces are changed: multi-line comments move as a block, and the padding is changed only with `commentPadding`. Line endings, encoding and the end of the file are changed only with `endOfLine`, `encoding` and `insertFinalNewline`, attributes are reordered only with `sortAttributes` and `firstLineAttributes`, and elements are reordered only with `sortGridChildren`, `sortSetters` and `visualStatesBeforeContent`.

```xml
<!-- Before -->
<StackPanel><Button Name="Save"
    Grid.Row="1" Margin="4"   Content="Save"/>
  <TextBlock Text="Title"
           FontSize="20" >Hello</TextBlock></StackPanel>

<!-- After -->
<StackPanel>
    <Button Name="Save"
            Grid.Row="1"
            Margin="4"
            Content="Save" />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## Visual Studio extension

For Visual Studio 2026 18.12 or later (x64 and Arm64).

- Formats XAML files on save
- `Tools > Format XAML Document` (`Ctrl+K, Ctrl+2`, also in the context menu of the XAML editor) formats the active document
- `Format XAML in Solution`, `Format XAML in Project` and `Format XAML in Folder` in the context menus of Solution Explorer format the `.xaml` and `.axaml` files shown under the selected item. The files are saved, except open documents that already have unsaved changes. Linked files outside the solution and project folders, and files behind symbolic links or junctions, are skipped
- Errors are shown in the Error List, and the log in the `Format XAML` pane of the Output window

| Setting | Default | Description |
|---|---|---|
| Format on save | `true` | Format `.xaml` and `.axaml` files when they are saved |
| Save timeout (ms) | `1000` | Skip formatting on save when it takes longer than this time (100-10000) |

To change the settings, search for `Format XAML` in `Tools > Options`.

`Ctrl+K, Ctrl+2` is also used by XAML Styler. To change it, search for `FormatDocumentCommand` in `Tools > Options > Environment > Keyboard`.

Visual Studio indents new lines by the editor settings, not by `.format-xaml.json`. To use the same indentation, set it in `.editorconfig` (`indent_style`, `indent_size` and `tab_width` correspond to `indentStyle`, `indentSize` and `tabWidth`).

```ini
[*.{xaml,axaml}]
indent_style = space
indent_size = 4
```

## .NET tool

Requires the .NET 10 runtime or later.

```
dotnet tool install -g BeaverKnife.FormatXaml.Tool
```

```
format-xaml check src
format-xaml check src --format sarif > format-xaml.sarif
format-xaml format src --dry-run --format diff
format-xaml format src --write
format-xaml format - --stdin-filename src/MainPage.xaml --stdout < src/MainPage.xaml
format-xaml config show src/MainPage.xaml
format-xaml config migrate Settings.XamlStyler --output .format-xaml.json
```

| Command | Description |
|---|---|
| `check <paths>` | Check whether files need formatting |
| `format <paths>` | Format files. Specify `--write`, `--dry-run` or `--stdout` |
| `config show <path>` | Show the resolved configuration for a file |
| `config migrate <path>` | Convert `Settings.XamlStyler` to `.format-xaml.json` and report how each setting is handled. `--output <path>` writes a new file |

| Option | Description |
|---|---|
| `--write` | Write formatted files |
| `--dry-run` | Report changes without writing files |
| `--stdout` | Write the formatted text to stdout. Requires `-` as the path |
| `--format <text\|json\|diff\|sarif>` | Report format. `diff` is only available with `format --dry-run`, and `sarif` (SARIF 2.1.0) with `check` |
| `--exclude <pattern>` | Glob pattern of paths to exclude |
| `--stdin-filename <path>` | Path used for configuration when reading from stdin (`-`) |
| `--output <path>` | Write the converted configuration to a new file (`config migrate`) |

`--stdout` writes the whole text in the input encoding (`encoding` when set) and writes diagnostics to stderr. Nothing is written to stdout on errors. An excluded file is written as is.

A file whose encoding differs from `encoding` needs formatting. The `text` report adds `(encoding utf-16le -> utf-8)`, the `json` report has `sourceEncoding` and `outputEncoding`, and the `diff` report writes `encoding <path>: utf-16le -> utf-8` before the changes. A UTF-8 BOM is shown as U+FEFF at the start of `diff`.

`--format sarif` reports a file that needs formatting as a warning (`XAMLFORMAT001`) at the first difference (line 1 when only the encoding differs), and file errors as errors. Paths are relative to the current directory (`%SRCROOT%`).

| Exit code | Meaning |
|---|---|
| `0` | Success |
| `1` | Files need formatting (`check`) |
| `2` | Error |
| `130` | Canceled |

JSON report schemas: [cli-result](https://github.com/usausa/vsext-format-xaml/blob/main/schemas/cli-result.schema.json), [config-show](https://github.com/usausa/vsext-format-xaml/blob/main/schemas/config-show.schema.json), [config-migrate](https://github.com/usausa/vsext-format-xaml/blob/main/schemas/config-migrate.schema.json)

## Configuration

`.format-xaml.json` ([schema](https://github.com/usausa/vsext-format-xaml/blob/main/schemas/format-xaml.schema.json)) is searched from the folder of the target file to the parent folders, and the first one is used.  
Comments and trailing commas are allowed.

```json
{
  "$schema": "https://raw.githubusercontent.com/usausa/vsext-format-xaml/main/schemas/format-xaml.schema.json",
  "indentStyle": "space",
  "indentSize": 4,
  "endOfLine": "crlf",
  "encoding": "utf-8-bom",
  "insertFinalNewline": true,
  "indentElements": true,
  "breakElements": true,
  "inlineElements": [ "TextBlock", "Span", "Run" ],
  "maxBlankLines": 1,
  "trimBlankLines": "nested",
  "wrapMode": "attributes",
  "maxAttributesOnOneLine": 2,
  "maxAttributesPerLine": null,
  "firstAttributeOnSameLine": true,
  "fillFirstLine": true,
  "attributeIndent": "align",
  "maxLineLength": 120,
  "wrapLongElements": false,
  "separateMarkupExtensions": false,
  "noWrapElements": [ "Setter" ],
  "rootElementWrap": "always",
  "attributeGroups": [ "xmlns, xmlns:*", "x:Key, x:Name, Name", "Grid.*", "*", "*:*" ],
  "separateAttributeGroups": true,
  "separateCatchAllAttributes": true,
  "sortAttributes": false,
  "sortAttributesByName": false,
  "firstLineAttributes": [ "x:Key", "x:Name" ],
  "closingBracketOnNewLine": false,
  "spaceBeforeClosingSlash": true,
  "collapseEmptyElements": "empty",
  "sortGridChildren": false,
  "sortSetters": false,
  "visualStatesBeforeContent": false,
  "formatMarkupExtensions": true,
  "wrapMarkupExtensions": "long",
  "noWrapMarkupExtensions": [ "Binding" ],
  "thicknessAttributes": [ "Margin", "Padding", "BorderThickness" ],
  "commentPadding": 1,
  "indentComments": true,
  "exclude": [ "Generated", "**/*.g.xaml" ]
}
```

| Key | Default | Description |
|---|---|---|
| `indentStyle` | `space` | `space` or `tab` |
| `indentSize` | `4` | Indent size (1-100) |
| `tabWidth` | `indentSize` | Tab width (1-100) |
| `endOfLine` | `null` | `lf` or `crlf`. Converts all line breaks in the file, including attribute values, comments, CDATA and `xml:space="preserve"` elements (`null` keeps line breaks) |
| `encoding` | `null` | `utf-8`, `utf-8-bom`, `utf-16le` or `utf-16be`. The .NET tool writes files in this encoding and changes the `encoding` of the XML declaration to `utf-8` or `utf-16` when it does not match (`null` keeps the encoding). The Visual Studio extension does not change the encoding of open documents |
| `insertFinalNewline` | `null` | `true`: end the file with one line break, `false`: remove whitespace at the end of the file (`null` keeps the end of the file) |
| `indentElements` | `true` | Indent lines that start with a tag, comment, CDATA or processing instruction by the element depth |
| `breakElements` | `true` | Put each element on its own line when the parent contains elements and no text |
| `inlineElements` | `TextBlock`, `Span`, `Run` and other text elements | Element names whose content is not broken into lines. Names without a prefix also match elements with a prefix (`TextBlock` matches `ui:TextBlock`) |
| `maxBlankLines` | `1` | Maximum number of consecutive blank lines between tags (`null` for unlimited) |
| `trimBlankLines` | `none` | `none`: keep blank lines after start tags and before end tags, `nested`: remove them except next to the tags of the root element, `all`: remove all of them |
| `wrapMode` | `attributes` | `none`: put attributes on one line, `attributes`: wrap by the number of attributes |
| `maxAttributesOnOneLine` | `2` | Wrap when the number of attributes exceeds this value |
| `maxAttributesPerLine` | `null` | Attributes per line after wrapping (`null` for unlimited) |
| `firstAttributeOnSameLine` | `true` | Keep the first attribute on the element line |
| `fillFirstLine` | `true` | Continue the first attribute line by the same rules as the following lines |
| `attributeIndent` | `align` | `align`: align with the first attribute, `indent`: one indent from the element line |
| `maxLineLength` | `null` | Start a new line in wrapped elements when a line exceeds this length. Does not wrap elements by itself |
| `wrapLongElements` | `false` | Also wrap elements that exceed `maxLineLength` on one line. Requires `maxLineLength` |
| `separateMarkupExtensions` | `false` | Put attributes whose values are markup extensions (start with `{`, except `{}`) on their own lines in wrapped elements |
| `noWrapElements` | `[]` | Element names (as written, e.g. `Setter`, `x:Array`) whose attributes are put on one line |
| `rootElementWrap` | `default` | `default`: wrap the root element like other elements, `always`: always wrap it, `never`: put its attributes on one line. Takes precedence over `wrapMode` and `noWrapElements` |
| `attributeGroups` | `[]` | Comma-separated attribute name patterns per group. `*` and `?` are wildcards, and the prefix is matched separately (`*` does not match `x:Name`; use `*:*`). The most specific pattern wins |
| `separateAttributeGroups` | `true` | Start a new line when the attribute group changes |
| `separateCatchAllAttributes` | `true` | Put attributes matched by `*`, `*:*` or `prefix:*`, or by no pattern, on their own lines in wrapped elements |
| `sortAttributes` | `false` | Sort attributes in the order of `attributeGroups`, then the order of patterns in the group. Requires `attributeGroups` |
| `sortAttributesByName` | `false` | Sort attributes matched by the same pattern by name. `false` keeps the written order |
| `firstLineAttributes` | `[]` | Attribute name patterns (one pattern of `attributeGroups` per item). Matched attributes are moved to the front in this order and put on the element line of wrapped elements |
| `closingBracketOnNewLine` | `false` | Put `>` or `/>` of wrapped elements on a new line |
| `spaceBeforeClosingSlash` | `true` | Put a space before `/>` |
| `collapseEmptyElements` | `empty` | `none`: keep end tags, `empty`: change `<Grid></Grid>` to `<Grid />`, `whitespace`: also collapse elements with whitespace-only content. Types created from text (such as `String`, `Thickness` and `Color`), `x:Arguments` and elements with `xml:space` are not changed |
| `sortGridChildren` | `false` | Sort the child elements of `Grid` by `Grid.Row`, then `Grid.Column`. Elements that overlap, or that affect the sizes of the same rows or columns by spans, keep their order |
| `sortSetters` | `false` | Sort `Setter` elements by `Property` in the order of `attributeGroups` and `firstLineAttributes`. Setters matched by the same pattern keep the written order. Setters whose values are elements are put last. Requires `attributeGroups` |
| `visualStatesBeforeContent` | `false` | Put `VisualStateManager.VisualStateGroups` after the property elements and before the content |
| `formatMarkupExtensions` | `false` | Normalize spaces in markup extensions, e.g. `{Binding Name ,Mode = OneWay}` to `{Binding Name, Mode=OneWay}`. Values that cannot be parsed are not changed, such as MAUI C# expressions and names without a prefix that are not built-in markup extensions |
| `wrapMarkupExtensions` | `none` | `long`: break markup extensions after each comma when the attribute exceeds `maxLineLength`, `always`: always break them. Only values with two or more arguments in wrapped elements, except `x:Bind` and attributes whose names start with `x:`. Requires `formatMarkupExtensions` (and `maxLineLength` for `long`) |
| `noWrapMarkupExtensions` | `["Binding"]` | Markup extension names (as written) that `wrapMarkupExtensions` does not break. `x:Bind` is never broken |
| `thicknessAttributes` | `[]` | Attribute name patterns (one pattern of `attributeGroups` per item). Spaces around commas are removed in comma-separated numbers, e.g. `0, 4` to `0,4`. `Value` of `Setter` is matched by `Property`. Space-separated values are not changed |
| `commentPadding` | `null` | Number of spaces (0-100) after `<!--` and before `-->` in single-line comments (`null` keeps comments). Comments that contain both `<` and `>`, `#region` or `#endregion` are not changed, nor are comments that end with `-` when `0` |
| `indentComments` | `true` | Move the other lines of multi-line comments by the same width as `<!--`. They are not changed when one of them has too little indentation to move left |
| `exclude` | `[]` | Glob patterns relative to the configuration file. A pattern without `/` matches a name at any level. `/Generated` matches only the one next to the configuration file |

Whitespace in text, `String` elements, comments, CDATA, attribute values and `xml:space="preserve"` elements is not changed, except by `commentPadding`, `indentComments`, `formatMarkupExtensions`, `thicknessAttributes` and `endOfLine` (`xml:space="preserve"` elements are changed only by `endOfLine`).
Whitespace-only content of an element (`<Grid> </Grid>`) is not changed unless `collapseEmptyElements` is `whitespace`. Avalonia passes it to type converters (e.g. `SolidColorBrush`), so `whitespace` can change the result.

XAML sets properties in the order of attributes and setters. When the order matters, put them in one group in the required order. For example, `Slider` needs `"Minimum, Maximum, Value"` in Avalonia and `"Value, Minimum, Maximum"` in styles of .NET MAUI.

`sortGridChildren`, `sortSetters` and `visualStatesBeforeContent` move elements together with the comments directly above them and on the same line. Blank lines divide the elements into blocks, and the blocks keep their contents. Elements are not moved when the parent contains text or comments that mark a range, such as `#region` and `ReSharper disable`.
The tab order and the reading order follow the order of the elements, so `sortGridChildren` can change them.

See [configuration examples](https://github.com/usausa/vsext-format-xaml/blob/main/docs/configuration-examples.md) for the output of each setting.

## Excluding part of a file

The part between `<!-- @formatter:off -->` and `<!-- @formatter:on -->` is not formatted. Without `@formatter:on`, the rest of the file is not formatted.

```xml
<Grid>
    <!-- @formatter:off -->
    <Button Grid.Row="0" Grid.Column="0"  Content="7"  Margin="4" />
    <Button Grid.Row="0" Grid.Column="10" Content="+"  Margin="4" />
    <!-- @formatter:on -->
</Grid>
```

- The next `@formatter:on` ends the part, regardless of the element level.
- A reason can follow the marker after a space or symbol, e.g. `<!-- @formatter:off: aligned by hand -->`.
- The two comments are formatted like other comments.
- `endOfLine`, `encoding` and `insertFinalNewline` are applied to the whole file.

To exclude whole files, use `exclude`.

## Limitations

- The .NET tool reads UTF-8 (with or without BOM) and UTF-16 with BOM. Files with a DTD are not formatted.
- Up to 16M characters per file and an element depth of 512.
- Undeclared namespace prefixes (e.g. MAUI 11 implicit namespaces) are not reported. WPF and WinUI files are handled as generic XAML.
- The output is not compatible with XAML Styler.
- The Visual Studio extension does not format a document after Save As (`XAMLFORMAT301`), because Visual Studio does not return its current text. Reopen the solution to format the document.
- In rare cases, Visual Studio does not load the extension when it starts together with a solution, and files are not formatted on save. Run `Format XAML Document` once, or restart Visual Studio.
- `formatMarkupExtensions`, `wrapMarkupExtensions` and `thicknessAttributes` change only whitespace that the XAML parsers of WPF, WinUI 3, .NET MAUI and Avalonia ignore.
- Tested with Visual Studio 2026 18.12 and 18.13 (x64), WPF, WinUI 3, .NET MAUI 10.0 and 11.0, and Avalonia 12 on Windows 11, and the .NET tool on Windows 11 and Ubuntu 22.04.
