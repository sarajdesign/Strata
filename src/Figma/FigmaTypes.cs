using System.Text.Json.Serialization;

namespace Studio.Figma;

public record SerializedFontName
{
    public string Family { get; set; } = string.Empty;
    public string Style { get; set; } = string.Empty;
}

public record SerializedLineHeight
{
    public string Unit { get; set; } = "PIXELS";
    public double Value { get; set; }
}

public record SerializedLetterSpacing
{
    public string Unit { get; set; } = "PIXELS";
    public double Value { get; set; }
}

public record SerializedConstraints
{
    public string Horizontal { get; set; } = "SCALE";
    public string Vertical { get; set; } = "SCALE";
}

public record SerializedAutoLayout
{
    public string? LayoutMode { get; set; }
    public string? PrimaryAxisAlignItems { get; set; }
    public string? CounterAxisAlignItems { get; set; }
    public string? CounterAxisAlignContent { get; set; }
    public double? ItemSpacing { get; set; }
    public double? CounterAxisSpacing { get; set; }
    public double? PaddingLeft { get; set; }
    public double? PaddingRight { get; set; }
    public double? PaddingTop { get; set; }
    public double? PaddingBottom { get; set; }
    public string? LayoutSizingHorizontal { get; set; }
    public string? LayoutSizingVertical { get; set; }
    public double? MinWidth { get; set; }
    public double? MaxWidth { get; set; }
    public double? MinHeight { get; set; }
    public double? MaxHeight { get; set; }
}

public record SerializedPaint
{
    public string Type { get; set; } = "SOLID";
    public bool Visible { get; set; } = true;
    public double? Opacity { get; set; }
    public string? Color { get; set; }
    public IReadOnlyList<SerializedGradientStop>? GradientStops { get; set; }
    public string? GradientTransform { get; set; }
    public string? ScaleMode { get; set; }
    public IReadOnlyList<string>? Filters { get; set; }
    public string? ImageRef { get; set; }
    public double? Rotation { get; set; }
    public SerializedPatternTile? PatternTile { get; set; }
    public string? VariableId { get; set; }
}

public record SerializedGradientStop
{
    public double Position { get; set; }
    public string Color { get; set; } = string.Empty;
}

public record SerializedPatternTile
{
    public double? Scaling { get; set; }
    public double? Rotation { get; set; }
    public string? Transform { get; set; }
}

public record SerializedEffect
{
    public string Type { get; set; } = string.Empty;
    public bool Visible { get; set; } = true;
    public double Radius { get; set; }
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    public string? Color { get; set; }
    public double? Spread { get; set; }
}

public record SerializedLayoutGrid
{
    public string Pattern { get; set; } = "COLUMNS";
    public double? SectionSize { get; set; }
    public double? GutterSize { get; set; }
    public double? Count { get; set; }
    public string? Alignment { get; set; }
    public double? Offset { get; set; }
    public string? Color { get; set; }
}

public record SerializedStyleIds
{
    public string? Fill { get; set; }
    public string? Stroke { get; set; }
    public string? Effect { get; set; }
    public string? Text { get; set; }
    public string? Grid { get; set; }
}

public record SerializedComponentProperty
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? Value { get; set; }
    public string? DefaultValue { get; set; }
    public IReadOnlyList<string>? VariantOptions { get; set; }
    public bool? PreferredValues { get; set; }
}

public record SerializedMainComponent
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ComponentSetId { get; set; }
    public string? ComponentSetName { get; set; }
}

public record SerializedHyperlink
{
    public string Type { get; set; } = "URL";
    public string? Url { get; set; }
    public string? NodeId { get; set; }
}

public record SerializedAnnotation
{
    public string? Description { get; set; }
    public IReadOnlyList<string>? Links { get; set; }
}

public record SerializedTextSegment
{
    public string Characters { get; set; } = string.Empty;
    public double? FontSize { get; set; }
    public SerializedFontName? FontName { get; set; }
    public SerializedLineHeight? LineHeight { get; set; }
    public SerializedLetterSpacing? LetterSpacing { get; set; }
    public string? TextCase { get; set; }
    public string? TextDecoration { get; set; }
    public string? FillColor { get; set; }
    public string? FillStyleId { get; set; }
    public string? TextStyleId { get; set; }
    public IReadOnlyList<string>? BoundVariables { get; set; }
    public string? BindingToken { get; set; }
    public double? Opacity { get; set; }
}

