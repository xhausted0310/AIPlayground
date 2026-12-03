using System;
using UnityEngine;

namespace AIPlayground.Gameplay
{
    public class Health : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 100f;

        public float Max => maxHealth;
        public float Current { get; private set; }
        public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;
        public bool IsDead => Current <= 0f;

        /// <summary>amount, attacker (may be null)</summary>
        public event Action<float, GameObject> Damaged;
        public event Action Died;

        private void Awake() => Current = maxHealth;

        public void TakeDamage(float amount, GameObject attacker)
        {
            if (IsDead || amount <= 0f)
                return;

            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount, attacker);

            if (IsDead)
                Died?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead)
                return;
            Current = Mathf.Min(maxHealth, Current + amount);
        }

        public void ResetHealth() => Current = maxHealth;
    }
}
