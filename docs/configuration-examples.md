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

In every setting, a single space is put before `/>`, and no space before `>`.  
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
