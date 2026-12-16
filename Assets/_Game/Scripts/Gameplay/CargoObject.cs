using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CargoObject : MonoBehaviour
    {
        [SerializeField] private Collider selectionCollider;
        [SerializeField] private bool selectable = true;

        public Rigidbody Body { get; private set; }
        public bool CanGrab => isActiveAndEnabled && selectable && Body != null &&
            !Body.isKinematic && Body.detectCollisions && selectionCollider != null &&
            selectionCollider.enabled && !selectionCollider.isTrigger &&
            selectionCollider.attachedRigidbody == Body;

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            if (selectionCollider == null)
                selectionCollider = GetComponent<Collider>();
        }

        private void Reset() => selectionCollider = GetComponent<Collider>();

        internal void RetirePhysicalCargo()
        {
            MeshFilter source = GetComponentInChildren<MeshFilter>();
            if (source != null && source.TryGetComponent(out Renderer sourceRenderer))
                PlayBreakEffect(source.sharedMesh, sourceRenderer.sharedMaterial);

            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.detectCollisions = false;
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Body.isKinematic = true;
            Body.useGravity = false;
            foreach (Collider part in GetComponentsInChildren<Collider>(true))
                if (part.attachedRigidbody == Body)
                    part.enabled = false;
            foreach (Renderer visual in GetComponentsInChildren<Renderer>(true))
                visual.enabled = false;
        }

        private void PlayBreakEffect(Mesh mesh, Material material)
        {
            if (mesh == null || material == null)
                return;

            var effect = new GameObject("Cargo break particles");
            effect.transform.position = Body.worldCenterOfMass;
            var particles = effect.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = false;
            main.duration = .6f;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .55f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .14f);
            main.gravityModifier = .7f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = particles.emission;
            emission.enabled = false;
            var visuals = particles.GetComponent<ParticleSystemRenderer>();
            visuals.renderMode = ParticleSystemRenderMode.Mesh;
            visuals.mesh = mesh;
            visuals.sharedMaterial = material;
            particles.Play();
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                var fragment = new ParticleSystem.EmitParams
                {
                    velocity = new Vector3(Mathf.Cos(angle) * 1.6f, 1.4f + .2f * (i % 3), Mathf.Sin(angle) * 1.6f)
                };
                particles.Emit(fragment, 1);
            }
        }
    }
}
