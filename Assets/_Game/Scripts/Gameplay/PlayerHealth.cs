using System;
using UnityEngine;

namespace ItWillFit
{
    public enum PlayerImpactKind { PlayerCollision, IncomingCargo }

    public readonly struct PlayerImpact
    {
        public readonly PlayerImpactKind Kind;
        public readonly CargoObject Cargo;
        public readonly float ClosingSpeed;

        public PlayerImpact(PlayerImpactKind kind, CargoObject cargo, float closingSpeed)
        {
            Kind = kind;
            Cargo = cargo;
            ClosingSpeed = closingSpeed;
        }
    }

    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maximumHp = 100;

        public int MaxHp => maximumHp;
        public int CurrentHp { get; private set; }
        public float Ratio => (float)CurrentHp / maximumHp;
        public bool IsDepleted => CurrentHp == 0;
        public PlayerImpact LastImpact { get; private set; }
        public event Action Changed;
        public event Action<int, PlayerImpact> Damaged;
        public event Action<PlayerImpact> Depleted;

        private void Awake()
        {
            maximumHp = Mathf.Max(1, maximumHp);
            CurrentHp = maximumHp;
        }

        public void ApplyDamage(int amount, PlayerImpact impact)
        {
            if (amount <= 0 || IsDepleted)
                return;

            int applied = Mathf.Min(amount, CurrentHp);
            CurrentHp -= applied;
            LastImpact = impact;
            bool depletedNow = IsDepleted;
            Damaged?.Invoke(applied, impact);
            Changed?.Invoke();
            if (depletedNow)
                Depleted?.Invoke(impact);
        }

        public void Recover(int amount)
        {
            if (amount <= 0 || IsDepleted || CurrentHp == MaxHp)
                return;
            CurrentHp += Mathf.Min(amount, MaxHp - CurrentHp);
            Changed?.Invoke();
        }

        public void SetMaximumHp(int maximum)
        {
            int previous = maximumHp;
            maximumHp = Mathf.Max(1, maximum);
            if (!IsDepleted)
                CurrentHp = (int)Math.Min(maximumHp, Math.Max(1L, (long)CurrentHp + maximumHp - previous));
            Changed?.Invoke();
        }
    }
}
