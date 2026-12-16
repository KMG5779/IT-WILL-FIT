using System;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class ElevatorDoor : MonoBehaviour
    {
        [SerializeField] private Vector3 openLocalPosition;
        [SerializeField] private Vector3 closedLocalPosition;
        [SerializeField] private LayerMask obstacleLayers;
        [SerializeField] private CharacterController protectedPlayer;
        [SerializeField, Min(0.001f)] private float clearance = 0.015f;
        [SerializeField, Min(0f)] private float maxPushMass = 3f;
        [SerializeField, Min(0f)] private float maxPushDistance = 0.22f;
        [SerializeField, Min(0f)] private float pushSpeed = 0.55f;
        [SerializeField, Min(0f)] private float pushAcceleration = 10f;

        private Rigidbody body;
        private BoxCollider panel;
        private Collider[] overlaps = new Collider[12];
        private RaycastHit[] sweepHits = new RaycastHit[12];
        private Rigidbody pushedBody;
        private Vector3 pushOrigin;

        private Vector3 Rail => openLocalPosition - closedLocalPosition;

        internal float ActualOpenRatio
        {
            get
            {
                Vector3 rail = Rail;
                if (rail.sqrMagnitude == 0f)
                    return 1f;

                Vector3 localPosition = body == null ? transform.localPosition :
                    transform.parent != null ? transform.parent.InverseTransformPoint(body.position) : body.position;
                return Mathf.Clamp01(Vector3.Dot(localPosition - closedLocalPosition, rail) / rail.sqrMagnitude);
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            panel = GetComponent<BoxCollider>();
        }

        internal void ResetPush() => pushedBody = null;

        internal Collider Panel => panel;

        internal bool MoveStep(float openRatio, float step, out bool closingObstructed, out Collider pressedCargo)
        {
            Vector3 localTarget = Vector3.Lerp(closedLocalPosition, openLocalPosition, openRatio);
            Transform parent = transform.parent;
            Vector3 target = parent != null ? parent.TransformPoint(localTarget) : localTarget;
            Vector3 delta = target - body.position;
            float remaining = delta.magnitude;
            closingObstructed = false;
            pressedCargo = null;
            if (remaining <= 0.001f)
                return true;

            bool closing = Vector3.Dot(delta, parent != null ? parent.TransformVector(Rail) : Rail) < 0f;
            Vector3 direction = delta / remaining;
            float travel = Mathf.Min(step, remaining);
            Vector3 center = body.position + body.rotation * Vector3.Scale(panel.center, transform.lossyScale);
            Vector3 half = Vector3.Scale(panel.size * 0.5f, transform.lossyScale);
            if (PlayerBlocksStep(center, half, direction, travel))
            {
                closingObstructed = closing;
                return false;
            }

            if (FindObstacle(center, half, direction, travel + clearance, out Collider obstacle, out float distance))
            {
                travel = Mathf.Max(0f, distance - clearance);
                closingObstructed = closing;
                if (closing)
                {
                    if (distance <= clearance + .005f)
                        pressedCargo = obstacle;
                    PushLightCargo(obstacle, direction);
                }
            }

            if (travel > 0f)
                body.MovePosition(body.position + direction * travel);

            // 완료 이벤트는 다음 물리 스텝에서 패널이 실제 끝점에 도달한 뒤 보낸다.
            return false;
        }

        private bool PlayerBlocksStep(Vector3 center, Vector3 half, Vector3 direction, float travel)
        {
            if (protectedPlayer == null || !protectedPlayer.enabled || !protectedPlayer.gameObject.activeInHierarchy)
                return false;

            // CharacterController는 물리 쿼리에서 일반 Rigidbody처럼 보고되지 않을 수 있다.
            // 패널 이동 체적을 캡슐 반경만큼 확장해 캡슐 중심선과 보수적으로 비교한다.
            Transform player = protectedPlayer.transform;
            Vector3 scale = player.lossyScale;
            float radius = protectedPlayer.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float segmentHalf = Mathf.Max(0f, protectedPlayer.height * Mathf.Abs(scale.y) * .5f - radius);
            Vector3 playerCenter = player.TransformPoint(protectedPlayer.center);
            Quaternion toDoor = Quaternion.Inverse(body.rotation);
            Vector3 capsuleCenter = toDoor * (playerCenter - center);
            Vector3 axis = toDoor * (player.up * segmentHalf);
            Vector3 expanded = half + Vector3.one * (radius + protectedPlayer.skinWidth + clearance);
            Vector3 shift = toDoor * (direction * travel * .5f);
            Vector3 swept = expanded + new Vector3(Mathf.Abs(shift.x), Mathf.Abs(shift.y), Mathf.Abs(shift.z));

            // 이미 접촉한 경우, 플레이어와 멀어지는 쪽으로 문을 후퇴시킬 수 있다.
            if (Vector3.Dot(playerCenter - center, direction) < 0f &&
                SegmentIntersectsBox(capsuleCenter - axis, capsuleCenter + axis, expanded))
                return false;

            return SegmentIntersectsBox(capsuleCenter - axis - shift, capsuleCenter + axis - shift, swept);
        }

        private static bool SegmentIntersectsBox(Vector3 start, Vector3 end, Vector3 half)
        {
            Vector3 delta = end - start;
            float enter = 0f;
            float exit = 1f;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(delta[i]) < 0.00001f)
                {
                    if (Mathf.Abs(start[i]) > half[i])
                        return false;
                    continue;
                }

                float a = (-half[i] - start[i]) / delta[i];
                float b = (half[i] - start[i]) / delta[i];
                enter = Mathf.Max(enter, Mathf.Min(a, b));
                exit = Mathf.Min(exit, Mathf.Max(a, b));
                if (enter > exit)
                    return false;
            }
            return true;
        }

        private bool FindObstacle(Vector3 center, Vector3 half, Vector3 direction, float distance,
            out Collider obstacle, out float nearest)
        {
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(center, half, overlaps, body.rotation, obstacleLayers,
                QueryTriggerInteraction.Ignore)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);

            for (int i = 0; i < count; i++)
            {
                Collider other = overlaps[i];
                if (!Physics.ComputePenetration(panel, body.position, body.rotation,
                    other, other.transform.position, other.transform.rotation, out Vector3 separation, out _))
                    continue;

                // 기존 접촉에서 멀어지는 방향으로는 문을 후퇴시킨다.
                if (Vector3.Dot(separation, direction) > 0.01f)
                    continue;

                obstacle = other;
                nearest = 0f;
                return true;
            }

            while ((count = Physics.BoxCastNonAlloc(center, half, direction, sweepHits, body.rotation, distance,
                obstacleLayers, QueryTriggerInteraction.Ignore)) == sweepHits.Length)
                Array.Resize(ref sweepHits, sweepHits.Length * 2);

            obstacle = null;
            nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = sweepHits[i];
                if (hit.distance <= 0f || hit.distance >= nearest)
                    continue;

                nearest = hit.distance;
                obstacle = hit.collider;
            }

            return obstacle != null;
        }

        private void PushLightCargo(Collider obstacle, Vector3 direction)
        {
            Rigidbody cargoBody = obstacle.attachedRigidbody;
            if (cargoBody == null || cargoBody.isKinematic || cargoBody.mass > maxPushMass ||
                !cargoBody.TryGetComponent<CargoObject>(out _))
                return;

            if (pushedBody != cargoBody)
            {
                pushedBody = cargoBody;
                pushOrigin = cargoBody.position;
            }

            float remaining = maxPushDistance - Vector3.Dot(cargoBody.position - pushOrigin, direction);
            float speed = Mathf.Min(pushSpeed, Mathf.Max(0f, remaining) / Time.fixedDeltaTime);
            float deltaSpeed = speed - Vector3.Dot(cargoBody.linearVelocity, direction);
            if (remaining > 0f && deltaSpeed > 0f)
                cargoBody.AddForce(direction * Mathf.Min(pushAcceleration, deltaSpeed / Time.fixedDeltaTime),
                    ForceMode.Acceleration);
        }
    }
}
