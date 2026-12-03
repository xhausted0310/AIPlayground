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

        [UnityTest]
        public IEnumerator Enemy_AnimatesWalkDeathAndRise()
        {
            Teleport(new Vector3(0f, 0f, -27f));
            yield return new WaitForSeconds(1.5f);

            var enemy = EnemyAI.Instances.First();
            var animator = enemy.GetComponent<EnemyAnimator>();
            Assert.IsNotNull(animator, "Enemy has no EnemyAnimator");
            Assert.IsNotNull(animator.Animator.runtimeAnimatorController, "Animator has no controller");
            Assert.AreEqual(EnemyAnimator.Locomotion, animator.CurrentState);

            // The enemy may be pausing at a waypoint: wait for it to start walking.
            var walking = false;
            for (var t = 0f; t < 5f && !walking; t += 0.1f)
            {
                yield return new WaitForSeconds(0.1f);
                walking = animator.Animator.GetFloat(EnemyAnimator.SpeedParameter) > 1f;
            }

            Assert.IsTrue(walking, "Patrolling enemy should drive the walk blend");

            enemy.Health.TakeDamage(enemy.Health.Max, _player.gameObject);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual("Dead", enemy.Status);
            Assert.AreEqual(EnemyAnimator.Death, animator.CurrentState);

            yield return new WaitUntil(() => enemy.IsRising);
            yield return null;
            Assert.AreEqual(EnemyAnimator.Rise, animator.CurrentState);
            Assert.IsFalse(enemy.GetComponent<Collider>().enabled, "Collider stays off while rising");

            yield return new WaitUntil(() => !enemy.IsRising);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual("Patrol", enemy.Status);
            Assert.AreEqual(EnemyAnimator.Locomotion, animator.CurrentState);
            Assert.IsTrue(enemy.GetComponent<Collider>().enabled);
        }

        [UnityTest]
        public IEnumerator Player_LegsFollowMovement_UpperBodyAimsWhenShooting()
        {
            foreach (var enemy in EnemyAI.Instances.ToArray())
                enemy.gameObject.SetActive(false);

            var animator = _player.GetComponent<PlayerAnimator>();
            Assert.IsNotNull(animator, "Player has no PlayerAnimator");
            var controller = _player.GetComponent<CharacterController>();
            var weapon = _player.GetComponent<Weapon>();

            // Input is not available in batch mode: drive the character directly.
            _player.enabled = false;
            yield return null;

            for (var t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                controller.Move(_player.transform.right * 6f * Time.deltaTime);
                weapon.TryFire(_player.transform.position + _player.transform.forward * 10f + Vector3.up * 1.3f);
                yield return null;
            }

            Assert.AreEqual(PlayerAnimator.Locomotion, animator.BaseState);
            Assert.Greater(animator.Animator.GetFloat(PlayerAnimator.MoveXParameter), 4f, "Strafing right should drive MoveX");
            Assert.Less(Mathf.Abs(animator.Animator.GetFloat(PlayerAnimator.MoveZParameter)), 1f);
            Assert.Greater(animator.UpperBodyWeight, 0.9f, "Upper body layer should be active while shooting");

            _player.Health.TakeDamage(_player.Health.Max, null);
            yield return null;
            Assert.AreEqual(PlayerAnimator.Death, animator.BaseState);
            Assert.AreEqual(0f, animator.UpperBodyWeight, 1e-3f);
        }

        [UnityTest]
        public IEnumerator Sounds_FootstepsFollowMovement_ShotsPlayOnFire()
        {
            Teleport(new Vector3(0f, 0f, -27f));
            var playerSteps = _player.GetComponent<Footsteps>();
            var weaponAudio = _player.GetComponent<WeaponAudio>();
            Assert.IsNotNull(playerSteps, "Player has no Footsteps");
            Assert.IsNotNull(weaponAudio, "Player has no WeaponAudio");
            Assert.IsNotNull(Object.FindFirstObjectByType<AudioListener>(), "Scene has no AudioListener");

            _player.enabled = false;
            yield return null;

            // Standing still: no steps.
            var before = playerSteps.StepCount;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(before, playerSteps.StepCount, "Standing player should not make steps");

            // Running for a second at 6 m/s with ~1.75 m strides: about three or four steps.
            var controller = _player.GetComponent<CharacterController>();
            for (var t = 0f; t < 1f; t += Time.deltaTime)
            {
                controller.Move(Vector3.right * 6f * Time.deltaTime);
                yield return null;
            }

            var steps = playerSteps.StepCount - before;
            Assert.That(steps, Is.InRange(2, 5), $"Unexpected step count for a 6 m run: {steps}");

            var weapon = _player.GetComponent<Weapon>();
            Assert.IsTrue(weapon.TryFire(_player.transform.position + _player.transform.forward * 10f));
            Assert.AreEqual(1, weaponAudio.ShotsPlayed);
            Assert.IsNotNull(weaponAudio.LastClip, "Shot sound clip is missing");

            // Patrolling enemies step too.
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(EnemyAI.Instances.Any(e => e.GetComponent<Footsteps>().StepCount > 0), "Patrolling enemies should make steps");
        }

        [UnityTest]
        public IEnumerator Sounds_HitsDependOnTarget_ReloadPlaysStartAndEnd()
        {
            var enemy = PlacePlayerInSightOfAnEnemy();
            Assert.IsNotNull(enemy, "Could not find a spot where an enemy sees the player");
            _player.enabled = false;
            enemy.enabled = false;
            yield return null;

            var weapon = _player.Weapon;
            var audio = _player.GetComponent<WeaponAudio>();

            // Into the enemy's chest: a body hit.
            Assert.IsTrue(weapon.TryFire(enemy.transform.position + Vector3.up * 1.2f));
            Assert.AreEqual(1, audio.ImpactsPlayed);
            StringAssert.StartsWith("Hit_Body", audio.LastClip.name);

            // Into the floor in front of the player: a surface hit.
            yield return new WaitForSeconds(0.3f);
            var awayFromEnemy = (_player.transform.position - enemy.transform.position).normalized;
            Assert.IsTrue(weapon.TryFire(_player.transform.position + awayFromEnemy * 2f));
            Assert.AreEqual(2, audio.ImpactsPlayed);
            StringAssert.StartsWith("Hit_Surface", audio.LastClip.name);

            // Reload: cranking at the start, the latch when the magazine is full again.
            weapon.StartReload();
            Assert.AreEqual(1, audio.ReloadSoundsPlayed);
            Assert.AreEqual("Reload_Start", audio.LastClip.name);
            yield return new WaitForSeconds(weapon.ReloadTime + 0.2f);
            Assert.AreEqual(2, audio.ReloadSoundsPlayed);
            Assert.AreEqual("Reload_End", audio.LastClip.name);
            Assert.AreEqual(weapon.MagazineSize, weapon.Ammo);
        }

        [UnityTest]
        public IEnumerator Sounds_HurtIsThrottled_DeathPlaysOnce()
        {
            Teleport(new Vector3(0f, 0f, -27f));
            yield return null;

            foreach (var target in new[] { _player.Health }.Concat(EnemyAI.Instances.Take(1).Select(e => e.Health)))
            {
                var audio = target.GetComponent<HealthAudio>();
                Assert.IsNotNull(audio, $"{target.name} has no HealthAudio");

                // Two quick hits: one grunt.
                target.TakeDamage(1f, null);
                target.TakeDamage(1f, null);
                Assert.AreEqual(1, audio.HurtSoundsPlayed, $"{target.name}: hurt sounds should be throttled");

                yield return new WaitForSeconds(0.5f);
                target.TakeDamage(1f, null);
                Assert.AreEqual(2, audio.HurtSoundsPlayed, $"{target.name}: a later hit should grunt again");

                // The killing hit plays the death sound, not another grunt.
                yield return new WaitForSeconds(0.5f);
                target.TakeDamage(target.Max, null);
                Assert.AreEqual(2, audio.HurtSoundsPlayed);
                Assert.AreEqual(1, audio.DeathSoundsPlayed, $"{target.name}: death sound should play once");
            }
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
