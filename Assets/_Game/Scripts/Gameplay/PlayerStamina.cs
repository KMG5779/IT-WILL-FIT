using System;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    public sealed class PlayerStamina : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maximum = 100f;
        [SerializeField, Min(0f)] private float restRecovery = 15f;
        [SerializeField, Min(0f)] private float walkRecovery = 8f;
        [SerializeField, Min(0f)] private float sprintCost = 8f;
        [SerializeField] private Vector2 carryCost = new(1f, 4f);
        [SerializeField] private Vector2 carrySprintCost = new(10f, 16f);
        [SerializeField, Range(.05f, 1f)] private float recoverRatio = .25f;
        [SerializeField, Range(.1f, 1f)] private float exhaustedHeavySpeed = .75f;
        [SerializeField, Min(0f)] private float consumptionMultiplier = 1f;
        [SerializeField, Min(0f)] private float recoveryMultiplier = 1f;

        public float Current { get; private set; }
        public float Maximum => maximum;
        public float Ratio => Current / maximum;
        public bool IsExhausted { get; private set; }
        public event Action Changed;
        public event Action<bool> ExhaustionChanged;

        private void Awake()
        {
            maximum = Mathf.Max(1f, maximum);
            Current = maximum;
        }

        public void Advance(float seconds, bool moving, bool sprinting, bool carrying, float load)
        {
            if (seconds <= 0f)
                return;

            bool actualSprint = moving && sprinting && !IsExhausted;
            // 제자리 운반도 부담이 있다. 한 번에 하나의 행동 요율만 적용한다.
            float rate = carrying
                ? -Mathf.Max(0f, Mathf.Lerp((actualSprint ? carrySprintCost : carryCost).x,
                    (actualSprint ? carrySprintCost : carryCost).y, load)) * consumptionMultiplier
                : actualSprint ? -sprintCost * consumptionMultiplier
                : (moving ? walkRecovery : restRecovery) * recoveryMultiplier;

            float before = Current;
            Current = Mathf.Clamp(Current + rate * seconds, 0f, maximum);
            UpdateExhaustion();
            if (Current != before)
                Changed?.Invoke();
        }

        public float CarrySpeedMultiplier(float load) =>
            IsExhausted ? Mathf.Lerp(1f, exhaustedHeavySpeed, load) : 1f;

        public void SetMaximum(float value)
        {
            float ratio = Ratio;
            maximum = Mathf.Max(1f, value);
            Current = maximum * ratio;
            UpdateExhaustion();
            Changed?.Invoke();
        }

        public void SetRateMultipliers(float consumption, float recovery)
        {
            consumptionMultiplier = Mathf.Max(0f, consumption);
            recoveryMultiplier = Mathf.Max(0f, recovery);
        }

        private void UpdateExhaustion()
        {
            bool exhausted = IsExhausted ? Ratio < recoverRatio : Current <= 0f;
            if (IsExhausted == exhausted)
                return;
            IsExhausted = exhausted;
            ExhaustionChanged?.Invoke(exhausted);
        }
    }
}
