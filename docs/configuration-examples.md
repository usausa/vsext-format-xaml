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

A single space is put before `/>` (unless `spaceBeforeClosingSlash` is `false`), and no space before `>` or around `=`. Multi-line comments move as a block (unless `indentComments` is `false`).  
Attribute values, line breaks in attribute values, text, comments and `xml:space="preserve"` elements are not changed, except by `formatMarkupExtensions`, `wrapMarkupExtensions`, `thicknessAttributes`, `commentPadding`, `indentComments` and `endOfLine`.  
The part between `<!-- @formatter:off -->` and `<!-- @formatter:on -->` is not formatted.

## Default

```json
{
  "indentElements": true,
  "breakElements": true,
  "maxBlankLines": 1,
  "trimBlankLines": "none",
  "wrapMode": "attributes",
  "maxAttributesOnOneLine": 2,
  "maxAttributesPerLine": null,
  "firstAttributeOnSameLine": true,
  "fillFirstLine": true,
  "attributeIndent": "align",
  "separateAttributeGroups": true,
  "separateCatchAllAttributes": true,
  "collapseEmptyElements": "empty",
  "indentComments": true
}
```

Elements with more than 2 attributes are wrapped and aligned with the first attribute. Without `attributeGroups`, each attribute is put on its own line.

```xml
<StackPanel>
    <Button Name="Save"
            Grid.Row="1"
            Margin="4"
            Content="Save" />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## indentStyle / indentSize

One indent level follows `indentStyle` and `indentSize`. `"indentSize": 2` with `"attributeIndent": "indent"`:

```xml
<Button Name="Save"
  Grid.Row="1"
  Margin="4"
  Content="Save" />
```

`"indentStyle": "tab"` uses one tab per level. With `"attributeIndent": "align"`, the aligned part after the indent is filled with spaces.

## endOfLine

`"lf"` or `"crlf"` converts all line breaks in the file, including attribute values, comments, CDATA and `xml:space="preserve"` elements. Character references such as `&#13;&#10;` are not changed.  
`null` keeps line breaks, and new line breaks use the most common line break in the file.

## encoding

`"utf-8"`, `"utf-8-bom"`, `"utf-16le"` or `"utf-16be"`. Files are written in this encoding, and the `encoding` of the XML declaration is changed to `utf-8` or `utf-16` when it does not match.

```xml
<?xml version="1.0" encoding="utf-16"?>
```

```xml
<?xml version="1.0" encoding="utf-8"?>
```

`null` keeps the encoding. The encoding of documents open in Visual Studio is not changed. `Format XAML in Solution`, `Format XAML in Project` and `Format XAML in Folder` change the encoding of files that are not open.

## insertFinalNewline

`true` ends the file with one line break, and `false` removes whitespace at the end of the file. `null` keeps the end of the file.  
When `endOfLine` is `null`, `true` keeps the first line break at the end of the file, or adds the most common line break in the file.

## indentElements / breakElements

The default settings format the following input:

```xml
<StackPanel><Button Content="Save"/>
  <TextBlock Text="Title" /></StackPanel>
```

```xml
<StackPanel>
    <Button Content="Save" />
    <TextBlock Text="Title" />
</StackPanel>
```

`"breakElements": false` only indents element lines.

```xml
<StackPanel><Button Content="Save" />
    <TextBlock Text="Title" /></StackPanel>
```

`"indentElements": false` keeps the indent of existing lines. Lines added by `breakElements` are indented by the element depth.

Elements are not broken into lines in elements that contain text, such as `<Label>Hello<Span /></Label>`. Elements that contain only comments, such as `<Label><!-- empty --></Label>`, are not changed either.

## inlineElements

Elements are not broken into lines in these elements and their descendants, because whitespace between elements is displayed as a space. `<TextBlock><Run Text="Hello" /><Bold>World</Bold></TextBlock>` is not changed. Names without a prefix also match elements with a prefix, so `TextBlock` matches `ui:TextBlock`. Names with a prefix are compared as written.

## maxBlankLines

`1` reduces consecutive blank lines between tags to 1. `0` removes them, and `null` keeps them. Blank lines in text are not changed.

## trimBlankLines

`"nested"` removes blank lines after start tags and before end tags, except next to the tags of the root element. Other blank lines follow `maxBlankLines`.

```xml
<Grid>

    <StackPanel>

        <Button Content="Save" />

        <Button Content="Close" />

    </StackPanel>

</Grid>
```

