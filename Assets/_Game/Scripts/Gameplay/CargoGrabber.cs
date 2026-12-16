using System.Collections.Generic;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GameplayInput))]
    [DefaultExecutionOrder(10)]
    public sealed class CargoGrabber : MonoBehaviour
    {
        public enum ManipulationState { Idle, Hovering, Holding, Rotating }

        public CargoObject HoveredCargo { get; private set; }
        public CargoObject HeldCargo => heldCargo;
        public Vector3 TargetPosition { get; private set; }
        public ManipulationState State => heldCargo != null
            ? (wasRotating ? ManipulationState.Rotating : ManipulationState.Holding)
            : (HoveredCargo != null ? ManipulationState.Hovering : ManipulationState.Idle);

        [SerializeField] private GameplayInput input;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private LayerMask cargoLayers;
        [SerializeField] private LayerMask blockingLayers = 1;
        [SerializeField] private CharacterController carrier;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField, Min(0f)] private float carryWallClearance = 0.20f;

        [Header("1인칭 운반 · X 가벼움 / Y 무거움")]
        [SerializeField] private Vector2 carryMassRange = new(1.5f, 28f);
        [SerializeField] private Vector2 carrySpeedRange = new(5.65f, 3.4f);
        [SerializeField] private Vector2 carryAccelerationRange = new(38f, 15f);
        [SerializeField] private Vector2 carryBrakingRange = new(48f, 19f);
        [SerializeField] private Vector2 carryPositionResponse = new(10.5f, 6.5f);
        [SerializeField] private Vector2 carryVelocityResponse = new(17f, 9f);
        [SerializeField] private Vector2 carryAngularSpeedRange = new(4.3f, 2.2f);
        [SerializeField] private Vector2 carryAngularAccelerationRange = new(37f, 15f);
        [SerializeField] private Vector2 carryInertiaRadiusRange = new(0.12f, 0.62f);
        [SerializeField, Range(0f, 1f)] private float carryShapeInfluence = 0.4f;

        [Header("1인칭 높이 및 정밀 회전")]
        [SerializeField] private Vector2 carryHeightRange = new(-1.05f, 0.55f);
        [SerializeField, Min(0f)] private float carryHeightPerScroll = 0.18f;
        [SerializeField, Min(0.1f)] private float carryHeightSlew = 2.4f;
        [SerializeField, Min(0f)] private float carryMouseDegreesPerPixel = 0.22f;
        [SerializeField, Range(0.05f, 1f)] private float precisionRotationMultiplier = 0.3f;
        [SerializeField, Min(1f)] private float rotationTargetSlew = 240f;

        [Header("선택 및 깊이")]
        [SerializeField, Min(0.1f)] private float rayDistance = 30f;
        [SerializeField, Min(0.1f)] private float minDepth = 2f;
        [SerializeField, Min(0.1f)] private float maxDepth = 22f;
        [SerializeField, Min(0f)] private float depthPerScroll = 0.6f;
        [SerializeField, Min(0f)] private float maxScrollPerFrame = 3f;

        [Header("회전 입력")]
        [SerializeField, Min(0f)] private float mouseDegreesPerPixel = 0.25f;
        [SerializeField, Min(0f)] private float rollDegreesPerSecond = 90f;
        [SerializeField, Min(1f)] private float cursorRecoveryPixelsPerSecond = 720f;

        [Header("이동 제어")]
        [SerializeField, Min(0f)] private float positionGain = 9f;
        [SerializeField, Min(0f)] private float velocityGain = 16f;
        [SerializeField, Min(0f)] private float maxSpeed = 5f;
        [SerializeField, Min(0f)] private float maxAcceleration = 45f;

        [Header("회전 제어")]
        [SerializeField, Min(0f)] private float rotationGain = 8f;
        [SerializeField, Min(0f)] private float angularVelocityGain = 14f;
        [SerializeField, Min(0f)] private float maxAngularSpeed = 4f;
        [SerializeField, Min(0f)] private float maxAngularAcceleration = 35f;

        [Header("질량 보정")]
        [SerializeField, Min(0.01f)] private float referenceMass = 1f;
        [SerializeField, Range(0.25f, 1f)] private float minimumMassResponse = 0.58f;
        [SerializeField, Range(0f, 1f)] private float movementMassInfluence = 0.20f;
        [SerializeField, Range(0f, 1f)] private float hoverMassInfluence = 0.40f;
        [SerializeField, Range(0f, 1f)] private float rotationMassInfluence = 0.28f;
        [SerializeField, Range(0f, 1f)] private float speedMassInfluence = 0.14f;
        [SerializeField] private bool showGizmos;

        private CargoObject heldCargo;
        private CargoHealth heldHealth;
        private Vector3 grabOffset;
        private Vector2 targetScreenPosition;
        private Vector2 screenOffset;
        private float depth;
        private Quaternion targetRotation;
        private bool wasRotating;
        private bool grabbingAllowed = true;
        private bool CanGrab => grabbingAllowed && (playerHealth == null || !playerHealth.IsDepleted);
        private float movementResponse;
        private float hoverResponse;
        private float rotationResponse;
        private float speedResponse;
        private bool pendingCenterGrab;
        private readonly List<Collider> carryContacts = new();
        private float carryHeight;
        private float requestedCarryHeight;
        private Quaternion appliedRotation;
        private float linearLoad;
        private float angularLoad;

        private void Reset() => input = GetComponent<GameplayInput>();

        private void OnValidate() => maxDepth = Mathf.Max(minDepth, maxDepth);

        private void Awake()
        {
            if (input == null)
                input = GetComponent<GameplayInput>();
        }

        private void OnEnable()
        {
            input.GrabPressed += QueueGrab;
            input.GrabReleased += Release;
            input.CarryQuarterTurn += TurnQuarter;
        }

        private void OnDisable()
        {
            input.GrabPressed -= QueueGrab;
            input.GrabReleased -= Release;
            input.CarryQuarterTurn -= TurnQuarter;
            Release();
            HoveredCargo = null;
        }

        private void QueueGrab(Vector2 pointer)
        {
            if (carrier != null)
                pendingCenterGrab = CanGrab;
            else
                TryGrab(pointer);
        }

        private void TryGrab(Vector2 pointer)
        {
            if (!CanGrab || heldCargo != null || viewCamera == null)
                return;

            if (!TryFindCargo(pointer, out CargoObject cargo, out RaycastHit hit, out float hitDepth))
                return;

            heldCargo = cargo;
            if (cargo.TryGetComponent(out heldHealth))
                heldHealth.Destroyed += OnHeldDestroyed;
            HoveredCargo = null;
            Rigidbody body = cargo.Body;
            if (carrier == null)
            {
                float massRatio = Mathf.Max(1f, body.mass / referenceMass);
                movementResponse = MassResponse(massRatio, movementMassInfluence);
                hoverResponse = MassResponse(massRatio, hoverMassInfluence);
                rotationResponse = MassResponse(massRatio, rotationMassInfluence);
                speedResponse = MassResponse(massRatio, speedMassInfluence);
            }
            else
            {
                linearLoad = Mathf.Sqrt(Mathf.InverseLerp(carryMassRange.x, carryMassRange.y, body.mass));
                Vector3 inertia = body.inertiaTensor;
                float inertiaRadius = Mathf.Sqrt(Mathf.Max(inertia.x, Mathf.Max(inertia.y, inertia.z)) / body.mass);
                float shapeLoad = Mathf.InverseLerp(carryInertiaRadiusRange.x, carryInertiaRadiusRange.y, inertiaRadius);
                angularLoad = Mathf.Lerp(linearLoad, shapeLoad, carryShapeInfluence);
            }
            // 처음 클릭한 표면 점을 초기 자세 기준 오프셋으로 저장한다.
            grabOffset = Quaternion.Inverse(body.rotation) * (hit.point - body.position);
            targetRotation = body.rotation;
            appliedRotation = body.rotation;
            carryHeight = requestedCarryHeight = 0f;
            depth = carrier != null ? Mathf.Max(minDepth, hitDepth) : hitDepth;
            TargetPosition = hit.point;
            targetScreenPosition = pointer;
            screenOffset = Vector2.zero;
            wasRotating = false;
            if (carrier != null)
            {
                // 예외는 현재 운반 중인 화물과 플레이어 캡슐 쌍에만 적용한다.
                foreach (Collider part in cargo.GetComponentsInChildren<Collider>())
                {
                    if (part.attachedRigidbody != body || !part.enabled || part.isTrigger ||
                        Physics.GetIgnoreCollision(carrier, part))
                        continue;

                    Physics.IgnoreCollision(carrier, part);
                    carryContacts.Add(part);
                }
            }
        }

        private void Update()
        {
            if (!CanGrab || viewCamera == null || !input.HasPointer)
            {
                HoveredCargo = null;
                return;
            }

            Vector2 pointer = input.PointerPosition;
            if (carrier != null)
            {
                pointer = viewCamera.pixelRect.center;
                if (pendingCenterGrab)
                {
                    pendingCenterGrab = false;
                    TryGrab(pointer);
                }
            }

            if (heldCargo == null)
            {
                TryFindCargo(pointer, out CargoObject cargo, out _, out _);
                HoveredCargo = cargo;
                return;
            }

            float scroll = Mathf.Clamp(input.ScrollDelta, -maxScrollPerFrame, maxScrollPerFrame);
            if (carrier != null && input.AdjustCarryHeight)
                requestedCarryHeight = Mathf.Clamp(requestedCarryHeight + scroll * carryHeightPerScroll,
                    carryHeightRange.x, carryHeightRange.y);
            else
                depth = Mathf.Clamp(depth + scroll * depthPerScroll, minDepth, maxDepth);

            if (input.IsRotating)
            {
                float sensitivity = carrier == null ? mouseDegreesPerPixel : carryMouseDegreesPerPixel;
                if (carrier != null && input.IsPrecisionRotating)
                    sensitivity *= precisionRotationMultiplier;
                Vector2 delta = input.PointerDelta * sensitivity;
                if (carrier != null)
                    delta = Vector2.ClampMagnitude(delta, 35f);
                Quaternion yaw = Quaternion.AngleAxis(delta.x, viewCamera.transform.up);
                Quaternion pitch = Quaternion.AngleAxis(-delta.y, viewCamera.transform.right);
                targetRotation = yaw * pitch * targetRotation;
            }
            else
            {
                // 전환 프레임의 목표점은 유지하고 이후 화면 오프셋을 점차 없앤다.
                if (wasRotating)
                    screenOffset = targetScreenPosition - pointer;
                else
                    screenOffset = Vector2.MoveTowards(screenOffset, Vector2.zero,
                        cursorRecoveryPixelsPerSecond * Time.unscaledDeltaTime);
                targetScreenPosition = pointer + screenOffset;
            }

            float roll = input.RollDirection * rollDegreesPerSecond * Time.deltaTime;
            targetRotation = Quaternion.AngleAxis(roll, viewCamera.transform.forward) * targetRotation;
            wasRotating = input.IsRotating;
            Vector3 target = viewCamera.ScreenToWorldPoint(
                new Vector3(targetScreenPosition.x, targetScreenPosition.y, depth));
            if (carrier != null)
            {
                carryHeight = Mathf.MoveTowards(carryHeight, requestedCarryHeight, carryHeightSlew * Time.deltaTime);
                target += Vector3.up * carryHeight;
                Vector3 origin = viewCamera.transform.position;
                Vector3 offset = target - origin;
                Vector3 direction = offset.normalized;
                if (Physics.Raycast(origin, direction, out RaycastHit barrier, offset.magnitude + carryWallClearance,
                    blockingLayers, QueryTriggerInteraction.Ignore))
                {
                    float reach = barrier.distance - carryWallClearance;
                    if (reach < minDepth)
                    {
                        Release();
                        return;
                    }
                    target = origin + direction * reach;
                }
            }

            TargetPosition = target;
        }

        private void TurnQuarter(int direction)
        {
            if (carrier != null && heldCargo != null && CanGrab && direction != 0)
                targetRotation = Quaternion.AngleAxis(Mathf.Sign(direction) * 90f, Vector3.up) * targetRotation;
        }

        private bool TryFindCargo(Vector2 pointer, out CargoObject cargo, out RaycastHit hit, out float hitDepth)
        {
            cargo = null;
            hitDepth = 0f;
            Rect viewport = viewCamera.pixelRect;
            hit = default;
            if (!viewport.Contains(pointer) ||
                !Physics.Raycast(viewCamera.ScreenPointToRay(pointer), out hit, rayDistance,
                    cargoLayers.value | blockingLayers.value, QueryTriggerInteraction.Ignore) ||
                (cargoLayers.value & (1 << hit.collider.gameObject.layer)) == 0 ||
                hit.rigidbody == null ||
                !hit.rigidbody.TryGetComponent(out CargoObject candidate) || !candidate.CanGrab)
                return false;

            hitDepth = viewCamera.WorldToScreenPoint(hit.point).z;
            float nearest = carrier != null ? viewCamera.nearClipPlane + 0.05f : minDepth;
            if (hitDepth < nearest || hitDepth > maxDepth)
                return false;

            cargo = candidate;
            return true;
        }

        private float MassResponse(float massRatio, float influence) =>
            Mathf.Max(minimumMassResponse, Mathf.Pow(massRatio, -influence));

        private void FixedUpdate()
        {
            if (heldCargo == null)
                return;

            if (!heldCargo.CanGrab || viewCamera == null)
            {
                Release();
                return;
            }

            Rigidbody body = heldCargo.Body;
            float step = Time.fixedDeltaTime;
            bool firstPerson = carrier != null;
            if (firstPerson)
                appliedRotation = Quaternion.RotateTowards(appliedRotation, targetRotation, rotationTargetSlew * step);
            else
                appliedRotation = targetRotation;
            Vector3 centerOffset = Quaternion.Inverse(body.rotation) * (body.worldCenterOfMass - body.position);
            Vector3 targetCenter = TargetPosition + appliedRotation * (centerOffset - grabOffset);
            Vector3 positionError = targetCenter - body.worldCenterOfMass;
            Vector3 acceleration = firstPerson
                ? FirstPersonAcceleration(positionError, body.linearVelocity, step)
                : PointerAcceleration(positionError, body.linearVelocity, step);
            if (body.useGravity)
                acceleration -= Physics.gravity;
            body.AddForce(acceleration * body.mass, ForceMode.Force);

            Quaternion rotationError = appliedRotation * Quaternion.Inverse(body.rotation);
            rotationError.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;

            float angularGainScale = firstPerson ? Mathf.Lerp(1f, 0.62f, angularLoad) : rotationResponse;
            float angularSpeed = firstPerson ? Evaluate(carryAngularSpeedRange, angularLoad) : maxAngularSpeed * speedResponse;
            float torqueLimit = firstPerson ? Evaluate(carryAngularAccelerationRange, angularLoad) :
                maxAngularAcceleration * rotationResponse;
            Vector3 desiredAngularVelocity = Vector3.ClampMagnitude(
                axis * (angle * Mathf.Deg2Rad * rotationGain * angularGainScale), angularSpeed);
            float spinResponse = (1f - Mathf.Exp(-angularVelocityGain * angularGainScale * step)) / step;
            Vector3 angularAcceleration = (desiredAngularVelocity - body.angularVelocity) * spinResponse;
            body.AddTorque(Vector3.ClampMagnitude(angularAcceleration, torqueLimit), ForceMode.Acceleration);
        }

        private Vector3 FirstPersonAcceleration(Vector3 error, Vector3 velocity, float step)
        {
            // 1인칭은 별도 곡선을 사용한다. 기존 포인터용 질량 계수를 추가로 곱하지 않는다.
            Vector3 desired = Vector3.ClampMagnitude(error * Evaluate(carryPositionResponse, linearLoad),
                Evaluate(carrySpeedRange, linearLoad));
            Vector3 delta = desired - velocity;
            Vector2 limits = Vector3.Dot(delta, velocity) < 0f ? carryBrakingRange : carryAccelerationRange;
            float gain = (1f - Mathf.Exp(-Evaluate(carryVelocityResponse, linearLoad) * step)) / step;
            return Vector3.ClampMagnitude(delta * gain, Evaluate(limits, linearLoad));
        }

        private Vector3 PointerAcceleration(Vector3 positionError, Vector3 velocity, float step)
        {
            Vector3 up = Physics.gravity.sqrMagnitude > 0.0001f ? -Physics.gravity.normalized : Vector3.up;
            Vector3 verticalError = Vector3.Project(positionError, up);
            Vector3 desiredVelocity = Vector3.ClampMagnitude(
                ((positionError - verticalError) * movementResponse + verticalError * hoverResponse) * positionGain,
                maxSpeed * speedResponse);
            // 속도 오차에 지수 감쇠를 적용해 큰 게인에서도 한 스텝의 과보정을 막는다.
            float velocityResponse = (1f - Mathf.Exp(-velocityGain * movementResponse * step)) / step;
            float hoverVelocityResponse = (1f - Mathf.Exp(-velocityGain * hoverResponse * step)) / step;
            Vector3 velocityError = desiredVelocity - velocity;
            Vector3 verticalVelocityError = Vector3.Project(velocityError, up);
            Vector3 lateralAcceleration = (velocityError - verticalVelocityError) * velocityResponse;
            float verticalAcceleration = Mathf.Clamp(Vector3.Dot(verticalVelocityError, up) * hoverVelocityResponse,
                -maxAcceleration * hoverResponse, maxAcceleration * hoverResponse);
            return Vector3.ClampMagnitude(lateralAcceleration + up * verticalAcceleration, maxAcceleration * movementResponse);
        }

        private static float Evaluate(Vector2 range, float load) => Mathf.Lerp(range.x, range.y, load);

        public void SetGrabbingAllowed(bool allowed)
        {
            grabbingAllowed = allowed;
            if (!allowed)
            {
                HoveredCargo = null;
                Release();
            }
        }

        private void Release()
        {
            pendingCenterGrab = false;
            if (heldHealth != null)
                heldHealth.Destroyed -= OnHeldDestroyed;
            heldHealth = null;
            if (carrier != null)
                foreach (Collider part in carryContacts)
                    if (part != null)
                        Physics.IgnoreCollision(carrier, part, false);
            carryContacts.Clear();
            heldCargo = null;
            wasRotating = false;
            TargetPosition = default;
        }

        private void OnHeldDestroyed(CargoHealth _) => Release();

        private void OnDrawGizmosSelected()
        {
            if (!showGizmos || heldCargo == null)
                return;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(TargetPosition, 0.12f);
            Gizmos.DrawLine(heldCargo.Body.worldCenterOfMass, TargetPosition);
        }
    }
}
