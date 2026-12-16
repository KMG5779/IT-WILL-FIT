using System.Collections.Generic;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(5)]
    public sealed class FirstPersonMover : MonoBehaviour
    {
        [SerializeField] private GameplayInput input;
        [SerializeField] private CargoGrabber grabber;
        [SerializeField] private Camera eyes;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerStamina stamina;
        [SerializeField] private PlayerDamageHandler damageHandler;
        [SerializeField, Min(0f)] private float walkSpeed = 3f;
        [SerializeField, Min(0f)] private float sprintSpeed = 5f;
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
        [SerializeField, Range(1f, 89f)] private float pitchLimit = 80f;
        [SerializeField, Range(40f, 100f)] private float fieldOfView = 70f;
        [SerializeField, Range(0.2f, 1f)] private float heavyCarrySpeed = 0.62f;
        [SerializeField, Min(1f)] private float heavyCarryMass = 28f;
        [SerializeField, Min(0.1f)] private float lightCarryMass = 1.5f;
        [SerializeField, Range(0.2f, 1f)] private float lightCarrySprint = 0.98f;
        [SerializeField, Range(0.2f, 1f)] private float heavyCarrySprint = 0.46f;
        [SerializeField, Min(0.6f)] private float crouchedHeight = 1.05f;
        [SerializeField, Min(0f)] private float crouchedEyeHeight = 0.88f;
        [SerializeField, Range(0.1f, 1f)] private float crouchSpeed = 0.55f;
        [SerializeField, Min(0.1f)] private float eyeHeightSpeed = 4.5f;
        [SerializeField, Min(0f)] private float cargoPushForce = 55f;
        [SerializeField, Min(0f)] private float cargoPushSpeed = 1.2f;

        private CharacterController controller;
        private float pitch;
        private float verticalSpeed;
        private float standingHeight;
        private Vector3 standingCenter;
        private float standingEyeHeight;
        private Collider[] overheadHits = new Collider[8];
        private readonly Dictionary<Rigidbody, Vector3> cargoContacts = new();
        private Vector3 previousPlanarVelocity;
        private Vector3 earlierPlanarVelocity;
        private Vector3 requestedPlanarVelocity;
        private float heavyCarryAssistance;

        public bool IsCrouched { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            standingHeight = controller.height;
            standingCenter = controller.center;
            standingEyeHeight = eyes.transform.localPosition.y;
            eyes.fieldOfView = fieldOfView;
            pitch = Mathf.DeltaAngle(0f, eyes.transform.localEulerAngles.x);
        }

        private void OnEnable()
        {
            if (health != null)
                health.Depleted += OnDepleted;
        }

        private void OnDisable()
        {
            if (health != null)
                health.Depleted -= OnDepleted;
        }

        private void OnDepleted(PlayerImpact impact)
        {
            grabber.SetGrabbingAllowed(false);
            cargoContacts.Clear();
            requestedPlanarVelocity = previousPlanarVelocity = earlierPlanarVelocity = Vector3.zero;
        }

        private bool CanMove => input.IsCursorCaptured && (health == null || !health.IsDepleted);

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (CanMove)
                damageHandler?.ReportControllerHit(hit, requestedPlanarVelocity, previousPlanarVelocity, earlierPlanarVelocity);
            Rigidbody body = hit.rigidbody;
            if (!CanMove || input.MoveAxis.sqrMagnitude < 0.01f || hit.normal.y > 0.55f ||
                body == null || body.isKinematic || !body.TryGetComponent(out CargoObject cargo) ||
                cargo == grabber.HeldCargo)
                return;

            Vector3 direction = Vector3.ProjectOnPlane(hit.moveDirection, Vector3.up).normalized;
            if (Vector3.Dot(direction, hit.normal) < -0.1f)
                cargoContacts[body] = direction;
        }

        private void FixedUpdate()
        {
            if (CanMove && input.MoveAxis.sqrMagnitude > 0.01f)
                foreach (var contact in cargoContacts)
                {
                    Rigidbody body = contact.Key;
                    if (body == null || body.isKinematic || body == grabber.HeldCargo?.Body)
                        continue;

                    float speedError = cargoPushSpeed - Vector3.Dot(body.linearVelocity, contact.Value);
                    if (speedError > 0f)
                        body.AddForce(contact.Value * Mathf.Min(cargoPushForce,
                            speedError * body.mass / Time.fixedDeltaTime), ForceMode.Force);
                }

            cargoContacts.Clear();
        }

        private void Update()
        {
            if (CanMove)
                UpdateStance(input.IsCrouching);

            Vector3 eyePosition = eyes.transform.localPosition;
            eyePosition.y = Mathf.MoveTowards(eyePosition.y, IsCrouched ? crouchedEyeHeight : standingEyeHeight,
                eyeHeightSpeed * Time.deltaTime);
            eyes.transform.localPosition = eyePosition;

            Vector3 movement = Vector3.zero;
            bool sprinting = false;
            CargoObject carried = grabber.HeldCargo;
            if (CanMove)
            {
                if (!input.IsRotating || grabber.HeldCargo == null)
                {
                    Vector2 look = input.PointerDelta * mouseSensitivity;
                    transform.Rotate(0f, look.x, 0f);
                    pitch = Mathf.Clamp(pitch - look.y, -pitchLimit, pitchLimit);
                    eyes.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }

                Vector2 axis = input.MoveAxis;
                sprinting = input.IsSprinting && !IsCrouched &&
                    (stamina == null || !stamina.IsExhausted) && (carried == null || !input.IsRotating);
                movement = (transform.right * axis.x + transform.forward * axis.y) *
                    GetMoveSpeed(carried, sprinting);
            }

            if (controller.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -2f;
            verticalSpeed += Physics.gravity.y * Time.deltaTime;
            Vector3 before = transform.position;
            requestedPlanarVelocity = movement;
            var collision = controller.Move((movement + Vector3.up * verticalSpeed) * Time.deltaTime);
            earlierPlanarVelocity = previousPlanarVelocity;
            previousPlanarVelocity = Time.deltaTime > 0f
                ? Vector3.ProjectOnPlane(transform.position - before, Vector3.up) / Time.deltaTime
                : Vector3.zero;
            float actualSpeed = previousPlanarVelocity.magnitude;
            if (stamina != null && (health == null || !health.IsDepleted))
                stamina.Advance(Time.deltaTime, actualSpeed > .10f, sprinting && actualSpeed > GetMoveSpeed(carried, false) * 1.03f,
                    carried != null, CarryLoad(carried));
            if ((collision & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;
        }

        public float GetMoveSpeed(CargoObject carried, bool sprinting)
        {
            sprinting &= stamina == null || !stamina.IsExhausted;
            float walking = IsCrouched ? walkSpeed * crouchSpeed : walkSpeed;
            if (carried == null)
                return sprinting && !IsCrouched ? sprintSpeed : walking;

            float load = CarryLoad(carried);
            float movementLoad = load * (1f - heavyCarryAssistance);
            walking *= Mathf.Lerp(1f, heavyCarrySpeed, movementLoad);
            if (stamina != null)
                walking *= stamina.CarrySpeedMultiplier(load);
            return sprinting && !IsCrouched
                ? Mathf.Max(walking, sprintSpeed * Mathf.Lerp(lightCarrySprint, heavyCarrySprint, movementLoad))
                : walking;
        }

        public void SetHeavyCarryAssistance(float assistance) =>
            heavyCarryAssistance = Mathf.Clamp01(assistance);

        private float CarryLoad(CargoObject carried) => carried == null ? 0f :
            Mathf.Sqrt(Mathf.InverseLerp(lightCarryMass, heavyCarryMass, carried.Body.mass));

        private void UpdateStance(bool requested)
        {
            if (IsCrouched == requested || (!requested && HeadroomBlocked()))
                return;

            float height = requested ? Mathf.Clamp(crouchedHeight, controller.radius * 2f, standingHeight) : standingHeight;
            controller.height = height;
            controller.center = standingCenter + Vector3.up * ((height - standingHeight) * 0.5f);
            IsCrouched = requested;
        }

        private bool HeadroomBlocked()
        {
            // 현재 캡슐에서 늘어나는 윗부분만 검사한다. 바닥과 자신의 캡슐은 판정에서 제외한다.
            Vector3 scale = transform.lossyScale;
            float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float heightScale = Mathf.Abs(scale.y);
            Vector3 currentTop = transform.TransformPoint(controller.center) +
                transform.up * Mathf.Max(0f, controller.height * heightScale * 0.5f - radius);
            Vector3 standingTop = transform.TransformPoint(standingCenter) +
                transform.up * Mathf.Max(0f, standingHeight * heightScale * 0.5f - radius);
            float queryRadius = Mathf.Max(0.01f, radius - controller.skinWidth * 0.5f);
            int count;
            while ((count = Physics.OverlapCapsuleNonAlloc(currentTop, standingTop, queryRadius, overheadHits,
                ~0, QueryTriggerInteraction.Ignore)) == overheadHits.Length)
                System.Array.Resize(ref overheadHits, overheadHits.Length * 2);
            for (int i = 0; i < count; i++)
                if (overheadHits[i] != controller)
                    return true;
            return false;
        }
    }
}
