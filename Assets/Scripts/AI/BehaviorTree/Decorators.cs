namespace AIPlayground.AI.BehaviorTree
{
    public abstract class Decorator : Node
    {
        protected readonly Node Child;

        protected Decorator(string name, Node child) : base(name)
        {
            Child = child;
        }

        protected override void OnAbort() => Child.Abort();
    }

    public class Inverter : Decorator
    {
        public Inverter(Node child) : base("Not " + child.Name, child) { }

        protected override NodeState OnTick()
        {
            var state = Child.Tick();
            return state switch
            {
                NodeState.Success => NodeState.Failure,
                NodeState.Failure => NodeState.Success,
                _ => NodeState.Running
            };
        }
    }

    /// <summary>Turns Failure into Success. Useful for optional steps inside a sequence.</summary>
    public class AlwaysSucceed : Decorator
    {
        public AlwaysSucceed(Node child) : base(child.Name + "?", child) { }

        protected override NodeState OnTick()
        {
            var state = Child.Tick();
            return state == NodeState.Running ? NodeState.Running : NodeState.Success;
        }
    }

    /// <summary>Repeats its child forever (until aborted). Never returns Success.</summary>
    public class Repeat : Decorator
    {
        public Repeat(Node child) : base("Repeat " + child.Name, child) { }

        protected override NodeState OnTick()
        {
            var state = Child.Tick();
            return state == NodeState.Failure ? NodeState.Failure : NodeState.Running;
        }
    }
}

namespace AIPlayground.AI.BehaviorTree
{
    /// <summary>Runs a cleanup callback whenever the child stops: on completion or on abort.</summary>
    public class Finally : Decorator
    {
        private readonly System.Action _onExit;

        public Finally(Node child, System.Action onExit) : base(child.Name, child)
        {
            _onExit = onExit;
        }

        protected override NodeState OnTick() => Child.Tick();

        protected override void OnExit() => _onExit?.Invoke();
    }
}
