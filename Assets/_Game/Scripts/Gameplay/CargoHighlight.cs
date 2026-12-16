using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CargoObject))]
    public sealed class CargoHighlight : MonoBehaviour
    {
        [SerializeField] private CargoGrabber grabber;
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Color hoverColor = new Color(1f, 0.9f, 0.55f);
        [SerializeField] private Color grabColor = new Color(0.25f, 1f, 0.85f);
        [SerializeField, Range(0f, 1f)] private float hoverStrength = 0.45f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");

        private CargoObject cargo;
        private RendererStyle[] styles;
        private int visualState;

        private void Reset() => targetRenderer = GetComponent<Renderer>();

        private void Awake()
        {
            cargo = GetComponent<CargoObject>();
            Renderer[] renderers = targetRenderer != null
                ? new[] { targetRenderer }
                : GetComponentsInChildren<Renderer>(true);
            styles = new RendererStyle[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                styles[i] = new RendererStyle(renderers[i]);
        }

        private void OnEnable()
        {
            foreach (RendererStyle style in styles)
                style.Capture();
        }

        private void LateUpdate()
        {
            if (grabber == null)
                return;

            int state = grabber.HeldCargo == cargo ? 2 : (grabber.HoveredCargo == cargo ? 1 : 0);
            if (visualState == state)
                return;

            visualState = state;
            if (state == 0)
            {
                Restore();
                return;
            }

            foreach (RendererStyle style in styles)
                style.Apply(state == 2, grabColor, hoverColor, hoverStrength);
        }

        private void OnDisable()
        {
            if (visualState != 0)
                Restore();
        }

        private void Restore()
        {
            foreach (RendererStyle style in styles)
                style.Restore();
            visualState = 0;
        }

        private sealed class RendererStyle
        {
            private readonly Renderer renderer;
            private readonly MaterialPropertyBlock original = new();
            private readonly MaterialPropertyBlock highlight = new();
            private Color originalColor;
            private int colorProperty;

            public RendererStyle(Renderer renderer) => this.renderer = renderer;

            public void Capture()
            {
                Material material = renderer != null ? renderer.sharedMaterial : null;
                colorProperty = material != null && material.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                if (material == null || !material.HasProperty(colorProperty))
                {
                    colorProperty = -1;
                    return;
                }

                renderer.GetPropertyBlock(original);
                renderer.GetPropertyBlock(highlight);
                originalColor = original.HasColor(colorProperty)
                    ? original.GetColor(colorProperty) : material.GetColor(colorProperty);
            }

            public void Apply(bool held, Color grab, Color hover, float strength)
            {
                if (renderer == null || colorProperty == -1)
                    return;

                Color color = held ? grab : Color.Lerp(originalColor, hover, strength);
                color.a = originalColor.a;
                highlight.SetColor(colorProperty, color);
                renderer.SetPropertyBlock(highlight);
            }

            public void Restore()
            {
                if (renderer != null && colorProperty != -1)
                    renderer.SetPropertyBlock(original.isEmpty ? null : original);
            }
        }
    }
}
