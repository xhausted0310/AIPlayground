using AIPlayground.AI.BehaviorTree;
using AIPlayground.AI.Utility;
using NUnit.Framework;

namespace AIPlayground.Tests
{
    public class UtilityAITests
    {
        [Test]
        public void Curves_MapInputAsExpected()
        {
            Assert.AreEqual(0.25f, ResponseCurves.Quadratic(0.5f), 1e-4f);
            Assert.AreEqual(0.5f, ResponseCurves.Logistic(0.5f)(0.5f), 1e-4f);
            Assert.Greater(ResponseCurves.Logistic(0.5f)(0.9f), 0.95f);
            Assert.Less(ResponseCurves.InverseLogistic(0.5f)(0.9f), 0.05f);
            Assert.AreEqual(0.5f, ResponseCurves.Range(ResponseCurves.Linear, 0.5f, 1f)(0f), 1e-4f);
        }

        [Test]
        public void Consideration_ClampsInput()
        {
            var consideration = new Consideration("c", () => 5f);
            Assert.AreEqual(1f, consideration.Evaluate(), 1e-4f);
        }

        [Test]
        public void Action_ZeroConsiderationVetoesAction()
        {
            var action = new UtilityAction("a")
                .With(new Consideration("one", () => 1f))
                .With(new Consideration("zero", () => 0f));

            Assert.AreEqual(0f, action.Score(), 1e-4f);
        }

        [Test]
        public void Action_CompensationKeepsManyFactorsFair()
        {
            var two = new UtilityAction("two")
                .With(new Consideration("a", () => 0.8f))
                .With(new Consideration("b", () => 0.8f));

            // Raw product would be 0.64; compensation pushes it back towards the average.
            Assert.Greater(two.Score(), 0.64f);
            Assert.LessOrEqual(two.Score(), 0.8f);
        }

        [Test]
        public void Reasoner_PicksHighestScore_WithInertiaForCurrent()
        {
            var a = 0.5f;
            var b = 0.55f;
            var reasoner = new UtilityReasoner { Inertia = 0.1f }
                .Add(new UtilityAction("A").With(new Consideration("a", () => a)))
                .Add(new UtilityAction("B").With(new Consideration("b", () => b)));

            Assert.AreEqual(1, reasoner.SelectBest(-1));
            // A is current: 0.5 + 0.1 inertia beats 0.55.
            Assert.AreEqual(0, reasoner.SelectBest(0));
        }

        [Test]
        public void UtilitySelector_SwitchesBranch_AndAbortsPrevious()
        {
            var alarm = 0f;
            var patrolAborted = false;
            var patrol = new ActionNode("patrol", () => NodeState.Running, exit: () => patrolAborted = true);
            var attack = new ActionNode("attack", () => NodeState.Running);

            var selector = new UtilitySelector("brain")
                .Add(new UtilityAction("Patrol", 0.4f), patrol)
                .Add(new UtilityAction("Attack").With(new Consideration("alarm", () => alarm)), attack);

            selector.Tick();
            Assert.AreEqual("Patrol", selector.CurrentAction.Name);

            alarm = 1f;
            selector.Tick();
            Assert.AreEqual("Attack", selector.CurrentAction.Name);
            Assert.IsTrue(patrolAborted);
            Assert.IsTrue(attack.IsRunning);
        }
    }
}
