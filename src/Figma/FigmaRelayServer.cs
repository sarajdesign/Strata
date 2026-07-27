using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;

namespace Studio.Figma;

public class FigmaRelayServer : IDisposable
{
    private readonly int _port;
    private readonly FigmaSessionManager _sessionManager;
    private readonly FigmaToolRegistry _toolRegistry;
    private HttpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _listenTask;
    private bool _running;

    private readonly ConcurrentDictionary<string, WebSocket> _connections = new();
    private readonly ConcurrentDictionary<string, Task> _receiveLoops = new();

    public FigmaRelayServer(int port, FigmaSessionManager sessionManager, FigmaToolRegistry toolRegistry)
    {
        _port = port;
        _sessionManager = sessionManager;
        _toolRegistry = toolRegistry;
    }

    public int Port => _port;
    public bool IsRunning => _running;

    public void Start()
    {
        if (_running) return;

        _cts = new CancellationTokenSource();
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
        _listener.Start();
        _running = true;

        _listenTask = Task.Run(() => AcceptLoop(_cts.Token));
    }

    public void Stop()
    {
        _running = false;
        _cts?.Cancel();

        foreach (var kvp in _connections)
        {
            try
            {
                if (kvp.Value.State == WebSocketState.Open)
                    kvp.Value.CloseAsync(WebSocketCloseStatus.NormalClosure, "Server shutting down", CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"  [Relay Stop] WebSocket close error: {ex.Message}");
            }
        }

        _connections.Clear();
        if (_listener is not null)
        {
            try { _listener.Stop(); } catch (ObjectDisposedException) { }
            try { _listener.Close(); } catch (ObjectDisposedException) { }
            _listener = null;
        }
    }

    private async Task AcceptLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var context = await _listener!.GetContextAsync().WaitAsync(ct);

                if (!context.Request.IsWebSocketRequest)
                {
                    context.Response.StatusCode = 400;
                    context.Response.Close();
                    continue;
                }