public record SerializedReaction
{
    public string TriggerType { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string? DestinationId { get; set; }
    public string? Navigation { get; set; }
    public string? TransitionType { get; set; }
    public double? TransitionDuration { get; set; }
    public string? TransitionEasing { get; set; }
}

public record SerializedNode
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }

    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double? Rotation { get; set; }
    public double? Opacity { get; set; }

    public IReadOnlyList<SerializedPaint>? Fills { get; set; }
    public IReadOnlyList<SerializedPaint>? Strokes { get; set; }
    public IReadOnlyList<SerializedEffect>? Effects { get; set; }
    public IReadOnlyList<SerializedLayoutGrid>? LayoutGrids { get; set; }

    public double? StrokeWeight { get; set; }
    public string? StrokeAlign { get; set; }
    public string? StrokeCap { get; set; }
    public string? StrokeJoin { get; set; }
    public double? StrokeMiterLimit { get; set; }
    public double? DashPattern { get; set; }
    public IReadOnlyList<double>? StrokeWeights { get; set; }

    public double? CornerRadius { get; set; }
    public IReadOnlyList<double>? CornerRadii { get; set; }

    public SerializedAutoLayout? AutoLayout { get; set; }
    public SerializedConstraints? Constraints { get; set; }
    public string? LayoutElement { get; set; }

    public string? Characters { get; set; }
    public double? FontSize { get; set; }
    public SerializedFontName? FontName { get; set; }
    public SerializedLineHeight? LineHeight { get; set; }
    public SerializedLetterSpacing? LetterSpacing { get; set; }
    public string? TextCase { get; set; }
    public string? TextDecoration { get; set; }
    public string? TextAutoResize { get; set; }
    public double? ParagraphSpacing { get; set; }
    public double? ParagraphIndent { get; set; }
    public IReadOnlyList<SerializedTextSegment>? Segments { get; set; }
    public string? TextTruncation { get; set; }
    public double? MaxLines { get; set; }

    public string? BlendMode { get; set; }
    public bool? IsMask { get; set; }

    public string? ArcData { get; set; }

    public SerializedStyleIds? StyleIds { get; set; }
    public IDictionary<string, string>? BoundVariables { get; set; }

    public IReadOnlyList<SerializedComponentProperty>? ComponentProperties { get; set; }
    public SerializedMainComponent? MainComponent { get; set; }

    public SerializedHyperlink? Hyperlink { get; set; }
    public IReadOnlyList<SerializedAnnotation>? Annotations { get; set; }
    public IReadOnlyList<SerializedReaction>? Reactions { get; set; }

    public IReadOnlyList<SerializedNode>? Children { get; set; }
}

public record SerializedVariableColor
{
    public double R { get; set; }
    public double G { get; set; }
    public double B { get; set; }
    public double A { get; set; } = 1;
    public string Hex { get; set; } = string.Empty;
}

public record SerializedVariableAlias
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public record SerializedVariableValue
{
    public string? Type { get; set; }
    public double? NumericValue { get; set; }
    public string? StringValue { get; set; }
    public bool? BooleanValue { get; set; }
    public SerializedVariableColor? ColorValue { get; set; }
    public SerializedVariableAlias? AliasValue { get; set; }
}

public record SerializedVariable
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CollectionId { get; set; } = string.Empty;
    public string? VariableType { get; set; }
    public IDictionary<string, SerializedVariableValue>? ValuesByMode { get; set; }
    public string? CodeSyntax { get; set; }
    public IReadOnlyList<string>? Scopes { get; set; }
}

public record SerializedVariableCollection
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DefaultModeId { get; set; } = string.Empty;
    public IReadOnlyList<SerializedVariableMode>? Modes { get; set; }
    public IReadOnlyList<SerializedVariable>? Variables { get; set; }
}

public record SerializedVariableMode
{
    public string ModeId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public record SerializedPaintStyle
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public IReadOnlyList<SerializedPaint>? Paints { get; set; }
}

public record SerializedTextStyle
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SerializedFontName? FontName { get; set; }
    public double? FontSize { get; set; }
    public SerializedLineHeight? LineHeight { get; set; }
    public SerializedLetterSpacing? LetterSpacing { get; set; }
    public string? TextCase { get; set; }
    public string? TextDecoration { get; set; }
    public string? ParagraphSpacing { get; set; }
    public string? ParagraphIndent { get; set; }
}

public record SerializedEffectStyle
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public IReadOnlyList<SerializedEffect>? Effects { get; set; }
}

public record SerializedComponentInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ComponentSetId { get; set; }
}

public record SerializedComponentSetInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public record GetSelectionResult
{
    public string PageId { get; set; } = string.Empty;
    public string PageName { get; set; } = string.Empty;
    public IReadOnlyList<SerializedNode> Nodes { get; set; } = Array.Empty<SerializedNode>();
}

public record GetDocumentResult
{
    public string PageId { get; set; } = string.Empty;
    public string PageName { get; set; } = string.Empty;
    public IReadOnlyList<SerializedNode> Children { get; set; } = Array.Empty<SerializedNode>();
}

public record GetNodeResult
{
    public SerializedNode? Node { get; set; }
}

public record GetMetadataResult
{
    public string FileName { get; set; } = string.Empty;
    public string CurrentPage { get; set; } = string.Empty;
    public IReadOnlyList<PageInfo> Pages { get; set; } = Array.Empty<PageInfo>();
}

public record PageInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public record GetStylesResult
{
    public IReadOnlyList<SerializedPaintStyle> Paints { get; set; } = Array.Empty<SerializedPaintStyle>();
    public IReadOnlyList<SerializedTextStyle> Texts { get; set; } = Array.Empty<SerializedTextStyle>();
    public IReadOnlyList<SerializedEffectStyle> Effects { get; set; } = Array.Empty<SerializedEffectStyle>();
}

public record GetVariableDefsResult
{
    public IReadOnlyList<SerializedVariableCollection> Collections { get; set; } = Array.Empty<SerializedVariableCollection>();
    public IReadOnlyList<SerializedVariable> Variables { get; set; } = Array.Empty<SerializedVariable>();
}

public record GetLocalComponentsResult
{
    public IReadOnlyList<SerializedComponentInfo> Components { get; set; } = Array.Empty<SerializedComponentInfo>();
    public IReadOnlyList<SerializedComponentSetInfo> ComponentSets { get; set; } = Array.Empty<SerializedComponentSetInfo>();
}

public record PingResult
{
    public string ServerVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public IReadOnlyList<SessionInfo> Sessions { get; set; } = Array.Empty<SessionInfo>();
}

public record SessionInfo
{
    public string SessionId { get; set; } = string.Empty;
    public bool Active { get; set; }
    public string? FileName { get; set; }
    public string? PageName { get; set; }
}
