using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;

namespace Studio.Figma;

public enum DesignContextDetail
{
    Minimal,
    Compact,
    Full
}

public class DesignContextSettings
{
    public const int BailNodeCount = 1500;
    public const int CharBudget = 100_000;
}

public record DesignContextNode
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;

    public double? X { get; set; }
    public double? Y { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }

    public bool? Visible { get; set; }
    public bool? Locked { get; set; }
    public double? Rotation { get; set; }
    public double? Opacity { get; set; }
    public string? BlendMode { get; set; }
    public bool? IsMask { get; set; }

    public string? FillRef { get; set; }
    public string? StrokeRef { get; set; }
    public string? EffectRef { get; set; }
    public string? TextStyleRef { get; set; }
    public string? GridRef { get; set; }
    public IReadOnlyList<SerializedLayoutGrid>? LayoutGrids { get; set; }

    public double? StrokeWeight { get; set; }
    public string? StrokeAlign { get; set; }
    public IReadOnlyList<double>? StrokeWeights { get; set; }

    public double? CornerRadius { get; set; }
    public IReadOnlyList<double>? CornerRadii { get; set; }

    public SerializedAutoLayout? AutoLayout { get; set; }
    public SerializedConstraints? Constraints { get; set; }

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
    public IReadOnlyList<DesignContextTextSegment>? Segments { get; set; }

    public string? MainComponentId { get; set; }
    public string? ComponentSetId { get; set; }
    public IReadOnlyList<SerializedComponentProperty>? ComponentProperties { get; set; }

    public IDictionary<string, string>? BoundVariables { get; set; }

    public bool? Truncated { get; set; }
    public bool? Deduped { get; set; }

    public IReadOnlyList<DesignContextNode>? Children { get; set; }
}

public record DesignContextTextSegment
{
    public string Characters { get; set; } = string.Empty;
    public double? FontSize { get; set; }
    public SerializedFontName? FontName { get; set; }
    public SerializedLineHeight? LineHeight { get; set; }
    public SerializedLetterSpacing? LetterSpacing { get; set; }
    public string? TextCase { get; set; }
    public string? TextDecoration { get; set; }
    public double? Opacity { get; set; }
    public string? FillRef { get; set; }
    public string? TextStyleRef { get; set; }
    public IReadOnlyList<string>? BoundVariableIds { get; set; }
    public string? BindingToken { get; set; }
}

public record ResolvedToken
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Value { get; set; }
    public string? Type { get; set; }
    public string? ResolvedValue { get; set; }
}

public record GlobalVars
{
    public IDictionary<string, object>? Styles { get; set; }
}

public record DesignContextMetrics
{
    public int TotalNodes { get; set; }
    public int DedupedNodeCount { get; set; }
    public int InlineStyleCount { get; set; }
    public int DedupedStyleCount { get; set; }
    public int CharCount { get; set; }
}

public record DesignContextSection
{
    public string Name { get; set; } = string.Empty;
    public string NodeId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public int ChildCount { get; set; }
}

public record DesignContextSectionPlan
{
    public IReadOnlyList<DesignContextSection> Sections { get; set; } = Array.Empty<DesignContextSection>();
    public string? Note { get; set; }
}

public record ProjectTokenMatch
{
    public string TokenName { get; set; } = string.Empty;
    public string? Value { get; set; }
    public double Confidence { get; set; }
}

public record ProjectTokenAnnotation
{
    public string RawValue { get; set; } = string.Empty;
    public IReadOnlyList<ProjectTokenMatch>? Matches { get; set; }
}

public record GetDesignContextResult
{
    public IReadOnlyList<DesignContextNode>? Nodes { get; set; }
    public DesignContextSectionPlan? SectionPlan { get; set; }
    public string? Note { get; set; }
    public GlobalVars? GlobalVars { get; set; }
    public IReadOnlyList<SerializedVariable>? Variables { get; set; }
    public IDictionary<string, ProjectTokenAnnotation>? ProjectTokens { get; set; }
    public DesignContextMetrics? Metrics { get; set; }
}

