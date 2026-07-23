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
        _toolRegistry.Register(new PingHandler());
        _toolRegistry.Register(new GetSelectionHandler());
        _toolRegistry.Register(new GetDocumentHandler());
        _toolRegistry.Register(new GetNodeHandler());
        _toolRegistry.Register(new GetMetadataHandler());
        _toolRegistry.Register(new GetDesignContextHandler());
        _toolRegistry.Register(new GetStylesHandler());
        _toolRegistry.Register(new GetVariableDefsHandler());
        _toolRegistry.Register(new GetLocalComponentsHandler());
    }

    public void Dispose()
    {
        _relayServer.Dispose();
    }
}
