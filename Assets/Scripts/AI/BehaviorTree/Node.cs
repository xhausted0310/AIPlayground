namespace AIPlayground.AI.BehaviorTree
{
    public enum NodeState
    {
        Running,
        Success,
        Failure
    }

    /// <summary>
    /// Base node of the behavior tree. Handles enter/exit lifecycle so concrete
    /// nodes only implement <see cref="OnTick"/> and optional hooks.
    /// </summary>
    public abstract class Node
    {
        public string Name { get; }
        public NodeState LastState { get; private set; } = NodeState.Failure;
        public bool IsRunning { get; private set; }

        protected Node(string name)
        {
            Name = string.IsNullOrEmpty(name) ? GetType().Name : name;
        }

        public NodeState Tick()
        {
            if (!IsRunning)
            {
                IsRunning = true;
                OnEnter();
            }

            LastState = OnTick();

            if (LastState != NodeState.Running)
            {
                IsRunning = false;
                OnExit();
            }

            return LastState;
        }

        /// <summary>Interrupts a running node (e.g. a higher priority branch took over).</summary>
        public void Abort()
        {
            if (!IsRunning)
                return;

            OnAbort();
            IsRunning = false;
            LastState = NodeState.Failure;
            OnExit();
        }

        protected virtual void OnEnter() { }
        protected abstract NodeState OnTick();
        protected virtual void OnExit() { }
        protected virtual void OnAbort() { }
    }
}
