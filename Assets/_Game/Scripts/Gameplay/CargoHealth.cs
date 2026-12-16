using System;
using UnityEngine;

namespace ItWillFit
{
    public static class CargoValue
    {
        public static int AtHp(int initialValue, int hp, int maxHp)
        {
            if (initialValue <= 0 || maxHp <= 0)
                return 0;

            // 정수 달러로 사사오입한다. 사건 손실은 반올림된 기준값끼리 뺀다.
            return (int)(((long)initialValue * Mathf.Clamp(hp, 0, maxHp) + maxHp / 2) / maxHp);
        }
    }

    public readonly struct CargoImpact
    {
        public readonly Collider Source;
        public readonly float Impulse;
        public readonly float NormalSpeed;

        public CargoImpact(Collider source, float impulse, float normalSpeed)
        {
            Source = source;
            Impulse = impulse;
            NormalSpeed = normalSpeed;
        }
    }

    public readonly struct CargoDamage
    {
        public readonly int AppliedHp;
        public readonly int ValueLost;
        public readonly CargoImpact Impact;

        public CargoDamage(int appliedHp, int valueLost, CargoImpact impact)
        {
            AppliedHp = appliedHp;
            ValueLost = valueLost;
            Impact = impact;
        }
    }

    [DisallowMultipleComponent]
    public sealed class CargoHealth : MonoBehaviour
    {
        [SerializeField] private CargoDefinition definition;
        private int initialValue;
        private int startingValue;

        public CargoDefinition Definition => definition;
        public int MaxHp { get; private set; }
        public int CurrentHp { get; private set; }
        public float HpRatio => MaxHp > 0 ? (float)CurrentHp / MaxHp : 0f;
        public bool IsDestroyed => MaxHp > 0 && CurrentHp == 0;
        public int InitialValue => initialValue;
        public int CurrentValue => CargoValue.AtHp(initialValue, CurrentHp, MaxHp);
        public int TotalLoss => startingValue - CurrentValue;
        public CargoDamage LastDamage { get; private set; }

        public event Action<CargoHealth, CargoDamage> DamageApplied;
        public event Action<CargoHealth> Destroyed;

        private void Awake()
        {
            if (definition == null)
                return;

            MaxHp = definition.MaxHp;
            initialValue = definition.InitialValue;
            CurrentHp = MaxHp;
            startingValue = CurrentValue;
        }

        public void ApplyDamage(int amount, CargoImpact impact = default)
        {
            if (amount <= 0 || CurrentHp == 0)
                return;

            int before = CurrentValue;
            int applied = Mathf.Min(amount, CurrentHp);
            CurrentHp -= applied;
            bool destroyedNow = IsDestroyed;
            var change = new CargoDamage(applied, before - CurrentValue, impact);
            LastDamage = change;
            DamageApplied?.Invoke(this, change);
            if (destroyedNow)
            {
                // 운반자가 충돌 무시를 먼저 복원한 뒤 콜라이더를 끈다.
                Destroyed?.Invoke(this);
                if (TryGetComponent(out CargoObject cargo))
                    cargo.RetirePhysicalCargo();
            }
        }
    }
}
