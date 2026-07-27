namespace Studio.Figma;

public class FigmaEngine : IDisposable
{
    private readonly FigmaSessionManager _sessionManager;
    private readonly FigmaToolRegistry _toolRegistry;
    private readonly FigmaRelayServer _relayServer;

    public FigmaEngine(int port = FigmaProtocol.DefaultPort)
    {
        _sessionManager = new FigmaSessionManager();
        _toolRegistry = new FigmaToolRegistry();
        _relayServer = new FigmaRelayServer(port, _sessionManager, _toolRegistry);
    }

    public FigmaSessionManager Sessions => _sessionManager;
    public FigmaToolRegistry Tools => _toolRegistry;
    public FigmaRelayServer Relay => _relayServer;
    public bool IsRunning => _relayServer.IsRunning;

    public void Start()
    {
        RegisterDefaultTools();
        _relayServer.Start();
    }

    public void Stop()
    {
        _relayServer.Stop();
    }

    private void RegisterDefaultTools()
    {
        _toolRegistry.Register(new StubHandler("ping", "Check server health, election status, and connected sessions.",
            () => new PingResult { ServerVersion = "0.1.0", Status = "ok", Sessions = [] }));
        _toolRegistry.Register(new StubHandler("get_selection", "Get the current selection in the Figma file.",
            () => new GetSelectionResult()));
        _toolRegistry.Register(new StubHandler("get_document", "Get the full document tree of the current page.",
            () => new GetDocumentResult()));
        _toolRegistry.Register(new StubHandler("get_node", "Get a single node and its subtree by ID.",
            () => new GetNodeResult()));
        _toolRegistry.Register(new StubHandler("get_metadata", "Get file metadata including pages.",
            () => new GetMetadataResult()));
        _toolRegistry.Register(new GetDesignContextHandler());
        _toolRegistry.Register(new StubHandler("get_styles", "Get all local shared styles (paint, text, effect).",
            () => new GetStylesResult()));
        _toolRegistry.Register(new StubHandler("get_variable_defs", "Get all local variables and collections.",
            () => new GetVariableDefsResult()));
        _toolRegistry.Register(new StubHandler("get_local_components", "Get local components and component sets.",
            () => new GetLocalComponentsResult()));
    }

    public void Dispose()
    {
        _relayServer.Dispose();
    }
}