```xml
<Grid>

    <StackPanel>
        <Button Content="Save" />

        <Button Content="Close" />
    </StackPanel>

</Grid>
```

`"all"` also removes them next to the tags of the root element.

```xml
<Grid>
    <StackPanel>
        <Button Content="Save" />

        <Button Content="Close" />
    </StackPanel>
</Grid>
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

`2` with `"separateCatchAllAttributes": false` puts up to 2 attributes on each line after wrapping.

```xml
<Button Name="Save" Grid.Row="1"
        Margin="4" Content="Save" />
```

`null` does not limit the number. With `"separateCatchAllAttributes": true`, the limit applies only to attributes that share lines by `attributeGroups`.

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

`false` puts only the first attribute on the element line. `"maxAttributesPerLine": 2` with `"fillFirstLine": false` and `"separateCatchAllAttributes": false`:

```xml
<Button Name="Save"
        Grid.Row="1" Margin="4"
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

## maxLineLength

`"separateCatchAllAttributes": false` with `"maxLineLength": 40` starts a new line when a line exceeds 40 characters.

```xml
<Button Name="Save" Grid.Row="1"
        Margin="4" Content="Save" />
```

## wrapLongElements

`"maxLineLength": 40` with `"wrapLongElements": true` also wraps `TextBlock`, which has 2 attributes but is 41 characters long on one line. The closing bracket is not counted.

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

## separateMarkupExtensions

`true` puts attributes whose values are markup extensions on their own lines in wrapped elements. The first attribute stays on the element line when `firstAttributeOnSameLine` is `true`, and values that start with `{}` are not markup extensions. `"separateCatchAllAttributes": false` with `"separateMarkupExtensions": true` formats the following input:

```xml
<Button Name="Save" Grid.Row="1" Command="{Binding SaveCommand}" Margin="4" Content="Save" />
```

```xml
<Button Name="Save" Grid.Row="1"
        Command="{Binding SaveCommand}"
        Margin="4" Content="Save" />
```

## noWrapElements

`[ "Button" ]` puts the attributes of `Button` on one line. Names are compared as written, including the prefix.

```xml
<StackPanel>
    <Button Name="Save" Grid.Row="1" Margin="4" Content="Save" />
    <TextBlock Text="Title" FontSize="20">Hello</TextBlock>
</StackPanel>
```

## rootElementWrap

`"always"` wraps the root element by the rules of wrapped elements, even when it has no more attributes than `maxAttributesOnOneLine`, with `"wrapMode": "none"` and when it is in `noWrapElements`.

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui" xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml">
```

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml">
```

`"never"` puts the attributes of the root element on one line. Other elements are not affected.

## attributeGroups / separateAttributeGroups

`"attributeGroups": [ "Name", "Grid.Row, Margin", "*" ]` starts a new line when the group changes.

```xml
<Button Name="Save"
        Grid.Row="1" Margin="4"
        Content="Save" />
```

`"separateAttributeGroups": false` puts attributes of different groups on the same line. `Content` stays on its own line by `separateCatchAllAttributes`.

```xml
<Button Name="Save" Grid.Row="1" Margin="4"
        Content="Save" />
```

Each item is a comma-separated list of patterns such as `"xmlns, xmlns:*"`. Attributes that match no pattern form the last group.

## separateCatchAllAttributes

`true` puts attributes matched by `*`, `*:*` or `prefix:*`, or by no pattern, on their own lines in wrapped elements. Attributes matched by other patterns, such as `Grid.*`, share lines with their group. Without `attributeGroups`, each attribute is put on its own line.

`false` with `"attributeGroups": [ "Name", "*" ]`:

```xml
<Button Name="Save"
        Grid.Row="1" Margin="4" Content="Save" />
```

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

## firstLineAttributes

`[ "Content" ]` moves `Content` to the front. In wrapped elements, matched attributes are put on the element line even when `firstAttributeOnSameLine` is `false`, and the other attributes start on the next line. With `"separateCatchAllAttributes": false`:

```xml
<Button Content="Save"
        Name="Save" Grid.Row="1" Margin="4" />
```

Matched attributes are moved in the order of the patterns, also in elements that are not wrapped. Each item is one pattern of `attributeGroups`.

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

## collapseEmptyElements

`"empty"` changes elements with no content to empty-element tags.

```xml
<Grid></Grid>
<Grid>
</Grid>
```

```xml
<Grid />
<Grid>
</Grid>
```

