using System;
using UnityEngine;

namespace ItWillFit
{
    public enum PortfolioJobState { Briefing, Working, Closing, Settling, Completed, Failed, PartiallyCompleted }
    public enum PortfolioOutcome { Delivered, TimeExpired, PlayerDown, ElevatorBroken, PartialDelivery, CargoLost }

    public readonly struct PortfolioSettlement
    {
        public readonly PortfolioOutcome Outcome;
        public readonly int Pay;
        public readonly int CargoLoss;
        public readonly int RepairCost;
        public readonly int DeliveredCount;
        public readonly int RequiredCount;
        public int Net => Pay - CargoLoss - RepairCost;

        public PortfolioSettlement(PortfolioOutcome outcome, int pay, int cargoLoss, int repairCost,
            int deliveredCount, int requiredCount)
        {
            Outcome = outcome;
            Pay = pay;
            CargoLoss = cargoLoss;
            RepairCost = repairCost;
            DeliveredCount = deliveredCount;
            RequiredCount = requiredCount;
        }
    }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(20)]
    public sealed class PortfolioJob : MonoBehaviour
    {
        [SerializeField] private PortfolioJobSettings settings;
        [SerializeField] private GameplayInput input;
        [SerializeField] private CargoGrabber grabber;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private ElevatorController elevator;
        [SerializeField] private ElevatorCondition condition;
        [SerializeField] private DeliveryValidator validator;

        private double elapsed;
        private float settlingTime;
        private float stableTime;
        private float resumeAt;

        public PortfolioJobState State { get; private set; }
        public PortfolioSettlement? Result { get; private set; }
        public int Loaded { get; private set; }
        public int Destroyed { get; private set; }
        public int Required => validator.RequiredCount;
        public float TimeRemaining => Mathf.Max(0f, settings.TimeLimit - (float)elapsed);
        public bool ScheduleClosing => elapsed >= settings.TimeLimit * settings.ClosingStart;
        public string Message { get; private set; } = "Click the game to start the shift.";
        public event Action<PortfolioSettlement> Finished;

        private void OnEnable()
        {
            input.DoorTogglePressed += RequestCompletion;
            elevator.StateChanged += OnDoorChanged;
        }

        private void OnDisable()
        {
            input.DoorTogglePressed -= RequestCompletion;
            elevator.StateChanged -= OnDoorChanged;
        }

        private void Start() => Debug.Log($"IT WILL FIT · Portfolio Alpha ready ({Application.version})");

        public void Begin()
        {
            if (State != PortfolioJobState.Briefing)
                return;
            State = PortfolioJobState.Working;
            Message = "Load every item, leave the car, and press F at the door.";
            elevator.AllowHandlingDuringMotion(true);
        }

        public void RequestCompletion()
        {
            if (State != PortfolioJobState.Working || Result.HasValue)
                return;
            if (!validator.PlayerIsOutside)
                Message = "Step completely outside the elevator.";
            else if (!elevator.IsDeliveryInRange)
                Message = "Move closer to the elevator entrance and press F.";
            else if (grabber.HeldCargo != null)
                Message = "Put down the cargo first.";
            else if (!ReadyToClose(validator.CountLoaded(), validator.CountDestroyed()))
                Message = "Load every remaining item fully inside the car.";
            else if (!elevator.TrySetTargetOpenRatio(0f))
                Message = "Wait for safety reopening, then press F again.";
            else
            {
                // 수동 배송은 즉시 0%를 지정하고 실제 이동은 기존 모터와 안전 검사에 맡긴다.
                elevator.AllowHandlingDuringMotion(false);
                State = PortfolioJobState.Closing;
                Message = "Manual closing for delivery.";
            }
        }

        private void FixedUpdate()
        {
            if (State == PortfolioJobState.Briefing && input.IsCursorCaptured)
                Begin();
            if (State == PortfolioJobState.Briefing || Result.HasValue)
                return;

            elapsed += Time.fixedDeltaTime;
            Loaded = validator.CountLoaded();
            int destroyedNow = validator.CountDestroyed();
            if (destroyedNow > Destroyed && State == PortfolioJobState.Working)
                Message = "Cargo destroyed. Deliver the remaining items for partial pay.";
            Destroyed = destroyedNow;
            if (playerHealth.IsDepleted)
                Finish(PortfolioOutcome.PlayerDown);
            else if (condition.IsBroken)
                Finish(PortfolioOutcome.ElevatorBroken);
            else if (TimeRemaining <= .0001f)
                Finish(PortfolioOutcome.TimeExpired);
            else if (Destroyed == Required)
                Finish(PortfolioOutcome.CargoLost);
            else if (State == PortfolioJobState.Closing || State == PortfolioJobState.Settling)
                CheckDelivery();
            // 수동 닫힘과 안정화 중에는 타이머만 진행하고 자동 목표를 쓰지 않는다.
            else if (State == PortfolioJobState.Working && elapsed >= resumeAt && !condition.HasUnclearedPinch)
                elevator.TrySetTargetOpenRatio(settings.ScheduledOpening((float)elapsed));
        }

        private bool ReadyToClose(int loaded, int destroyed) => loaded > 0 && loaded + destroyed == Required;

        private void CheckDelivery()
        {
            if (elevator.State == ElevatorDoorState.Blocked || !ReadyToClose(Loaded, Destroyed) || !validator.PlayerIsOutside)
            {
                Retry("Delivery interrupted. Clear the doorway and try again.");
                return;
            }

            if (elevator.State != ElevatorDoorState.Closed || elevator.ActualOpenRatio > .002f)
                return;
            if (State != PortfolioJobState.Settling)
            {
                State = PortfolioJobState.Settling;
                settlingTime = stableTime = 0f;
                Message = "Checking that the cargo has settled.";
            }

            settlingTime += Time.fixedDeltaTime;
            stableTime = validator.CargoIsStable() ? stableTime + Time.fixedDeltaTime : 0f;
            if (stableTime >= 1f)
                Finish(Destroyed == 0 ? PortfolioOutcome.Delivered : PortfolioOutcome.PartialDelivery);
            else if (settlingTime >= 3f)
                Retry("Cargo is still moving. Reposition it and retry.");
        }

        private void OnDoorChanged(ElevatorDoorState state)
        {
            if (state == ElevatorDoorState.Blocked)
            {
                resumeAt = (float)elapsed + 3f;
                Message = "Door blocked. Clear the doorway.";
            }
        }

        private void Retry(string message)
        {
            State = PortfolioJobState.Working;
            Message = message;
            resumeAt = (float)elapsed + 3f;
            elevator.AllowHandlingDuringMotion(true);
            elevator.TrySetTargetOpenRatio(1f);
        }

        private void Finish(PortfolioOutcome outcome)
        {
            bool delivered = outcome == PortfolioOutcome.Delivered || outcome == PortfolioOutcome.PartialDelivery;
            int pay = delivered ? settings.BasePay * Loaded / Required : 0;
            var result = new PortfolioSettlement(outcome, pay, validator.CalculateCargoLoss(), condition.RepairCost,
                delivered ? Loaded : 0, Required);
            Result = result;
            State = outcome == PortfolioOutcome.PartialDelivery ? PortfolioJobState.PartiallyCompleted :
                delivered ? PortfolioJobState.Completed : PortfolioJobState.Failed;
            elevator.AllowHandlingDuringMotion(false);
            input.SetGameplayEnabled(false);
            grabber.SetGrabbingAllowed(false);
            if (!delivered)
                elevator.TrySetTargetOpenRatio(outcome == PortfolioOutcome.TimeExpired && validator.PlayerIsOutside ? 0f : 1f);
            Finished?.Invoke(result);
        }
    }
}