public static class DesignContextProcessor
{
    public static (GetDesignContextResult Result, GlobalVars Vars) BuildDesignContext(
        IReadOnlyList<SerializedNode> nodes,
        DesignContextDetail detail = DesignContextDetail.Full,
        int maxDepth = -1,
        bool dedupeComponents = true)
    {
        var globalVars = new GlobalVars
        {
            Styles = new Dictionary<string, object>()
        };

        var contextNodes = nodes
            .Select(n => SerializeContextNode(n, detail, maxDepth, 0, dedupeComponents, globalVars, new HashSet<string>()))
            .ToList();

        var metrics = ComputeMetrics(nodes, contextNodes, globalVars);

        var result = new GetDesignContextResult
        {
            Nodes = contextNodes,
            GlobalVars = globalVars,
            Metrics = metrics
        };

        return (result, globalVars);
    }

    private static DesignContextNode SerializeContextNode(
        SerializedNode node,
        DesignContextDetail detail,
        int maxDepth,
        int depth,
        bool dedupeComponents,
        GlobalVars globalVars,
        HashSet<string> seenComponents)
    {
        var ctx = new DesignContextNode
        {
            Id = node.Id,
            Name = node.Name,
            Type = node.Type,
        };

        if (detail == DesignContextDetail.Minimal)
            return ctx;

        ctx.X = node.X;
        ctx.Y = node.Y;
        ctx.Width = node.Width;
        ctx.Height = node.Height;

        if (!node.Visible)
            ctx.Visible = false;

        if (detail == DesignContextDetail.Compact)
            return ctx;

        ctx.Locked = node.Locked;
        ctx.Rotation = node.Rotation;
        ctx.Opacity = node.Opacity;
        ctx.BlendMode = node.BlendMode;
        ctx.IsMask = node.IsMask;

        ctx.StrokeWeight = node.StrokeWeight;
        ctx.StrokeAlign = node.StrokeAlign;
        ctx.StrokeWeights = node.StrokeWeights;
        ctx.CornerRadius = node.CornerRadius;
        ctx.CornerRadii = node.CornerRadii;
        ctx.AutoLayout = node.AutoLayout;
        ctx.Constraints = node.Constraints;
        ctx.LayoutGrids = node.LayoutGrids;

        if (node.Fills is { Count: > 0 })
            ctx.FillRef = DedupePaint(node.Fills, globalVars);
        if (node.Strokes is { Count: > 0 })
            ctx.StrokeRef = DedupePaint(node.Strokes, globalVars);
        if (node.Effects is { Count: > 0 })
            ctx.EffectRef = DedupeEffects(node.Effects, globalVars);
        if (node.StyleIds?.Text is not null)
            ctx.TextStyleRef = node.StyleIds.Text;
        if (node.StyleIds?.Grid is not null && node.LayoutGrids is null)
            ctx.GridRef = node.StyleIds.Grid;

        ctx.Characters = node.Characters;
        ctx.FontSize = node.FontSize;
        ctx.FontName = node.FontName;
        ctx.LineHeight = node.LineHeight;
        ctx.LetterSpacing = node.LetterSpacing;
        ctx.TextCase = node.TextCase;
        ctx.TextDecoration = node.TextDecoration;
        ctx.TextAutoResize = node.TextAutoResize;
        ctx.ParagraphSpacing = node.ParagraphSpacing;
        ctx.ParagraphIndent = node.ParagraphIndent;

        if (node.Segments is { Count: > 0 })
        {
            ctx.Segments = node.Segments.Select(s => new DesignContextTextSegment
            {
                Characters = s.Characters,
                FontSize = s.FontSize,
                FontName = s.FontName,
                LineHeight = s.LineHeight,
                LetterSpacing = s.LetterSpacing,
                TextCase = s.TextCase,
                TextDecoration = s.TextDecoration,
                Opacity = s.Opacity,
                FillRef = s.FillColor is not null ? HashContent(s.FillColor) : null,
                TextStyleRef = s.TextStyleId,
                BoundVariableIds = s.BoundVariables,
                BindingToken = s.BindingToken
            }).ToList();
        }

        bool isDeduped = false;
        if (dedupeComponents && node.MainComponent is not null)
        {
            string componentKey = node.MainComponent.Id;
            if (seenComponents.Contains(componentKey))
            {
                isDeduped = true;
                ctx.MainComponentId = componentKey;
                ctx.ComponentSetId = node.MainComponent.ComponentSetId;
                ctx.ComponentProperties = node.ComponentProperties;
            }
            else
            {
                seenComponents.Add(componentKey);
                ctx.MainComponentId = componentKey;
                ctx.ComponentSetId = node.MainComponent.ComponentSetId;
                ctx.ComponentProperties = node.ComponentProperties;
            }
        }

        ctx.Deduped = isDeduped;
        ctx.BoundVariables = node.BoundVariables;

        if (maxDepth < 0 || depth < maxDepth)
        {
            if (node.Children is { Count: > 0 })
            {
                ctx.Children = node.Children
                    .Select(c => SerializeContextNode(c, detail, maxDepth, depth + 1, dedupeComponents, globalVars, seenComponents))
                    .ToList();
            }
        }
        else if (node.Children is { Count: > 0 })
        {
            ctx.Truncated = true;
        }

        return ctx;
    }

