using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    public sealed class DeliveryValidator : MonoBehaviour
    {
        [SerializeField] private BoxCollider loadVolume;
        [SerializeField] private Transform entrance;
        [SerializeField] private CharacterController player;
        [SerializeField] private CargoObject[] requiredCargo;
        [SerializeField, Min(0f)] private float tolerance = .025f;

        private Collider[][] shapes;
        private CargoHealth[] health;
        public int RequiredCount => requiredCargo.Length;

        public int CountDestroyed()
        {
            int count = 0;
            foreach (CargoHealth item in health)
                if (item != null && item.IsDestroyed)
                    count++;
            return count;
        }

        private void Awake()
        {
            shapes = new Collider[RequiredCount][];
            health = new CargoHealth[RequiredCount];
            for (int i = 0; i < RequiredCount; i++)
            {
                shapes[i] = requiredCargo[i].GetComponentsInChildren<Collider>();
                health[i] = requiredCargo[i].GetComponent<CargoHealth>();
            }
        }

        public bool PlayerIsOutside
        {
            get
            {
                Transform frame = player.transform;
                Vector3 scale = frame.lossyScale;
                float radius = player.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                float spine = Mathf.Max(0f, player.height * Mathf.Abs(scale.y) * .5f - radius);
                Vector3 normal = entrance.forward;
                float extent = radius + spine * Mathf.Abs(Vector3.Dot(frame.up, normal));
                return Vector3.Dot(frame.TransformPoint(player.center) - entrance.position, normal) + extent < 0f;
            }
        }

        public int CountLoaded()
        {
            Matrix4x4 worldToVolume = loadVolume.transform.worldToLocalMatrix;
            Vector3 half = loadVolume.size * .5f + Vector3.one * tolerance;
            int count = 0;
            for (int i = 0; i < RequiredCount; i++)
                if (health[i] != null && !health[i].IsDestroyed &&
                    requiredCargo[i] != null && requiredCargo[i].isActiveAndEnabled &&
                    Fits(shapes[i], requiredCargo[i].Body, worldToVolume, loadVolume.center, half))
                    count++;
            return count;
        }

        public bool CargoIsStable()
        {
            for (int i = 0; i < RequiredCount; i++)
            {
                if (health[i] != null && health[i].IsDestroyed)
                    continue;
                CargoObject cargo = requiredCargo[i];
                if (cargo == null || cargo.Body.linearVelocity.sqrMagnitude > .05f * .05f ||
                    cargo.Body.angularVelocity.sqrMagnitude > .1f * .1f)
                    return false;
            }
            return true;
        }

        public int CalculateCargoLoss()
        {
            int loss = 0;
            foreach (CargoHealth item in health)
                if (item != null)
                    loss += item.TotalLoss;
            return loss;
        }

        private static bool Fits(Collider[] parts, Rigidbody body, Matrix4x4 worldToVolume, Vector3 center, Vector3 half)
        {
            bool hasShape = false;
            foreach (Collider part in parts)
            {
                if (part == null || !part.enabled || !part.gameObject.activeInHierarchy ||
                    part.isTrigger || part.attachedRigidbody != body)
                    continue;

                hasShape = true;
                Vector3 point;
                Vector3 extent;
                if (part is BoxCollider box)
                {
                    Matrix4x4 localToVolume = worldToVolume * box.transform.localToWorldMatrix;
                    point = localToVolume.MultiplyPoint3x4(box.center);
                    extent = ProjectExtent(localToVolume, box.size * .5f);
                }
                else
                {
                    // 비박스 콜라이더는 월드 AABB 전체를 포함해야 한다.
                    Bounds bounds = part.bounds;
                    point = worldToVolume.MultiplyPoint3x4(bounds.center);
                    extent = ProjectExtent(worldToVolume, bounds.extents);
                }

                Vector3 far = Abs(point - center) + extent;
                if (far.x > half.x || far.y > half.y || far.z > half.z)
                    return false;
            }
            return hasShape;
        }

        private static Vector3 ProjectExtent(Matrix4x4 transform, Vector3 half) =>
            Abs(transform.MultiplyVector(Vector3.right * half.x)) +
            Abs(transform.MultiplyVector(Vector3.up * half.y)) +
            Abs(transform.MultiplyVector(Vector3.forward * half.z));

        private static Vector3 Abs(Vector3 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }
}
