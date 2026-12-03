namespace AIPlayground.AI.BehaviorTree
{
    /// <summary>Thin wrapper around the root node; restarts the tree when the root completes.</summary>
    public class BehaviorTree
    {
        public Node Root { get; }

        public BehaviorTree(Node root)
        {
            Root = root;
        }

        public NodeState Tick() => Root.Tick();

        public void Stop() => Root.Abort();
    }
}
