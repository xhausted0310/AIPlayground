using System.Collections.Generic;
using AIPlayground.AI.Utility;

namespace AIPlayground.AI.BehaviorTree
{
    /// <summary>
    /// Composite that bridges Utility AI and the behavior tree: every tick it scores the
    /// options and runs the subtree of the winner, aborting the previous one on a switch.
    /// </summary>
    public class UtilitySelector : Node
    {
        public UtilityReasoner Reasoner { get; } = new();
        public UtilityAction CurrentAction => _current >= 0 ? Reasoner.Actions[_current] : null;
        public Node CurrentBranch => _current >= 0 ? _branches[_current] : null;

        /// <summary>Last chosen action, kept after its branch finishes (for debugging/UI).</summary>
        public UtilityAction LastAction { get; private set; }

        private readonly List<Node> _branches = new();
        private int _current = -1;

        public UtilitySelector(string name, float inertia = 0.1f) : base(name)
        {
            Reasoner.Inertia = inertia;
        }

        public UtilitySelector Add(UtilityAction action, Node branch)
        {
            Reasoner.Add(action);
            _branches.Add(branch);
            return this;
        }

        protected override NodeState OnTick()
        {
            var best = Reasoner.SelectBest(_current);

            if (best != _current)
            {
                if (_current >= 0)
                    _branches[_current].Abort();
                _current = best;
            }

            if (_current < 0)
                return NodeState.Failure;

            LastAction = Reasoner.Actions[_current];

            var state = _branches[_current].Tick();

            // A finished branch gives up its inertia so the next tick is a fresh decision.
            if (state != NodeState.Running)
                _current = -1;

            return NodeState.Running;
        }

        protected override void OnAbort()
        {
            if (_current >= 0)
                _branches[_current].Abort();
            _current = -1;
        }
    }
}