                _ = Task.Run(() => HandleConnection(context), ct);
            }
            catch (OperationCanceledException) { break; }
            catch (HttpListenerException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (Exception ex)
            {
                Console.WriteLine($"Relay accept error: {ex.Message}");
            }
        }
    }

    private async Task HandleConnection(HttpListenerContext context)
    {
        WebSocket? ws = null;
        try
        {
            var wsContext = await context.AcceptWebSocketAsync(null);
            ws = wsContext.WebSocket;

            string tempId = Envelope.NewId();
            _connections[tempId] = ws;

            await ReceiveLoop(tempId, ws, _cts!.Token);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Relay connection error: {ex.Message}");
        }
        finally
        {
            if (ws is not null)
            {
                string? sessionId = _connections.FirstOrDefault(kvp => kvp.Value == ws).Key;
                if (sessionId is not null)
                {
                    _connections.TryRemove(sessionId, out _);
                    _sessionManager.DisconnectSession(sessionId);
                }

                if (ws.State == WebSocketState.Open || ws.State == WebSocketState.CloseReceived)
                {
                    try
                    {
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Session ended", CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"  [Relay HandleConnection] WebSocket close error: {ex.Message}");
                    }
                }
                ws.Dispose();
            }
        }
    }

    private async Task ReceiveLoop(string sessionId, WebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[1024 * 64];

        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            try
            {
                var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    _sessionManager.DisconnectSession(sessionId);
                    break;
                }

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    int length = result.Count;
                    if (!result.EndOfMessage)
                    {
                        var ms = new MemoryStream();
                        ms.Write(buffer, 0, length);
                        while (!result.EndOfMessage)
                        {
                            result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                            ms.Write(buffer, 0, result.Count);
                        }
                        length = (int)ms.Length;
                        var fullMsg = Encoding.UTF8.GetString(ms.GetBuffer(), 0, length);
                        await ProcessMessage(sessionId, ws, fullMsg, ct);
                    }
                    else
                    {
                        var message = Encoding.UTF8.GetString(buffer, 0, length);
                        await ProcessMessage(sessionId, ws, message, ct);
                    }
                }
            }
            catch (WebSocketException)
            {
                _sessionManager.DisconnectSession(sessionId);
                break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ProcessMessage(string connectionId, WebSocket ws, string message, CancellationToken ct)
    {
        var envelope = Envelope.FromJson(message);
        if (envelope is null)
        {
            var error = Envelope.CreateError(string.Empty, ErrorCodes.InvalidRequest, "Invalid JSON", connectionId);
            await SendMessage(ws, error.ToJson(), ct);
            return;
        }

        string resolvedSessionId = !string.IsNullOrEmpty(envelope.SessionId)
            ? envelope.SessionId
            : connectionId;

        switch (envelope.Kind)
        {
            case MessageKind.Request:
                await HandleRequest(connectionId, resolvedSessionId, ws, envelope, ct);
                break;

            case MessageKind.Response:
                _toolRegistry.HandleResponse(envelope);
                break;

            case MessageKind.Error:
                _toolRegistry.HandleResponse(envelope);
                break;

            case MessageKind.Event:
                await HandleEvent(envelope);
                break;
        }
    }

    private async Task HandleRequest(string connectionId, string sessionId, WebSocket ws, Envelope envelope, CancellationToken ct)
    {
        string method = envelope.Method ?? string.Empty;

        if (method == SystemMethods.Hello)
        {
            string pluginSessionId = envelope.SessionId;
            if (string.IsNullOrEmpty(pluginSessionId))
                pluginSessionId = Envelope.NewId();

            _connections.TryRemove(connectionId, out _);
            _connections[pluginSessionId] = ws;

            var existing = _sessionManager.GetSession(pluginSessionId);
            if (existing is null)
                _sessionManager.CreateSession(pluginSessionId, null);

            var result = new HelloResult
            {
                ServerVersion = "0.1.0",
                ProtocolVersion = FigmaProtocol.ProtocolVersion,
                SessionResumed = existing is not null
            };
            var response = Envelope.CreateResponse(envelope.Id, result, pluginSessionId);
            response.Method = "$hello";
            await SendMessage(ws, response.ToJson(), ct);
            return;
        }

        if (method == SystemMethods.Ping)
        {
            var pong = new { ok = true };
            var response = Envelope.CreateResponse(envelope.Id, pong, sessionId);
            response.Method = "$ping";
            await SendMessage(ws, response.ToJson(), ct);
            return;
        }

        var toolResult = await _toolRegistry.Dispatch(sessionId, method, envelope.Params);
        var toolResponse = toolResult.IsError
            ? Envelope.CreateError(envelope.Id, toolResult.ErrorCode!, toolResult.ErrorMessage!, sessionId, toolResult.ErrorData)
            : Envelope.CreateResponse(envelope.Id, toolResult.Data, sessionId);
        await SendMessage(ws, toolResponse.ToJson(), ct);
    }

    private Task HandleEvent(Envelope envelope)
    {
        if (envelope.Method == SystemMethods.Activity)
        {
            var activity = envelope.ParamsAs<ActivityParams>();
            if (activity is not null)
            {
                _sessionManager.RecordActivity(envelope.SessionId, activity.FileName, activity.PageId, activity.PageName);
            }
        }

        return Task.CompletedTask;
    }

    private static async Task SendMessage(WebSocket ws, string json, CancellationToken ct)
    {
        if (ws.State != WebSocketState.Open) return;

        var bytes = Encoding.UTF8.GetBytes(json);
        await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
    }

    public async Task<bool> SendRequestToPlugin(Envelope request, CancellationToken ct)
    {
        string sessionId = request.SessionId;

        if (!string.IsNullOrEmpty(sessionId) && _connections.TryGetValue(sessionId, out var ws))
        {
            if (ws.State == WebSocketState.Open)
            {
                string json = request.ToJson();
                await SendMessage(ws, json, ct);
                return true;
            }
        }

        var activeId = _sessionManager.GetActiveSessionId();
        if (activeId is not null && _connections.TryGetValue(activeId, out var activeWs))
        {
            request.SessionId = activeId;
            string json = request.ToJson();
            await SendMessage(activeWs, json, ct);
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}
