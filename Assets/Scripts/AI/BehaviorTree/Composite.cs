using System.Collections.Generic;

namespace AIPlayground.AI.BehaviorTree
{
    public abstract class Composite : Node
    {
        protected readonly List<Node> Children;

        public IReadOnlyList<Node> ChildNodes => Children;

        protected Composite(string name, params Node[] children) : base(name)
        {
            Children = new List<Node>(children);
        }
    }

    /// <summary>
    /// Runs children in order. Fails on the first failing child, succeeds when all succeed.
    /// Remembers the running child between ticks.
    /// </summary>
    public class Sequence : Composite
    {
        private int _current;

        public Sequence(string name, params Node[] children) : base(name, children) { }

        protected override void OnEnter() => _current = 0;

        protected override NodeState OnTick()
        {
            while (_current < Children.Count)
            {
                var state = Children[_current].Tick();
                if (state != NodeState.Success)
                    return state;
                _current++;
            }

            return NodeState.Success;
        }

        protected override void OnAbort()
        {
            if (_current < Children.Count)
                Children[_current].Abort();
        }
    }

    /// <summary>
    /// Reactive priority selector: re-evaluates children from the first one every tick
    /// and aborts a lower priority running child when a higher priority child takes over.
    /// </summary>
    public class Selector : Composite
    {
        private int _running = -1;

        public Selector(string name, params Node[] children) : base(name, children) { }

        protected override NodeState OnTick()
        {
            for (var i = 0; i < Children.Count; i++)
            {
                var state = Children[i].Tick();
                if (state == NodeState.Failure)
                    continue;

                if (_running != -1 && _running != i)
                    Children[_running].Abort();

                _running = state == NodeState.Running ? i : -1;
                return state;
            }

            _running = -1;
            return NodeState.Failure;
        }

        protected override void OnAbort()
        {
            if (_running != -1)
                Children[_running].Abort();
            _running = -1;
        }
    }
}
