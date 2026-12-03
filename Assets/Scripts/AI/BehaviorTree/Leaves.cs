using System;

namespace AIPlayground.AI.BehaviorTree
{
    /// <summary>Leaf that evaluates a predicate: Success when true, Failure otherwise.</summary>
    public class Condition : Node
    {
        private readonly Func<bool> _predicate;

        public Condition(string name, Func<bool> predicate) : base(name)
        {
            _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        }

        protected override NodeState OnTick() => _predicate() ? NodeState.Success : NodeState.Failure;
    }

    /// <summary>Leaf built from delegates. Handy for small, scene specific actions.</summary>
    public class ActionNode : Node
    {
        private readonly Func<NodeState> _tick;
        private readonly Action _enter;
        private readonly Action _exit;

        public ActionNode(string name, Func<NodeState> tick, Action enter = null, Action exit = null) : base(name)
        {
            _tick = tick ?? throw new ArgumentNullException(nameof(tick));
            _enter = enter;
            _exit = exit;
        }

        protected override void OnEnter() => _enter?.Invoke();
        protected override NodeState OnTick() => _tick();
        protected override void OnExit() => _exit?.Invoke();
    }

    /// <summary>Waits for a fixed amount of time, then succeeds.</summary>
    public class Wait : Node
    {
        private readonly Func<float> _duration;
        private readonly Func<float> _clock;
        private float _endTime;

        public Wait(string name, float seconds, Func<float> clock) : this(name, () => seconds, clock) { }

        public Wait(string name, Func<float> seconds, Func<float> clock) : base(name)
        {
            _duration = seconds;
            _clock = clock;
        }

        protected override void OnEnter() => _endTime = _clock() + _duration();

        protected override NodeState OnTick() => _clock() >= _endTime ? NodeState.Success : NodeState.Running;
    }
}
