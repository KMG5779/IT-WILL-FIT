using UnityEngine;

namespace ItWillFit
{
    [CreateAssetMenu(menuName = "IT WILL FIT/Delivery Job")]
    public sealed class DeliveryJobSettings : ScriptableObject
    {
        [SerializeField, Min(1f)] private float timeLimit = 120f;
        [SerializeField, Range(0f, .95f)] private float closingStart = .6f;
        [SerializeField, Min(0)] private int basePay = 300;

        public float TimeLimit => timeLimit;
        public float ClosingStart => closingStart;
        public int BasePay => basePay;

        public float ScheduledOpening(float elapsed) =>
            1f - Mathf.InverseLerp(TimeLimit * ClosingStart, TimeLimit, elapsed);
    }
}
