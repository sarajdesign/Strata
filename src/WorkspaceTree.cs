using Studio.Indexer;

namespace Studio;

public static class WorkspaceTree
{
    public static string GetTree(int maxDepth = 4) =>
        WorkspaceIndex.Instance.GetWorkspaceTree(maxDepth);
}
