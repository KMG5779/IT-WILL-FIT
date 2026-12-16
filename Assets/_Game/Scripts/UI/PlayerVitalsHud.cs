using UnityEngine;
using UnityEngine.UI;

namespace ItWillFit
{
    public sealed class PlayerVitalsHud : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerStamina stamina;
        [SerializeField] private Text hpLabel;
        [SerializeField] private Text staminaLabel;
        [SerializeField] private RectTransform hpFill;
        [SerializeField] private RectTransform staminaFill;
        [SerializeField] private Text notice;
        private Font font;
        private float hideNotice;
        private int lastStamina = -1;
        private int lastMaxStamina = -1;
        private bool lastExhausted;

        private void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 16);
            if (font != null)
                hpLabel.font = staminaLabel.font = notice.font = font;
        }

        private void OnEnable()
        {
            health.Changed += ShowHp;
            health.Damaged += ShowDamage;
            health.Depleted += ShowDepleted;
        }

        private void Start() => ShowHp();

        private void OnDisable()
        {
            health.Changed -= ShowHp;
            health.Damaged -= ShowDamage;
            health.Depleted -= ShowDepleted;
        }

        private void OnDestroy()
        {
            if (font != null)
                Destroy(font);
        }

        private void LateUpdate()
        {
            int amount = Mathf.CeilToInt(stamina.Current);
            int max = Mathf.CeilToInt(stamina.Maximum);
            if (amount != lastStamina || max != lastMaxStamina || stamina.IsExhausted != lastExhausted)
            {
                lastStamina = amount;
                lastMaxStamina = max;
                lastExhausted = stamina.IsExhausted;
                staminaLabel.text = $"스태미나 {amount}/{max}{(lastExhausted ? " · 탈진" : "")}";
            }

            SetFill(staminaFill, stamina.Ratio);
            if (hideNotice > 0f && Time.unscaledTime >= hideNotice)
            {
                hideNotice = 0f;
                notice.text = string.Empty;
            }
        }

        private void ShowHp()
        {
            hpLabel.text = $"플레이어 HP {health.CurrentHp}/{health.MaxHp}";
            SetFill(hpFill, health.Ratio);
        }

        private void ShowDamage(int amount, PlayerImpact impact)
        {
            notice.text = $"-{amount} HP · {Describe(impact)}";
            hideNotice = Time.unscaledTime + 3f;
        }

        private void ShowDepleted(PlayerImpact impact)
        {
            notice.text = $"업무 실패 (임시) · HP 소진\n{Describe(impact)} · R 재시작";
            hideNotice = 0f;
        }

        private static string Describe(PlayerImpact impact)
        {
            string cargo = impact.Cargo != null && impact.Cargo.TryGetComponent(out CargoHealth state) &&
                state.Definition != null ? state.Definition.DisplayName : "화물";
            return $"{cargo} · {(impact.Kind == PlayerImpactKind.PlayerCollision ? "이동 중 충돌" : "다가오는 화물")}";
        }

        private static void SetFill(RectTransform fill, float ratio)
        {
            fill.anchorMax = new Vector2(ratio, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }
    }
}