`"whitespace"` also changes the second `Grid`, and `"none"` keeps end tags. Avalonia passes whitespace-only content to type converters (`<SolidColorBrush> </SolidColorBrush>` calls `SolidColorBrush.Parse(" ")`), so `"whitespace"` can change the result in Avalonia.

The following elements are not changed:

- Common types created from text, such as `<x:String></x:String>`, `<Thickness></Thickness>` and `<Color></Color>`
- `<x:Arguments></x:Arguments>`
- Elements with `xml:space`, and elements in `xml:space="preserve"`
- Elements that contain comments, CDATA, processing instructions or character references

Custom types and other enumerations are changed. WinUI 3 cannot build types created from text without the end tag, so use `"none"` for them.

## sortGridChildren

`true` sorts the child elements of `Grid` by `Grid.Row`, then `Grid.Column`. Blank lines divide the elements into blocks. Elements are sorted in each block, and the blocks are sorted by their first elements.

```xml
<Grid RowDefinitions="Auto,*,Auto" ColumnDefinitions="*,*">
    <Button Grid.Row="2" Grid.Column="1" />
    <Button Grid.Row="2" />

    <Label Text="Title" />
    <ListView Grid.Row="1" />
</Grid>
```

```xml
<Grid RowDefinitions="Auto,*,Auto" ColumnDefinitions="*,*">
    <Label Text="Title" />
    <ListView Grid.Row="1" />

    <Button Grid.Row="2" />
    <Button Grid.Row="2" Grid.Column="1" />
</Grid>
```

The layout is not changed: elements that overlap, or that affect the sizes of the same rows or columns by `Grid.RowSpan` or `Grid.ColumnSpan`, keep their order. The tab order, the reading order, and in .NET MAUI and Avalonia the front-to-back order of parts outside the cells can change.  
A comment covers the following elements without comments. The first of them is not moved, and the others are sorted only among themselves.  
A `Grid` is not sorted when a row, column or span is not a number (e.g. a binding).

## sortSetters

`true` sorts `Setter` elements by `Property` in the order of `attributeGroups`. With `"attributeGroups": [ "WidthRequest, HeightRequest", "Margin", "*" ]`:

```xml
<Style TargetType="Label">
    <Setter Property="TextColor" Value="Black" />
    <Setter Property="HeightRequest" Value="24" />
    <Setter Property="Margin" Value="4" />
    <Setter Property="WidthRequest" Value="80" />
</Style>
```

```xml
<Style TargetType="Label">
    <Setter Property="WidthRequest" Value="80" />
    <Setter Property="HeightRequest" Value="24" />
    <Setter Property="Margin" Value="4" />
    <Setter Property="TextColor" Value="Black" />
</Style>
```

`firstLineAttributes` is also used, and `sortAttributes` can be `false`.  
Setters matched by the same pattern (e.g. `*`) keep the written order, even when `sortAttributesByName` is `true`.  
Setters whose values are elements (e.g. `Template`) are put last. Setters with different values of `TargetName` are sorted separately, and setters of the same property keep their order.  
A comment on the first setter is regarded as the heading of the setters when another setter has no comment, and the first setter is not moved.

## visualStatesBeforeContent

`true` puts `VisualStateManager.VisualStateGroups` after the property elements and before the content.

```xml
<Grid>
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
    </Grid.RowDefinitions>
    <Label Text="Title" />
    <VisualStateManager.VisualStateGroups>
        <VisualStateGroup x:Name="CommonStates" />
    </VisualStateManager.VisualStateGroups>
</Grid>
```

```xml
<Grid>
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
    </Grid.RowDefinitions>
    <VisualStateManager.VisualStateGroups>
        <VisualStateGroup x:Name="CommonStates" />
    </VisualStateManager.VisualStateGroups>
    <Label Text="Title" />
</Grid>
```

It is not moved when a `Resources` element stands between the content and the visual states, because WPF reads `StaticResource` in the written order.

`sortGridChildren`, `sortSetters` and `visualStatesBeforeContent` move elements together with the comments directly above them and on the same line. Elements do not cross comments that are followed by a blank line. Elements are not moved when the parent contains text or comments that mark a range (`#region`, `#endregion`, `@formatter:`, and `ReSharper disable` and `restore`).

## formatMarkupExtensions

`true` normalizes spaces in markup extensions. Spaces after `{`, before `}`, before `,` and around `=` are removed, and one space is put after the name and after each `,`. Line breaks after `,` are also replaced with a space.

