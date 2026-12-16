using UnityEngine;

namespace ItWillFit
{
    [CreateAssetMenu(menuName = "IT WILL FIT/Cargo Definition")]
    public sealed class CargoDefinition : ScriptableObject
    {
        [SerializeField] private string dataId;
        [SerializeField] private string displayName;
        [SerializeField] private GameObject prefab;
        [SerializeField, Min(0)] private int initialValue;
        [SerializeField, Min(1)] private int maxHp = 100;
        [SerializeField, Min(0.01f), Tooltip("HP 1점당 필요한 초과 충격량(N·s)")] private float impactResistance = 2f;
        [SerializeField, Min(0f), Tooltip("피해를 일으키기 위한 최소 충격량(N·s)")] private float minimumImpulse = 3f;
        [SerializeField, Min(0f)] private float damageMultiplier = 1f;

        public string DataId => dataId;
        public string DisplayName => displayName;
        public GameObject Prefab => prefab;
        public int InitialValue => Mathf.Max(0, initialValue);
        public int MaxHp => Mathf.Max(1, maxHp);
        public float ImpactResistance => Mathf.Max(0.01f, impactResistance);
        public float MinimumImpulse => Mathf.Max(0f, minimumImpulse);
        public float DamageMultiplier => Mathf.Max(0f, damageMultiplier);
    }
}
