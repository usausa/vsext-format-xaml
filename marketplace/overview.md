# Format XAML for Visual Studio

XAML formatter for Visual Studio 2026.
It formats the indentation of element lines, line breaks between elements, line breaks and spaces between attributes, and empty elements in `.xaml` and `.axaml` files.
Attribute values, text and encoding are not changed. Line endings and the end of the file are changed only with `endOfLine` and `insertFinalNewline`, attributes are reordered only with `sortAttributes` and `firstLineAttributes`, and comments are changed only with `commentPadding`.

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

## Features

- Formats XAML files on save
- `Tools > Format XAML Document` (`Ctrl+K, Ctrl+2`, also in the context menu of the XAML editor) formats the active document
- Errors are shown in the Error List, and the log in the `Format XAML` pane of the Output window
- Supports .NET MAUI 11 (implicit namespaces and C# expressions) and Avalonia. WPF and WinUI files are handled as generic XAML

To turn off formatting on save, search for `Format XAML` in `Tools > Options`.

`Ctrl+K, Ctrl+2` is also used by XAML Styler. To change it, search for `FormatDocumentCommand` in `Tools > Options > Environment > Keyboard`.

## Configuration

Formatting is configured with `.format-xaml.json`, searched from the folder of the file to the parent folders.
The same configuration is used by the `format-xaml` .NET tool.

```json
{
  "$schema": "https://raw.githubusercontent.com/usausa/vsext-format-xaml/main/schemas/format-xaml.schema.json",
  "indentSize": 4,
  "maxAttributesOnOneLine": 2,
  "attributeGroups": [ "xmlns, xmlns:*", "x:Key, x:Name, Name", "*", "*:*" ]
}
```

Visual Studio indents new lines by the editor settings, not by `.format-xaml.json`. To use the same indentation, set it in `.editorconfig` (`indent_style`, `indent_size` and `tab_width` correspond to `indentStyle`, `indentSize` and `tabWidth`).

```ini
[*.{xaml,axaml}]
indent_style = space
indent_size = 4
```

See the [repository](https://github.com/usausa/vsext-format-xaml) for all settings.
