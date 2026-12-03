using AIPlayground.AI.BehaviorTree;
using NUnit.Framework;

namespace AIPlayground.Tests
{
    public class BehaviorTreeTests
    {
        private static Node Fixed(NodeState state) => new ActionNode(state.ToString(), () => state);

        [Test]
        public void Sequence_FailsOnFirstFailure_AndSkipsTheRest()
        {
            var ranLast = false;
            var sequence = new Sequence("seq",
                Fixed(NodeState.Success),
                Fixed(NodeState.Failure),
                new ActionNode("last", () => { ranLast = true; return NodeState.Success; }));

            Assert.AreEqual(NodeState.Failure, sequence.Tick());
            Assert.IsFalse(ranLast);
        }

        [Test]
        public void Sequence_ResumesFromRunningChild()
        {
            var firstTicks = 0;
            var secondState = NodeState.Running;
            var sequence = new Sequence("seq",
                new ActionNode("first", () => { firstTicks++; return NodeState.Success; }),
                new ActionNode("second", () => secondState));

            Assert.AreEqual(NodeState.Running, sequence.Tick());
            Assert.AreEqual(NodeState.Running, sequence.Tick());
            secondState = NodeState.Success;
            Assert.AreEqual(NodeState.Success, sequence.Tick());
            Assert.AreEqual(1, firstTicks);
        }

        [Test]
        public void Selector_ReturnsFirstNonFailingChild()
        {
            var selector = new Selector("sel", Fixed(NodeState.Failure), Fixed(NodeState.Success), Fixed(NodeState.Running));
            Assert.AreEqual(NodeState.Success, selector.Tick());
        }

        [Test]
        public void Selector_AbortsLowerPriorityRunningChild_WhenHigherPriorityWakesUp()
        {
            var danger = false;
            var patrolExited = false;
            var patrol = new ActionNode("patrol", () => NodeState.Running, exit: () => patrolExited = true);
            var selector = new Selector("sel",
                new Sequence("react", new Condition("danger", () => danger), Fixed(NodeState.Running)),
                patrol);

            selector.Tick();
            Assert.IsTrue(patrol.IsRunning);

            danger = true;
            selector.Tick();
            Assert.IsFalse(patrol.IsRunning);
            Assert.IsTrue(patrolExited);
        }

        [Test]
        public void Inverter_SwapsSuccessAndFailure()
        {
            Assert.AreEqual(NodeState.Failure, new Inverter(Fixed(NodeState.Success)).Tick());
            Assert.AreEqual(NodeState.Success, new Inverter(Fixed(NodeState.Failure)).Tick());
            Assert.AreEqual(NodeState.Running, new Inverter(Fixed(NodeState.Running)).Tick());
        }

        [Test]
        public void Wait_SucceedsAfterDuration()
        {
            var now = 0f;
            var wait = new Wait("wait", 1f, () => now);

            Assert.AreEqual(NodeState.Running, wait.Tick());
            now = 0.5f;
            Assert.AreEqual(NodeState.Running, wait.Tick());
            now = 1f;
            Assert.AreEqual(NodeState.Success, wait.Tick());
        }

        [Test]
        public void Finally_RunsCleanupOnAbort()
        {
            var cleaned = false;
            var node = new Finally(Fixed(NodeState.Running), () => cleaned = true);

            node.Tick();
            node.Abort();

            Assert.IsTrue(cleaned);
        }
    }
}
