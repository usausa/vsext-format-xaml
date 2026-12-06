# Configuration examples

Results of formatting the following input with each `.format-xaml.json` setting. Keys that are not listed use the default values.

```xml
<StackPanel>
    <Button Name="Save"
            Grid.Row="1" Margin="4"   Content="Save"/>
    <TextBlock Text="Title"
               FontSize="20" >Hello</TextBlock>
</StackPanel>
```

A single space is put before `/>` (unless `spaceBeforeClosingSlash` is `false`), and no space before `>`.  
The indent of element lines, attribute values, line breaks in attribute values and `xml:space="preserve"` elements are not changed.

## Default

```json
{
  "wrapMode": "attributes",
  "maxAttributesOnOneLine": 2,
  "maxAttributesPerLine": 1,
  "firstAttributeOnSameLine": true,
  "attributeIndent": "align"
}
```

Elements with more than 2 attributes are wrapped one attribute per line and aligned with the first attribute.

```xml
<StackPanel>
    <Button Name="Save"
            Grid.Row="1"
            Margin="4"
            Content="Save" />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## wrapMode

`"wrapMode": "none"` replaces line breaks between attributes with a space regardless of the number of attributes.

```xml
<StackPanel>
    <Button Name="Save" Grid.Row="1" Margin="4" Content="Save" />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## maxAttributesOnOneLine

`0` wraps every element that has attributes.

```xml
<StackPanel>
    <Button Name="Save"
            Grid.Row="1"
            Margin="4"
            Content="Save" />
    <TextBlock Text="Title"
               FontSize="20">Hello</TextBlock>
</StackPanel>
```

`4` does not wrap elements with 4 or fewer attributes.

```xml
<StackPanel>
    <Button Name="Save" Grid.Row="1" Margin="4" Content="Save" />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## maxAttributesPerLine

`2` puts up to 2 attributes on each line after wrapping.

```xml
<Button Name="Save"
        Grid.Row="1" Margin="4"
        Content="Save" />
```

`null` puts the remaining attributes on one line.

```xml
<Button Name="Save"
        Grid.Row="1" Margin="4" Content="Save" />
```

## firstAttributeOnSameLine

`false` moves the first attribute of wrapped elements to the next line. Continuation lines are indented one level from the element line.

```xml
<Button
    Name="Save"
    Grid.Row="1"
    Margin="4"
    Content="Save" />
```

## fillFirstLine

`"maxAttributesPerLine": 2` with `"fillFirstLine": true` puts up to 2 attributes on the first line too.

```xml
<Button Name="Save" Grid.Row="1"
        Margin="4" Content="Save" />
```

## attributeIndent

`"indent"` indents continuation lines one level from the element line instead of aligning them with the first attribute.

```xml
<Button Name="Save"
    Grid.Row="1"
    Margin="4"
    Content="Save" />
```

## indentStyle / indentSize

One indent level follows `indentStyle` and `indentSize`. `"indentSize": 2` with `"attributeIndent": "indent"`:

```xml
<Button Name="Save"
  Grid.Row="1"
  Margin="4"
  Content="Save" />
```

`"indentStyle": "tab"` uses one tab per level. With `"attributeIndent": "align"`, the aligned part is filled with spaces, and tabs in the element line are kept.

## noWrapElements

`[ "Button" ]` puts the attributes of `Button` on one line. Names are compared as written, including the prefix.

```xml
<StackPanel>
    <Button Name="Save" Grid.Row="1" Margin="4" Content="Save" />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## separateAttributeGroups / attributeGroups

With `"maxAttributesPerLine": null`, a new line is started when the group changes.

```json
{
  "maxAttributesPerLine": null,
  "separateAttributeGroups": true,
  "attributeGroups": [ "Name", "Grid.*", "*" ]
}
```

```xml
<Button Name="Save"
        Grid.Row="1"
        Margin="4" Content="Save" />
```

Each item is a comma-separated list of patterns such as `"xmlns, xmlns:*"`. Attributes that match no pattern form the last group.

## sortAttributes / sortAttributesByName

`"sortAttributes": true` with `"attributeGroups": [ "Name", "Margin", "*" ]` sorts attributes in the order of the groups. Attributes matched by the same pattern keep the written order.

```xml
<Button Name="Save"
        Margin="4"
        Grid.Row="1"
        Content="Save" />
```

`"sortAttributesByName": true` sorts them by name.

```xml
<StackPanel>
    <Button Name="Save"
            Margin="4"
            Content="Save"
            Grid.Row="1" />
    <TextBlock FontSize="20" Text="Title">Hello</TextBlock>
</StackPanel>
```

## maxLineLength

`"maxAttributesPerLine": null` with `"maxLineLength": 40` starts a new line when a continuation line exceeds 40 characters.

```xml
<Button Name="Save"
        Grid.Row="1" Margin="4"
        Content="Save" />
```

## closingBracketOnNewLine

`true` puts `>` or `/>` of wrapped elements on a new line at the indent of the element line.

```xml
<StackPanel>
    <Button Name="Save"
            Grid.Row="1"
            Margin="4"
            Content="Save"
    />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## spaceBeforeClosingSlash

`false` removes the space before `/>`.

```xml
<Button Name="Save"
        Grid.Row="1"
        Margin="4"
        Content="Save"/>
```
