using UnityEngine;
using UnityEngine.UI;

namespace ItWillFit
{
    public sealed class CargoDamageHud : MonoBehaviour
    {
        [SerializeField] private CargoGrabber grabber;
        [SerializeField] private Text details;
        [SerializeField] private Image healthFill;
        [SerializeField] private GameObject healthBar;
        [SerializeField] private Text totals;
        [SerializeField] private Text impactNotice;

        private CargoHealth[] cargo;
        private CargoObject selectedObject;
        private CargoHealth selectedHealth;
        private float hideNoticeAt;
        private Font labelFont;

        private void Awake()
        {
            labelFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 16);
            if (labelFont != null)
                details.font = totals.font = impactNotice.font = labelFont;
        }

        private void OnEnable()
        {
            cargo = FindObjectsByType<CargoHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (CargoHealth item in cargo)
                if (item.gameObject.scene == gameObject.scene)
                    item.DamageApplied += OnDamage;
            ClearSelection();
            impactNotice.text = string.Empty;
        }

        private void Start() => RefreshTotals();

        private void OnDisable()
        {
            foreach (CargoHealth item in cargo)
                if (item != null)
                    item.DamageApplied -= OnDamage;
        }

        private void LateUpdate()
        {
            CargoObject current = grabber.HeldCargo != null ? grabber.HeldCargo : grabber.HoveredCargo;
            if (!ReferenceEquals(current, selectedObject))
            {
                selectedObject = current;
                selectedHealth = null;
                if (current != null)
                    current.TryGetComponent(out selectedHealth);
                RefreshSelection();
            }

            if (hideNoticeAt > 0f && Time.unscaledTime >= hideNoticeAt)
            {
                impactNotice.text = string.Empty;
                hideNoticeAt = 0f;
            }
        }

        private void OnDestroy()
        {
            if (labelFont != null)
                Destroy(labelFont);
        }

        private void OnDamage(CargoHealth item, CargoDamage change)
        {
            RefreshTotals();
            if (item == selectedHealth)
                RefreshSelection();
            string source = change.Impact.Source != null ? change.Impact.Source.name : "충돌";
            impactNotice.text = $"{item.Definition.DisplayName} · {source} · -{change.AppliedHp} HP / -\u0024{change.ValueLost:N0}";
            hideNoticeAt = Time.unscaledTime + 3f;
        }

        private void RefreshTotals()
        {
            int damaged = 0;
            int destroyed = 0;
            long loss = 0;
            foreach (CargoHealth item in cargo)
            {
                if (item == null || item.gameObject.scene != gameObject.scene)
                    continue;

                loss += item.TotalLoss;
                if (item.CurrentHp < item.MaxHp)
                    damaged++;
                if (item.IsDestroyed)
                    destroyed++;
            }

            totals.text = $"총 손실 \u0024{loss:N0} · 손상 {damaged} · 완파 {destroyed}";
        }

        private void ClearSelection()
        {
            details.text = string.Empty;
            healthBar.SetActive(false);
        }

        private void RefreshSelection()
        {
            if (selectedHealth == null || selectedHealth.Definition == null)
            {
                ClearSelection();
                return;
            }

            float mass = selectedObject.Body.mass;
            string state = selectedHealth.IsDestroyed ? " · 완파" : string.Empty;
            details.text = $"{selectedHealth.Definition.DisplayName} · {mass:0.#} kg{state}\n" +
                $"HP {selectedHealth.CurrentHp}/{selectedHealth.MaxHp} · 초기 \u0024{selectedHealth.InitialValue:N0}\n" +
                $"현재 \u0024{selectedHealth.CurrentValue:N0} · 손실 \u0024{selectedHealth.TotalLoss:N0}";
            healthBar.SetActive(true);
            RectTransform rect = healthFill.rectTransform;
            rect.anchorMax = new Vector2(selectedHealth.HpRatio, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
