using System;
using AIPlayground.AI.BehaviorTree;
using UnityEngine;
using UnityEngine.AI;

namespace AIPlayground.AI.Navigation
{
    /// <summary>
    /// Moves a <see cref="NavMeshAgent"/> to a (possibly moving) destination.
    /// Running while travelling, Success on arrival, Failure when there is no path.
    /// </summary>
    public class MoveToNode : Node
    {
        private const float RepathInterval = 0.25f;
        private const float RepathDistance = 0.5f;

        private readonly NavMeshAgent _agent;
        private readonly Func<Vector3?> _destination;
        private readonly float _speed;
        private readonly float _stoppingDistance;

        private Vector3 _currentTarget;
        private float _nextRepath;
        private bool _forceRepath;

        public MoveToNode(string name, NavMeshAgent agent, Func<Vector3?> destination, float speed, float stoppingDistance = 0.4f)
            : base(name)
        {
            _agent = agent;
            _destination = destination;
            _speed = speed;
            _stoppingDistance = stoppingDistance;
        }

        protected override void OnEnter()
        {
            _agent.isStopped = false;
            _agent.speed = _speed;
            _agent.stoppingDistance = _stoppingDistance;
            _nextRepath = 0f;
            _forceRepath = true;
        }

        protected override NodeState OnTick()
        {
            var destination = _destination();
            if (!destination.HasValue || !_agent.isOnNavMesh)
                return NodeState.Failure;

            var moved = (_currentTarget - destination.Value).sqrMagnitude > RepathDistance * RepathDistance;
            if (_forceRepath || (Time.time >= _nextRepath && moved) || (!_agent.hasPath && !_agent.pathPending))
            {
                _forceRepath = false;
                _currentTarget = destination.Value;
                _nextRepath = Time.time + RepathInterval;
                if (!_agent.SetDestination(_currentTarget))
                    return NodeState.Failure;
            }

            if (_agent.pathPending)
                return NodeState.Running;

            if (_agent.pathStatus == NavMeshPathStatus.PathInvalid)
                return NodeState.Failure;

            return _agent.remainingDistance <= _stoppingDistance + 0.05f ? NodeState.Success : NodeState.Running;
        }

        protected override void OnAbort()
        {
            if (_agent.isOnNavMesh)
                _agent.ResetPath();
        }
    }
}
