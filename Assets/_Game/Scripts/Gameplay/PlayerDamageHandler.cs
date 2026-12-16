using System;
using System.Collections.Generic;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerHealth), typeof(CharacterController))]
    public sealed class PlayerDamageHandler : MonoBehaviour
    {
        [SerializeField] private CargoGrabber grabber;
        [SerializeField, Min(0f)] private float playerSpeedThreshold = 3.2f;
        [SerializeField, Min(0f)] private float incomingSpeedThreshold = 2f;
        [SerializeField] private Vector2 massRange = new(1.5f, 28f);
        [SerializeField] private Vector2 playerDamagePerSpeed = new(2f, 8f);
        [SerializeField] private Vector2 incomingDamagePerSpeed = new(3f, 11f);
        [SerializeField, Min(1)] private int maximumImpactDamage = 40;
        [SerializeField, Min(0f)] private float damageMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float impactMass = 12f;
        [SerializeField, Range(0.01f, .20f)] private float contactMargin = .07f;

        private CharacterController capsule;
        private PlayerHealth health;
        private int cargoMask;
        private Collider[] nearby = new Collider[12];
        private readonly Dictionary<Rigidbody, Candidate> incoming = new();
        private HashSet<Rigidbody> touched = new();
        private HashSet<Rigidbody> previousTouched = new();
        private readonly HashSet<Rigidbody> charged = new();

        private readonly struct Candidate
        {
            public readonly int Damage;
            public readonly PlayerImpact Impact;

            public Candidate(int damage, PlayerImpact impact)
            {
                Damage = damage;
                Impact = impact;
            }
        }

        private void Awake()
        {
            capsule = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            cargoMask = LayerMask.GetMask("Cargo");
        }

        public void SetDamageMultiplier(float multiplier) => damageMultiplier = Mathf.Max(0f, multiplier);

        public void ReportControllerHit(ControllerColliderHit hit, Vector3 requestedMove, Vector3 previousMove,
            Vector3 earlierMove)
        {
            Rigidbody body = hit.rigidbody;
            if (!TryGetCargo(body, out CargoObject cargo))
                return;

            touched.Add(body);
            // 접촉 직전 한 프레임의 이동이 캡슐에 잘릴 수 있어 최근 실측 두 값을 사용한다.
            // 현재 법선 방향의 요청 속도로 한정해 멈췄거나 벽을 따라가는 동작을 돌진으로 보지 않는다.
            Vector3 approach = -hit.normal;
            float ownClosing = Mathf.Min(Vector3.Dot(requestedMove, approach),
                Mathf.Max(Vector3.Dot(previousMove, approach), Vector3.Dot(earlierMove, approach)));
            float cargoClosing = Vector3.Dot(body.GetPointVelocity(hit.point), hit.normal);
            if (ownClosing > playerSpeedThreshold)
                Queue(body, cargo, PlayerImpactKind.PlayerCollision, Mathf.Max(0f, ownClosing + cargoClosing));
            else if (cargoClosing > incomingSpeedThreshold)
                Queue(body, cargo, PlayerImpactKind.IncomingCargo, Mathf.Max(0f, ownClosing + cargoClosing));
        }

        public void ReportCargoContact(Rigidbody body, Collision collision)
        {
            if (!TryGetCargo(body, out CargoObject cargo))
                return;

            touched.Add(body);
            float speed = 0f;
            for (int i = 0; i < collision.contactCount; i++)
                speed = Mathf.Max(speed, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(i).normal)));
            if (speed > incomingSpeedThreshold)
                Queue(body, cargo, PlayerImpactKind.IncomingCargo, speed);
        }

        private void FixedUpdate()
        {
            ProbeIncomingCargo();
            foreach (var pair in incoming)
                if (pair.Key != null && !IsHeld(pair.Value.Impact.Cargo) && charged.Add(pair.Key))
                {
                    health.ApplyDamage(pair.Value.Damage, pair.Value.Impact);
                    if (pair.Key.TryGetComponent(out CargoDamageHandler cargoDamage))
                    {
                        // 캡슐에는 물리 질량이 없으므로 환산 질량으로 상대 법선 충격량을 추정한다.
                        float reducedMass = impactMass * pair.Key.mass / (impactMass + pair.Key.mass);
                        float speed = pair.Value.Impact.ClosingSpeed;
                        cargoDamage.ApplyPlayerImpact(capsule, speed, reducedMass * speed);
                    }
                }

            // 같은 화물에는 접촉이 끊긴 뒤에만 새 사고를 기록한다.
            foreach (Rigidbody body in previousTouched)
                if (!touched.Contains(body))
                    charged.Remove(body);
            var reused = previousTouched;
            previousTouched = touched;
            touched = reused;
            touched.Clear();
            incoming.Clear();
        }

        private void ProbeIncomingCargo()
        {
            // 정지한 CharacterController에 대한 Rigidbody 콜백이 빠질 수 있어 캡슐 표면 근처를 보완 검사한다.
            Vector3 scale = transform.lossyScale;
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            Vector3 center = transform.TransformPoint(capsule.center);
            Vector3 axis = transform.up * Mathf.Max(0f, capsule.height * Mathf.Abs(scale.y) * .5f - radius);
            int count;
            while ((count = Physics.OverlapCapsuleNonAlloc(center - axis, center + axis, radius + contactMargin,
                nearby, cargoMask, QueryTriggerInteraction.Ignore)) == nearby.Length)
                Array.Resize(ref nearby, nearby.Length * 2);

            for (int i = 0; i < count; i++)
            {
                Collider part = nearby[i];
                Rigidbody body = part.attachedRigidbody;
                if (!TryGetCargo(body, out CargoObject cargo))
                    continue;

                touched.Add(body);
                float along = Mathf.Clamp(Vector3.Dot(part.bounds.center - center, transform.up),
                    -axis.magnitude, axis.magnitude);
                Vector3 onAxis = center + transform.up * along;
                Vector3 surface = part.ClosestPoint(onAxis);
                Vector3 inward = onAxis - surface;
                if (inward.sqrMagnitude < .00001f)
                    inward = onAxis - part.bounds.center;
                float speed = Vector3.Dot(body.GetPointVelocity(surface), inward.normalized);
                if (speed > incomingSpeedThreshold)
                    Queue(body, cargo, PlayerImpactKind.IncomingCargo, speed);
            }
        }

        private bool TryGetCargo(Rigidbody body, out CargoObject cargo)
        {
            cargo = null;
            return isActiveAndEnabled && !health.IsDepleted && body != null && !body.isKinematic &&
                body.TryGetComponent(out cargo) && !IsHeld(cargo);
        }

        private bool IsHeld(CargoObject cargo) => grabber != null && grabber.HeldCargo == cargo;

        private void Queue(Rigidbody body, CargoObject cargo, PlayerImpactKind kind, float speed)
        {
            float load = Mathf.Sqrt(Mathf.InverseLerp(massRange.x, massRange.y, body.mass));
            Vector2 sensitivity = kind == PlayerImpactKind.PlayerCollision ? playerDamagePerSpeed : incomingDamagePerSpeed;
            float threshold = kind == PlayerImpactKind.PlayerCollision ? playerSpeedThreshold : incomingSpeedThreshold;
            int amount = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, speed - threshold) *
                Mathf.Lerp(sensitivity.x, sensitivity.y, load) * damageMultiplier), 0, maximumImpactDamage);
            if (amount <= 0)
                return;
            if (incoming.TryGetValue(body, out Candidate other))
            {
                if (other.Impact.Kind == kind && other.Damage >= amount)
                    return;
                if (other.Impact.Kind == PlayerImpactKind.PlayerCollision && kind == PlayerImpactKind.IncomingCargo)
                    return;
            }

            incoming[body] = new Candidate(amount, new PlayerImpact(kind, cargo, speed));
        }
    }
}
