# Format XAML for Visual Studio

XAML formatter for Visual Studio 2026.
It formats the indentation of element lines, line breaks between elements, line breaks and spaces between attributes, and empty elements in `.xaml` and `.axaml` files.
Attribute values, text, line endings and encoding are not changed. Attributes are reordered only with `sortAttributes` and `firstLineAttributes`, and comments are changed only with `commentPadding`.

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
- `Tools > Format XAML Document` formats the active document
- Errors are shown in the Error List, and the log in the `Format XAML` pane of the Output window
- Supports .NET MAUI 11 (implicit namespaces and C# expressions) and Avalonia. WPF and WinUI files are handled as generic XAML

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

See the [repository](https://github.com/usausa/vsext-format-xaml) for all settings.
