using System.Collections;
using System.Linq;
using AIPlayground.Enemy;
using AIPlayground.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AIPlayground.Tests
{
    /// <summary>Loads the real sandbox scene and checks the main AI transitions end to end.</summary>
    public class SandboxSmokeTests
    {
        private PlayerController _player;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox", LoadSceneMode.Single);
            yield return null;
            _player = Object.FindFirstObjectByType<PlayerController>();
        }

        [UnityTest]
        public IEnumerator Enemies_StartOnNavMesh_AndPatrol()
        {
            // Keep the player out of the way.
            Teleport(new Vector3(0f, 0f, -27f));
            yield return new WaitForSeconds(1.5f);

            Assert.That(EnemyAI.Instances.Count, Is.GreaterThanOrEqualTo(4));
            foreach (var enemy in EnemyAI.Instances)
            {
                Assert.IsTrue(enemy.GetComponent<NavMeshAgent>().isOnNavMesh, $"{enemy.name} is not on the NavMesh");
                Assert.AreEqual("Patrol", enemy.Status, $"{enemy.name} should patrol when calm");
            }
        }

        [UnityTest]
        public IEnumerator Enemy_SeesPlayer_EngagesAndThenTakesCoverWhenWounded()
        {
            var enemy = PlacePlayerInSightOfAnEnemy();
            Assert.IsNotNull(enemy, "Could not find a spot where an enemy sees the player");

            yield return new WaitForSeconds(1.5f);
            Assert.That(enemy.Status, Is.EqualTo("Attack").Or.EqualTo("Chase"), "Enemy should engage a visible player");

            enemy.Health.TakeDamage(enemy.Health.Max * 0.75f, _player.gameObject);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual("Take cover", enemy.Status, "Wounded enemy should go for cover");

            // Give it time to reach cover and heal.
            var healed = false;
            for (var t = 0f; t < 12f; t += 0.5f)
            {
                yield return new WaitForSeconds(0.5f);
                if (enemy.Health.Normalized > 0.5f)
                {
                    healed = true;
                    break;
                }
            }

            Assert.IsTrue(healed, $"Enemy should heal in cover (hp {enemy.Health.Current:0}, status {enemy.Status})");
        }

        [UnityTest]
        public IEnumerator Enemy_InvestigatesGunshot()
        {
            Teleport(new Vector3(0f, 0f, -27f));
            yield return new WaitForSeconds(0.5f);

            var enemy = EnemyAI.Instances.OrderBy(e => Vector3.Distance(e.transform.position, _player.transform.position)).First();
            NoiseSystem.Emit(enemy.transform.position + enemy.transform.forward * -6f, 30f, _player.gameObject);
            yield return new WaitForSeconds(0.5f);

            Assert.That(enemy.Status, Is.EqualTo("Investigate").Or.EqualTo("Chase").Or.EqualTo("Attack"));
        }

        private EnemyAI PlacePlayerInSightOfAnEnemy()
        {
            var team = _player.GetComponent<Team>();
            foreach (var enemy in EnemyAI.Instances)
            {
                foreach (var distance in new[] { 8f, 6f, 10f, 5f })
                {
                    var candidate = enemy.transform.position + enemy.transform.forward * distance;
                    if (!NavMesh.SamplePosition(candidate, out var hit, 1f, NavMesh.AllAreas))
                        continue;

                    Teleport(hit.position);
                    Physics.SyncTransforms();
                    if (enemy.Sensor.CanSee(team))
                        return enemy;
                }
            }

            return null;
        }

        private void Teleport(Vector3 position)
        {
            var controller = _player.GetComponent<CharacterController>();
            controller.enabled = false;
            _player.transform.position = position;
            controller.enabled = true;
        }
    }
}
