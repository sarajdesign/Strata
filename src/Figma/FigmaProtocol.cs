using System.Text.Json;
using System.Text.Json.Serialization;

namespace Studio.Figma;

public static class FigmaProtocol
{
    public const string ProtocolVersion = "0.1.0";
    public const int DefaultPort = 3055;
}

public enum MessageKind
{
    Request = 0,
    Response = 1,
    Error = 2,
    Event = 3
}

public class MessageKindConverter : JsonConverter<MessageKind>
{
    private static readonly Dictionary<MessageKind, string> KindToString = new()
    {
        { MessageKind.Request, "req" },
        { MessageKind.Response, "res" },
        { MessageKind.Error, "err" },
        { MessageKind.Event, "evt" }
    };

    private static readonly Dictionary<string, MessageKind> StringToKind = KindToString
        .ToDictionary(kv => kv.Value, kv => kv.Key);

    public override MessageKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var str = reader.GetString();
        return str is not null && StringToKind.TryGetValue(str, out var kind) ? kind : MessageKind.Request;
    }

    public override void Write(Utf8JsonWriter writer, MessageKind value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(KindToString.GetValueOrDefault(value, "req"));
    }
}

public class Envelope
{
    [JsonPropertyName("v")]
    public string Version { get; set; } = FigmaProtocol.ProtocolVersion;

    [JsonPropertyName("id")]
    public string Id { get; set; } = NewId();

    [JsonPropertyName("ts")]
    public long Timestamp { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    [JsonPropertyName("sessionId")]
    public string SessionId { get; set; } = string.Empty;

    [JsonPropertyName("kind")]
    [JsonConverter(typeof(MessageKindConverter))]
    public MessageKind Kind { get; set; }

    [JsonPropertyName("method")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Method { get; set; }

    [JsonPropertyName("params")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Params { get; set; }

    [JsonPropertyName("result")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Result { get; set; }

    [JsonPropertyName("error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EnvelopeError? Error { get; set; }

    public static Envelope CreateRequest(string method, object? paramsObj, string sessionId)
    {
        return new Envelope
        {
            Kind = MessageKind.Request,
            Method = method,
            Params = SerializeToElement(paramsObj),
            SessionId = sessionId
        };
    }

    public static Envelope CreateResponse(string id, object? result, string sessionId)
    {
        return new Envelope
        {
            Id = id,
            Kind = MessageKind.Response,
            Result = SerializeToElement(result),
            SessionId = sessionId
        };
    }

    public static Envelope CreateError(string id, string code, string message, string sessionId, object? data = null)
    {
        return new Envelope
        {
            Id = id,
            Kind = MessageKind.Error,
            Error = new EnvelopeError { Code = code, Message = message, Data = SerializeToElement(data) },
            SessionId = sessionId
        };
    }

    public static Envelope CreateEvent(string method, object? paramsObj, string sessionId)
    {
        return new Envelope
        {
            Kind = MessageKind.Event,
            Method = method,
            Params = SerializeToElement(paramsObj),
            SessionId = sessionId
        };
    }

    public static string NewId()
    {
        return Guid.NewGuid().ToString("N");
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    public static Envelope? FromJson(string json)
    {
        return JsonSerializer.Deserialize<Envelope>(json, JsonOptions);
    }

    private static JsonElement? SerializeToElement(object? obj)
    {
        if (obj is null) return null;
        return JsonSerializer.SerializeToElement(obj, JsonOptions);
    }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    public T? ParamsAs<T>() where T : class
    {
        if (Params is null) return null;
        return JsonSerializer.Deserialize<T>(Params.Value.GetRawText(), JsonOptions);
    }

    public T? ResultAs<T>() where T : class
    {
        if (Result is null) return null;
        return JsonSerializer.Deserialize<T>(Result.Value.GetRawText(), JsonOptions);
    }
}

public class EnvelopeError
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("data")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Data { get; set; }
}

public static class ErrorCodes
{
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string MethodNotFound = "METHOD_NOT_FOUND";
    public const string InvalidParams = "INVALID_PARAMS";
    public const string InternalError = "INTERNAL_ERROR";
    public const string Timeout = "TIMEOUT";
    public const string PluginDisconnected = "PLUGIN_DISCONNECTED";
    public const string SessionUnknown = "SESSION_UNKNOWN";
    public const string ProtocolMismatch = "PROTOCOL_MISMATCH";
}

public static class SystemMethods
{
    public const string Hello = "$hello";
    public const string Ping = "$ping";
    public const string Activity = "$activity";
}

public class HelloParams
{
    public string ClientType { get; set; } = "plugin";
    public string ClientVersion { get; set; } = string.Empty;
    public string ProtocolVersion { get; set; } = FigmaProtocol.ProtocolVersion;
}

public class HelloResult
{
    public string ServerVersion { get; set; } = string.Empty;
    public string ProtocolVersion { get; set; } = FigmaProtocol.ProtocolVersion;
    public bool SessionResumed { get; set; }
}

public class ActivityParams
{
    public string FileName { get; set; } = string.Empty;
    public string PageId { get; set; } = string.Empty;
    public string PageName { get; set; } = string.Empty;
}