    private static string DedupePaint(IReadOnlyList<SerializedPaint> paints, GlobalVars globalVars)
    {
        var simplified = paints.Select(SimplifyPaint).ToList();
        string hash = HashContent(JsonContent(simplified));
        var key = $"fill_{hash[..8]}";
        globalVars.Styles![key] = simplified;
        return key;
    }

    private static string DedupeEffects(IReadOnlyList<SerializedEffect> effects, GlobalVars globalVars)
    {
        string hash = HashContent(JsonContent(effects));
        var key = $"effect_{hash[..8]}";
        globalVars.Styles![key] = effects;
        return key;
    }

    private static object SimplifyPaint(SerializedPaint paint)
    {
        if (paint.Type == "SOLID" && paint.Color is not null)
        {
            return new { type = "SOLID", color = paint.Color, opacity = paint.Opacity };
        }

        return new
        {
            type = paint.Type,
            color = paint.Color,
            opacity = paint.Opacity,
            gradientStops = paint.GradientStops,
            scaleMode = paint.ScaleMode,
            imageRef = paint.ImageRef,
            rotation = paint.Rotation,
            patternTile = paint.PatternTile
        };
    }

    private static string HashContent(string content)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        var sb = new StringBuilder(64);
        foreach (byte b in bytes)
            sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    private static string JsonContent(object obj)
    {
        return System.Text.Json.JsonSerializer.Serialize(obj);
    }

    private static DesignContextMetrics ComputeMetrics(
        IReadOnlyList<SerializedNode> sourceNodes,
        IReadOnlyList<DesignContextNode> contextNodes,
        GlobalVars globalVars)
    {
        int totalNodes = CountNodes(sourceNodes);
        int dedupedCount = CountDeduped(contextNodes);
        int inlineCount = CountInlineStyles(sourceNodes);
        int stylesCount = globalVars.Styles?.Count ?? 0;
        string json = System.Text.Json.JsonSerializer.Serialize(contextNodes);
        int charCount = json.Length;

        return new DesignContextMetrics
        {
            TotalNodes = totalNodes,
            DedupedNodeCount = dedupedCount,
            InlineStyleCount = inlineCount,
            DedupedStyleCount = stylesCount,
            CharCount = charCount
        };
    }

    private static int CountNodes(IReadOnlyList<SerializedNode> nodes)
    {
        int count = 0;
        foreach (var node in nodes)
        {
            count++;
            if (node.Children is not null)
                count += CountNodes(node.Children);
        }
        return count;
    }

    private static int CountDeduped(IReadOnlyList<DesignContextNode> nodes)
    {
        int count = 0;
        foreach (var node in nodes)
        {
            if (node.Deduped == true) count++;
            if (node.Children is not null)
                count += CountDeduped(node.Children);
        }
        return count;
    }

    private static int CountInlineStyles(IReadOnlyList<SerializedNode> nodes)
    {
        int count = 0;
        foreach (var node in nodes)
        {
            if (node.Fills is { Count: > 0 }) count += node.Fills.Count;
            if (node.Strokes is { Count: > 0 }) count += node.Strokes.Count;
            if (node.Effects is { Count: > 0 }) count += node.Effects.Count;
            if (node.Children is not null)
                count += CountInlineStyles(node.Children);
        }
        return count;
    }
}
