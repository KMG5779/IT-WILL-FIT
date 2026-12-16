using System;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    public sealed class ElevatorController : MonoBehaviour
    {
        [SerializeField] private GameplayInput input;
        [SerializeField] private bool manualInput = true;
        [SerializeField] private CargoGrabber grabber;
        [SerializeField] private ElevatorDoor leftDoor;
        [SerializeField] private ElevatorDoor rightDoor;
        [SerializeField] private Transform interactionOrigin;
        [SerializeField] private Transform interactionPoint;
        [SerializeField] private BoxCollider interiorInteractionZone;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField, Min(0f)] private float interactionRange = 2.5f;
        [SerializeField, Min(0.05f)] private float doorSpeed = 1.5f;
        [SerializeField, Min(0.02f)] private float obstructionTimeout = 0.65f;
        [SerializeField, Min(0f)] private float reopenDelay = 0.45f;

        private float obstructionTime;
        private float reopenRemaining;
        private bool closingAttempt;
        private bool reopeningForSafety;
        private bool handlingDuringMotion;

        public ElevatorDoorState State { get; private set; } = ElevatorDoorState.Open;
        public float TargetOpenRatio { get; private set; } = 1f;
        public float ActualOpenRatio => leftDoor != null && rightDoor != null
            ? (leftDoor.ActualOpenRatio + rightDoor.ActualOpenRatio) * 0.5f
            : 1f;
        public event Action<ElevatorDoorState> StateChanged;
        public event Action<Collider, Collider, Collider, Collider> CargoBlocked;

        private void OnEnable()
        {
            if (manualInput && input != null)
                input.DoorTogglePressed += RequestFromInput;
            RefreshHandling();
        }

        private void OnDisable()
        {
            if (manualInput && input != null)
                input.DoorTogglePressed -= RequestFromInput;
            if (grabber != null)
                grabber.SetGrabbingAllowed(false);
        }

        public bool IsInteractionInRange => interactionOrigin == null ||
            (interactionPoint != null &&
             (interactionOrigin.position - interactionPoint.position).sqrMagnitude <= interactionRange * interactionRange) ||
            IsInsideInteractionZone();

        // 배송 요청은 출입구 양끝에서도 받는다. 기존 프로토타입의 토글 범위는 유지한다.
        public bool IsDeliveryInRange
        {
            get
            {
                if (IsInteractionInRange)
                    return true;
                if (interactionPoint == null || interiorInteractionZone == null)
                    return false;

                Vector3 origin = interactionOrigin.position;
                Transform zone = interiorInteractionZone.transform;
                float localX = zone.InverseTransformPoint(origin).x - interiorInteractionZone.center.x;
                float depth = Vector3.Dot(origin - interactionPoint.position, interactionPoint.forward);
                return Mathf.Abs(localX) <= interiorInteractionZone.size.x * .5f &&
                    Mathf.Abs(depth) <= interactionRange;
            }
        }

        private bool IsInsideInteractionZone()
        {
            if (interiorInteractionZone == null || interactionOrigin == null)
                return false;

            Vector3 local = interiorInteractionZone.transform.InverseTransformPoint(interactionOrigin.position);
            return new Bounds(interiorInteractionZone.center, interiorInteractionZone.size).Contains(local);
        }

        private void RequestFromInput()
        {
            if (IsInteractionInRange)
                RequestToggle();
        }

        public void RequestToggle()
        {
            if (playerHealth != null && playerHealth.IsDepleted)
                return;

            switch (State)
            {
                case ElevatorDoorState.Open:
                    TrySetTargetOpenRatio(0f);
                    break;
                case ElevatorDoorState.Closing:
                case ElevatorDoorState.Closed:
                case ElevatorDoorState.PartiallyOpen:
                    TrySetTargetOpenRatio(1f);
                    break;
            }
        }

        // 위치 목표만 전달한다. 안전 재개방 중에는 외부 목표가 개입할 수 없다.
        public bool TrySetTargetOpenRatio(float openRatio)
        {
            if (reopeningForSafety || leftDoor == null || rightDoor == null || !float.IsFinite(openRatio))
                return false;

            SetMotionTarget(Mathf.Clamp01(openRatio));
            return true;
        }

        private void SetMotionTarget(float openRatio)
        {
            if (TargetOpenRatio == openRatio)
                return;

            bool closing = openRatio < leftDoor.ActualOpenRatio || openRatio < rightDoor.ActualOpenRatio;
            if (closing && !closingAttempt)
            {
                obstructionTime = 0f;
                leftDoor.ResetPush();
                rightDoor.ResetPush();
            }

            // 닫힘 중 목표를 갱신하거나 중간 위치에 도착해도 같은 시도의 한도를 유지한다.
            closingAttempt = closing;
            TargetOpenRatio = openRatio;
            SetState(closing ? ElevatorDoorState.Closing : ElevatorDoorState.Opening);
        }

        private void FixedUpdate()
        {
            if (State == ElevatorDoorState.Blocked)
            {
                reopenRemaining -= Time.fixedDeltaTime;
                if (reopenRemaining <= 0f)
                    SetMotionTarget(1f);
                return;
            }

            if (State != ElevatorDoorState.Opening && State != ElevatorDoorState.Closing)
                return;

            float step = doorSpeed * Time.fixedDeltaTime;
            bool leftDone = leftDoor.MoveStep(TargetOpenRatio, step, out bool leftObstructed, out Collider leftCargo);
            bool rightDone = rightDoor.MoveStep(TargetOpenRatio, step, out bool rightObstructed, out Collider rightCargo);
            if (leftDone && rightDone)
            {
                reopeningForSafety = false;
                SetState(TargetOpenRatio == 1f ? ElevatorDoorState.Open :
                    TargetOpenRatio == 0f ? ElevatorDoorState.Closed : ElevatorDoorState.PartiallyOpen);
            }
            else if (leftObstructed || rightObstructed)
            {
                obstructionTime += Time.fixedDeltaTime;
                if (obstructionTime >= obstructionTimeout)
                {
                    reopeningForSafety = true;
                    reopenRemaining = reopenDelay;
                    SetState(ElevatorDoorState.Blocked);
                    if (leftCargo != null || rightCargo != null)
                        CargoBlocked?.Invoke(leftCargo, leftDoor.Panel, rightCargo, rightDoor.Panel);
                }
            }
        }

        public void AllowHandlingDuringMotion(bool allow)
        {
            handlingDuringMotion = allow;
            RefreshHandling();
        }

        private void RefreshHandling()
        {
            if (grabber != null)
                grabber.SetGrabbingAllowed(State == ElevatorDoorState.Open ||
                    (handlingDuringMotion && State != ElevatorDoorState.Closed));
        }

        private void SetState(ElevatorDoorState state)
        {
            if (State == state)
                return;

            State = state;
            RefreshHandling();
            StateChanged?.Invoke(state);
        }
    }
}