```xml
<StackPanel>
    <Label Text="{Binding  Path = Count , StringFormat='{0:N0} items'}" />
    <Label TextColor="{AppThemeBinding Light={StaticResource  Gray900},
                                       Dark={StaticResource  Gray100}}" />
</StackPanel>
```

```xml
<StackPanel>
    <Label Text="{Binding Path=Count, StringFormat='{0:N0} items'}" />
    <Label TextColor="{AppThemeBinding Light={StaticResource Gray900}, Dark={StaticResource Gray100}}" />
</StackPanel>
```

Quoted values, the inside of unquoted values (`StringFormat={}{0:N2}`) and the order of arguments are not changed. Values that cannot be parsed are not changed, such as MAUI C# expressions (`{= Count * 2}`), values that contain `\` or character references, and names without a prefix that are not built-in markup extensions of WPF, WinUI, .NET MAUI or Avalonia.

## wrapMarkupExtensions / noWrapMarkupExtensions

`"always"` with `"formatMarkupExtensions": true` breaks markup extensions with two or more arguments after each comma in wrapped elements, and aligns the following lines with the first argument. The attribute is put on its own line. `Binding` is not broken because it is in the default `noWrapMarkupExtensions`.

```xml
<Border Background="{local:ThemeColor Light={StaticResource LightBrush}, Dark={StaticResource DarkBrush}}" Padding="{Binding Spacing, Mode=OneWay}" Margin="4" />
```

```xml
<Border Background="{local:ThemeColor Light={StaticResource LightBrush},
                                      Dark={StaticResource DarkBrush}}"
        Padding="{Binding Spacing, Mode=OneWay}"
        Margin="4" />
```

`"long"` breaks them only when the attribute exceeds `maxLineLength` on one line. `"maxLineLength": 80` with `"formatMarkupExtensions": true`, `"wrapMarkupExtensions": "long"` and `"noWrapMarkupExtensions": []` formats the following input:

```xml
<StackPanel>
    <TextBlock Text="{Binding Name, Mode=OneWay}" Margin="4" FontSize="20" />
    <TextBlock Text="{Binding Price, Converter={StaticResource PriceConverter}, ConverterParameter=JPY}" Margin="4" FontSize="20" />
</StackPanel>
```

```xml
<StackPanel>
    <TextBlock Text="{Binding Name, Mode=OneWay}"
               Margin="4"
               FontSize="20" />
    <TextBlock Text="{Binding Price,
                              Converter={StaticResource PriceConverter},
                              ConverterParameter=JPY}"
               Margin="4"
               FontSize="20" />
</StackPanel>
```

Nested markup extensions are broken by the same rules when the parent is broken. `x:Bind`, attributes whose names start with `x:` and values that contain `x:SuppressXamlTrimWarnings` are not broken, nor are attributes put on the element line by two or more `firstLineAttributes`.

## thicknessAttributes

`[ "Margin", "Padding", "*Thickness" ]` removes spaces around commas in comma-separated numbers of the matched attributes. Space-separated values are not changed.

```xml
<Border Margin="0, 4, 0, 4" Padding="4 8" BorderThickness="1 , 2" />
```

```xml
<Border Margin="0,4,0,4"
        Padding="4 8"
        BorderThickness="1,2" />
```

`Value` of `Setter` is changed when `Property` matches, such as `<Setter Property="Margin" Value="0,4" />`. Values with items that are not numbers are not changed. Each item is one pattern of `attributeGroups`.

## commentPadding

`1` puts one space after `<!--` and before `-->` in single-line comments. `null` keeps comments.

```xml
<!--Save-->
<!--   Cancel   -->
<!--<Button Content="Old" />-->
```

```xml
<!-- Save -->
<!-- Cancel -->
<!--<Button Content="Old" />-->
```

Multi-line comments, comments that contain both `<` and `>`, and `#region` or `#endregion` comments are not changed. With `0`, comments that end with `-` are not changed.

## indentComments

`true` moves the other lines of multi-line comments by the same width as `<!--`. `false` moves only `<!--`.

```xml
<StackPanel>
  <!--<Button Content="Old"
              Margin="4" />-->
  <Button Content="Save" />
</StackPanel>
```

```xml
<StackPanel>
    <!--<Button Content="Old"
                Margin="4" />-->
    <Button Content="Save" />
</StackPanel>
```

The other lines are not changed when `<!--` does not move, or when one of them has too little indentation to move left.
