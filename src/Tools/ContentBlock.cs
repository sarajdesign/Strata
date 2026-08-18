namespace Studio.Tools;

public sealed record ContentBlock(
    string Type,
    string? Text = null,
    string? ImageData = null,
    string? MimeType = null);
