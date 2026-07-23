using System.Collections.Concurrent;
using System.Text.Json;

namespace Studio.Figma;

public class ToolResult
{
    public bool IsError { get; set; }
    public object? Data { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public object? ErrorData { get; set; }

    public static ToolResult Ok(object? data) => new() { Data = data };
    public static ToolResult Error(string code, string message, object? data = null) =>
        new() { IsError = true, ErrorCode = code, ErrorMessage = message, ErrorData = data };
}

public interface IFigmaToolHandler
{
    string Name { get; }
    string Description { get; }
    bool Destructive { get; }
    Task<ToolResult> Execute(JsonElement? args, string sessionId);
}

public class FigmaToolRegistry
{
    private readonly Dictionary<string, IFigmaToolHandler> _handlers = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<Envelope>> _pendingResponses = new();

    public void Register(IFigmaToolHandler handler)
    {
        _handlers[handler.Name] = handler;
    }

    public IReadOnlyList<IFigmaToolHandler> GetAllHandlers() => _handlers.Values.ToList();

    public IFigmaToolHandler? GetHandler(string name) =>
        _handlers.GetValueOrDefault(name);

    public async Task<ToolResult> Dispatch(string sessionId, string method, JsonElement? args)
    {
        if (!_handlers.TryGetValue(method, out var handler))
        {
            return ToolResult.Error(ErrorCodes.MethodNotFound, $"Unknown tool '{method}'.");
        }

        try
        {
            return await handler.Execute(args, sessionId);
        }
        catch (Exception ex)
        {
            return ToolResult.Error(ErrorCodes.InternalError, ex.Message);
        }
    }

    public void HandleResponse(Envelope envelope)
    {
        if (_pendingResponses.TryRemove(envelope.Id, out var tcs))
        {
            if (envelope.Kind == MessageKind.Error)
            {
                tcs.TrySetResult(envelope);
            }
            else
            {
                tcs.TrySetResult(envelope);
            }
        }
    }

    public async Task<Envelope> SendToPluginAndWait(FigmaRelayServer relay, Envelope request, TimeSpan timeout)
    {
        var tcs = new TaskCompletionSource<Envelope>();
        _pendingResponses[request.Id] = tcs;

        bool sent = await relay.SendRequestToPlugin(request, CancellationToken.None);
        if (!sent)
        {
            _pendingResponses.TryRemove(request.Id, out _);
            return Envelope.CreateError(request.Id, ErrorCodes.PluginDisconnected,
                "No connected plugin session to send request to.", request.SessionId);
        }

        using var cts = new CancellationTokenSource(timeout);
        using var registration = cts.Token.Register(() =>
        {
            if (_pendingResponses.TryRemove(request.Id, out var pending))
                pending.TrySetResult(Envelope.CreateError(request.Id, ErrorCodes.Timeout,
                    "Request timed out.", request.SessionId));
        });

        return await tcs.Task;
    }
}
