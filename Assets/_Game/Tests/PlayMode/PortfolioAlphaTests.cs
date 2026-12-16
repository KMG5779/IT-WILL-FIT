using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace ItWillFit.Tests
{
#if UNITY_EDITOR
    public sealed class PortfolioAlphaTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/PortfolioAlpha.unity";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private DeliveryJobController job;
        private ElevatorController elevator;
        private ElevatorCondition condition;
        private DeliveryValidator validator;
        private CharacterController player;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            job = Object.FindFirstObjectByType<DeliveryJobController>();
            elevator = Object.FindFirstObjectByType<ElevatorController>();
            condition = Object.FindFirstObjectByType<ElevatorCondition>();
            validator = Object.FindFirstObjectByType<DeliveryValidator>();
            player = Object.FindFirstObjectByType<CharacterController>();
            Assert.That(job, Is.Not.Null);
            Assert.That(job.Required, Is.EqualTo(6));
        }

        [UnityTest]
        public IEnumerator SixDynamicItemsCanBeDeliveredAndRestartResetsTheShift()
        {
            job.Begin();
            Put("Desk", -1.33f, 1.78f);
            Put("Refrigerator", 1.56f, 1.72f);
            Put("02 LargeBox", -1.57f, .54f);
            Put("03 Drum", -.48f, .57f);
            Put("04 Dumbbell", .60f, .59f);
            CargoObject box = Put("01 SmallBox", 1.56f, -.05f);
            Assert.That(validator.CountLoaded(), Is.EqualTo(5), "문까지 돌출된 박스는 미적재");
            Put("01 SmallBox", 1.56f, .58f);
            WarpPlayer(new Vector3(0f, .04f, 1.2f));
            Assert.That(validator.PlayerIsOutside, Is.False);
            job.RequestCompletion();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Working));

            WarpPlayer(new Vector3(0f, .04f, -1.3f));
            yield return new WaitForSeconds(.8f);
            Assert.That(validator.CountLoaded(), Is.EqualTo(6));
            var cargoHealth = box.GetComponent<CargoHealth>();
            cargoHealth.ApplyDamage(5);
            int loss = validator.CalculateCargoLoss();
            int resultEvents = 0;
            job.Finished += _ => resultEvents++;
            job.RequestCompletion();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Closing));
            Assert.That(job.Result.HasValue, Is.False);
            yield return WaitFor(() => job.State == DeliveryJobState.Settling);
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Closed));
            Assert.That(job.Result.HasValue, Is.False);
            yield return WaitFor(() => job.Result.HasValue);
            DeliverySettlement result = job.Result.Value;
            Assert.That(result.Outcome, Is.EqualTo(DeliveryOutcome.Delivered));
            Assert.That(result.Pay, Is.EqualTo(300));
            Assert.That(result.CargoLoss, Is.EqualTo(loss).And.GreaterThan(0));
            Assert.That(result.Net, Is.EqualTo(300 - loss));
            Assert.That(resultEvents, Is.EqualTo(1));
            Assert.That(GameObject.Find("Delivery results"), Is.Not.Null);
            job.RequestCompletion();
            Assert.That(resultEvents, Is.EqualTo(1));

            yield return RestartShift();
        }

        private IEnumerator RestartShift()
        {
            var oldScene = job.gameObject.scene.handle;
            var preferences = InputSystem.settings;
            var background = preferences.backgroundBehavior;
            var focus = preferences.editorInputBehaviorInPlayMode;
            preferences.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            preferences.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                var input = Object.FindFirstObjectByType<GameplayInput>();
                input.enabled = false;
                typeof(GameplayInput).GetField("hasFocus", Private).SetValue(input, true);
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                InputSystem.Update();
                typeof(GameplayInput).GetMethod("Update", Private).Invoke(input, null);
                yield return WaitFor(() => SceneManager.GetActiveScene().handle != oldScene);
                yield return null;
                var restarted = Object.FindFirstObjectByType<DeliveryJobController>();
                Assert.That(restarted.State, Is.EqualTo(DeliveryJobState.Briefing));
                Assert.That(restarted.Result.HasValue, Is.False);
                Assert.That(restarted.TimeRemaining, Is.EqualTo(120f));
                var resetDoor = Object.FindFirstObjectByType<ElevatorController>();
                Assert.That(resetDoor.State, Is.EqualTo(ElevatorDoorState.Open));
                Assert.That(resetDoor.TargetOpenRatio, Is.EqualTo(1f));
                Assert.That(resetDoor.ActualOpenRatio, Is.EqualTo(1f).Within(.001f));
                Assert.That(restarted.ScheduleClosing, Is.False);
                Assert.That(Object.FindFirstObjectByType<ElevatorCondition>().CurrentHp, Is.EqualTo(100));
                Assert.That(Object.FindFirstObjectByType<PlayerHealth>().CurrentHp, Is.EqualTo(40));
                Assert.That(Object.FindFirstObjectByType<PlayerStamina>().Current, Is.EqualTo(40f));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                preferences.backgroundBehavior = background;
                preferences.editorInputBehaviorInPlayMode = focus;
            }
        }

        [UnityTest]
        public IEnumerator ScheduleMovesThePhysicalDoorAndTimeoutSettlesOnce()
        {
            job.Begin();
            Assert.That(job.TimeRemaining, Is.EqualTo(120f).Within(.05f));
            var settings = (DeliveryJobSettings)typeof(DeliveryJobController).GetField("settings", Private).GetValue(job);
            Assert.That(settings.ScheduledOpening(72f), Is.EqualTo(1f).Within(.0001f));
            Assert.That(settings.ScheduledOpening(96f), Is.EqualTo(.5f).Within(.0001f));
            Assert.That(settings.ScheduledOpening(120f), Is.Zero);
            SetElapsed(71.9);
            yield return new WaitForFixedUpdate();
            Assert.That(job.ScheduleClosing, Is.False);
            Assert.That(elevator.TargetOpenRatio, Is.EqualTo(1f));
            SetElapsed(72.1);
            yield return new WaitForFixedUpdate();
            Assert.That(job.ScheduleClosing, Is.True);
            Assert.That(elevator.TargetOpenRatio, Is.LessThan(1f).And.GreaterThan(.99f));
            SetElapsed(96);
            yield return new WaitForSeconds(1f);
            Assert.That(elevator.TargetOpenRatio, Is.EqualTo(.5f).Within(.03f));
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(.5f).Within(.03f));

            int events = 0;
            job.Finished += _ => events++;
            SetElapsed(119.97);
            yield return WaitFor(() => job.Result.HasValue);
            Assert.That(job.Result.Value.Outcome, Is.EqualTo(DeliveryOutcome.TimeExpired));
            Assert.That(job.Result.Value.Pay, Is.Zero);
            Assert.That(elevator.TargetOpenRatio, Is.Zero);
            yield return new WaitForFixedUpdate();
            Assert.That(events, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DestroyedManifestEntryCostsFullValueAndAllowsOnlyPartialDelivery()
        {
            job.Begin();
            CargoHealth destroyed = GameObject.Find("01 SmallBox").GetComponent<CargoHealth>();
            destroyed.ApplyDamage(destroyed.MaxHp);
            int loss = destroyed.InitialValue;
            Put("Desk", -1.33f, 1.78f);
            Put("Refrigerator", 1.56f, 1.72f);
            Put("02 LargeBox", -1.57f, .54f);
            Put("03 Drum", -.48f, .57f);
            WarpPlayer(new Vector3(0f, .04f, -1.3f));
            yield return new WaitForSeconds(.6f);
            job.RequestCompletion();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Working), "살아 있는 미적재 화물이 남아 있다");
            Put("04 Dumbbell", .60f, .59f);
            yield return new WaitForSeconds(.65f);
            Assert.That(job.Loaded, Is.EqualTo(5));
            Assert.That(job.Destroyed, Is.EqualTo(1));
            Assert.That(job.Required, Is.EqualTo(6));
            Assert.That(validator.CalculateCargoLoss(), Is.EqualTo(loss));
            job.RequestCompletion();
            yield return WaitFor(() => job.Result.HasValue);
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.PartiallyCompleted));
            DeliverySettlement result = job.Result.Value;
            Assert.That(result.Outcome, Is.EqualTo(DeliveryOutcome.PartialDelivery));
            Assert.That(result.DeliveredCount, Is.EqualTo(5));
            Assert.That(result.RequiredCount, Is.EqualTo(6));
            Assert.That(result.Pay, Is.EqualTo(250));
            Assert.That(result.CargoLoss, Is.EqualTo(loss));
            yield return RestartShift();
            CargoHealth restored = GameObject.Find("01 SmallBox").GetComponent<CargoHealth>();
            Assert.That(restored.CurrentHp, Is.EqualTo(restored.MaxHp));
            Assert.That(restored.TotalLoss, Is.Zero);
            Assert.That(restored.GetComponent<CargoObject>().CanGrab, Is.True);
        }

        [Test]
        public void TrainingStatsLeaveAPracticalExhaustedCarryAndRecoverAtTenStamina()
        {
            var health = player.GetComponent<PlayerHealth>();
            var stamina = player.GetComponent<PlayerStamina>();
            var mover = player.GetComponent<FirstPersonMover>();
            var fridge = GameObject.Find("Refrigerator").GetComponent<CargoObject>();
            Assert.That(health.MaxHp, Is.EqualTo(40));
            Assert.That(health.CurrentHp, Is.EqualTo(40));
            Assert.That(stamina.Maximum, Is.EqualTo(40f));
            Assert.That(stamina.Current, Is.EqualTo(40f));
            Assert.That(mover.GetMoveSpeed(null, false), Is.EqualTo(2.8f));
            Assert.That(mover.GetMoveSpeed(null, true), Is.EqualTo(4.5f));

            stamina.Advance(2.5f, true, true, true, 1f);
            Assert.That(stamina.IsExhausted, Is.True);
            Assert.That(mover.GetMoveSpeed(null, true), Is.EqualTo(2.8f));
            Assert.That(mover.GetMoveSpeed(fridge, true), Is.EqualTo(2.8f * .62f * .75f).Within(.001f));
            stamina.Advance(.65f, false, false, false, 0f);
            Assert.That(stamina.Current, Is.EqualTo(9.75f).Within(.001f));
            Assert.That(stamina.IsExhausted, Is.True);
            stamina.Advance(.02f, false, false, false, 0f);
            Assert.That(stamina.Current, Is.GreaterThan(10f));
            Assert.That(stamina.IsExhausted, Is.False);
            Assert.That(mover.GetMoveSpeed(null, true), Is.EqualTo(4.5f));
        }

        [UnityTest]
        public IEnumerator TrainingLayoutCanBeCarriedInTimeWithTheReducedStats()
        {
            var input = Object.FindFirstObjectByType<GameplayInput>();
            var mover = player.GetComponent<FirstPersonMover>();
            var grabber = Object.FindFirstObjectByType<CargoGrabber>();
            Camera camera = Camera.main;
            input.enabled = false;
            SetInput(input, nameof(GameplayInput.IsCursorCaptured), true);
            SetInput(input, nameof(GameplayInput.HasPointer), true);
            mover.transform.rotation = Quaternion.identity;
            job.Begin();

            var route = new[]
            {
                (Name: "Refrigerator", X: -1.45f, Z: 1.75f),
                (Name: "Desk", X: 1.28f, Z: 1.80f),
                (Name: "01 SmallBox", X: -1.57f, Z: .78f),
                (Name: "02 LargeBox", X: -.58f, Z: .75f),
                (Name: "03 Drum", X: .45f, Z: .8f),
                (Name: "04 Dumbbell", X: 1.50f, Z: .9f)
            };
            int loaded = 0;
            foreach (var delivery in route)
            {
                var cargo = GameObject.Find(delivery.Name).GetComponent<CargoObject>();
                Vector3 pickup = cargo.Body.position;
                yield return WalkTo(input, player.transform.position.x, -6.55f);
                yield return WalkTo(input, pickup.x, -6.55f);
                yield return WalkTo(input, pickup.x, pickup.z - 1.5f);

                var part = (Collider)typeof(CargoObject).GetField("selectionCollider", Private).GetValue(cargo);
                Vector3 aim = part.bounds.center - camera.transform.position;
                float pitch = -Mathf.Atan2(aim.y, aim.z) * Mathf.Rad2Deg;
                typeof(FirstPersonMover).GetField("pitch", Private).SetValue(mover, pitch);
                camera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                typeof(CargoGrabber).GetMethod("TryGrab", Private).Invoke(grabber, new object[] { camera.pixelRect.center });
                Assert.That(grabber.HeldCargo, Is.SameAs(cargo), delivery.Name);
                yield return AdjustCarryHeight(input, 2f);

                // 실제 운반 입력과 물리 추종으로만 적재한다. 초기 화물이나 플레이어를 순간이동하지 않는다.
                float pickupLane = player.transform.position.z;
                float lead = cargo.Body.position.z - pickupLane;
                yield return WalkTo(input, delivery.X, pickupLane);
                yield return WalkTo(input, delivery.X, delivery.Z - lead);
                yield return new WaitForSeconds(.35f);
                float shortfall = delivery.Z - cargo.Body.position.z;
                if (Mathf.Abs(shortfall) > .12f)
                {
                    yield return WalkTo(input, delivery.X, player.transform.position.z + shortfall);
                    yield return new WaitForSeconds(.35f);
                }
                Assert.That(grabber.HeldCargo, Is.SameAs(cargo), delivery.Name);
                var parts = cargo.GetComponentsInChildren<Collider>();
                for (int step = 0; step < 6 && LowestPoint(parts) > .12f; step++)
                    yield return AdjustCarryHeight(input, -.75f);
                typeof(CargoGrabber).GetMethod("Release", Private).Invoke(grabber, null);
                yield return new WaitForSeconds(1f);
                loaded++;
                Debug.Log($"Balance route {delivery.Name}: cargo={cargo.Body.position:F2}, time left={job.TimeRemaining:F1}");
                Assert.That(validator.CountLoaded(), Is.EqualTo(loaded), delivery.Name);
            }

            yield return WalkTo(input, player.transform.position.x, -1.3f);
            float settleDeadline = Time.time + 8f;
            while (!validator.CargoIsStable() && Time.time < settleDeadline)
                yield return null;
            job.RequestCompletion();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Closing),
                $"{job.Message} | loaded {validator.CountLoaded()}, player {player.transform.position:F2}");
            yield return WaitFor(() => job.Result.HasValue || job.State == DeliveryJobState.Working);
            if (!job.Result.HasValue)
                foreach (var delivery in route)
                {
                    var body = GameObject.Find(delivery.Name).GetComponent<Rigidbody>();
                    Debug.Log($"Balance settle {delivery.Name}: speed={body.linearVelocity.magnitude:F3}, spin={body.angularVelocity.magnitude:F3}, sleeping={body.IsSleeping()}");
                }
            Assert.That(job.Result.HasValue, Is.True, $"{job.Message} | loaded {validator.CountLoaded()}");
            Assert.That(job.Result.Value.Outcome, Is.EqualTo(DeliveryOutcome.Delivered));
            Assert.That(job.TimeRemaining, Is.Positive);
            Debug.Log($"Balance route completed at {120f - job.TimeRemaining:F1}s; " +
                $"HP {player.GetComponent<PlayerHealth>().CurrentHp}, stamina {player.GetComponent<PlayerStamina>().Current:F1}");
        }

        private static float LowestPoint(Collider[] parts)
        {
            float lowest = float.PositiveInfinity;
            foreach (Collider part in parts)
                if (part.enabled && !part.isTrigger)
                    lowest = Mathf.Min(lowest, part.bounds.min.y);
            return lowest;
        }

        private static IEnumerator AdjustCarryHeight(GameplayInput input, float scroll)
        {
            SetInput(input, nameof(GameplayInput.AdjustCarryHeight), true);
            SetInput(input, nameof(GameplayInput.ScrollDelta), scroll);
            yield return null;
            SetInput(input, nameof(GameplayInput.ScrollDelta), 0f);
            SetInput(input, nameof(GameplayInput.AdjustCarryHeight), false);
            yield return new WaitForSeconds(.25f);
        }

        private IEnumerator WalkTo(GameplayInput input, float x, float z)
        {
            float deadline = Time.time + 13f;
            Vector2 target = new(x, z);
            Vector2 Delta()
            {
                Vector3 position = player.transform.position;
                return target - new Vector2(position.x, position.z);
            }
            while (Delta().sqrMagnitude > .07f * .07f && Time.time < deadline)
            {
                SetInput(input, nameof(GameplayInput.MoveAxis), Vector2.ClampMagnitude(Delta() * 2.7f, 1f));
                yield return null;
            }
            SetInput(input, nameof(GameplayInput.MoveAxis), Vector2.zero);
            Assert.That(Delta().magnitude, Is.LessThan(.08f), $"이동 경로 {target}");
        }

        private static void SetInput(GameplayInput input, string property, object value) =>
            typeof(GameplayInput).GetProperty(property).SetValue(input, value);

        [UnityTest]
        public IEnumerator TheSameCompoundPinchChargesOnceUntilCargoClearsTheDoorway()
        {
            CargoObject fridge = Put("Refrigerator", 0f, -.10f);
            var health = fridge.GetComponent<CargoHealth>();
            int startingHp = health.CurrentHp;
            Assert.That(fridge.GetComponentsInChildren<Collider>().Length, Is.GreaterThan(1));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(elevator.TrySetTargetOpenRatio(0f), Is.True);
                yield return WaitFor(() => elevator.State == ElevatorDoorState.Blocked);
                Assert.That(health.CurrentHp, Is.EqualTo(startingHp - 12));
                Assert.That(condition.CurrentHp, Is.EqualTo(85));
                Assert.That(condition.RepairCost, Is.EqualTo(45));
                yield return WaitFor(() => elevator.State == ElevatorDoorState.Open);
            }

            Put("Refrigerator", 0f, 1.4f);
            yield return WaitFor(() => !condition.HasUnclearedPinch);
            Put("Refrigerator", 0f, -.10f);
            Assert.That(elevator.TrySetTargetOpenRatio(0f), Is.True);
            yield return WaitFor(() => elevator.State == ElevatorDoorState.Blocked);
            Assert.That(health.CurrentHp, Is.EqualTo(startingHp - 24));
            Assert.That(condition.RepairCost, Is.EqualTo(90));
        }

        private IEnumerator PrepareDelivery(float x = 0f)
        {
            job.Begin();
            Put("Desk", -1.33f, 1.78f);
            Put("Refrigerator", 1.56f, 1.72f);
            Put("02 LargeBox", -1.57f, .54f);
            Put("03 Drum", -.48f, .57f);
            Put("04 Dumbbell", .60f, .59f);
            Put("01 SmallBox", 1.56f, .58f);
            WarpPlayer(new Vector3(x, .04f, -1.5f));
            yield return new WaitForSeconds(.8f);
            Assert.That(validator.PlayerIsOutside, Is.True);
            Assert.That(job.Loaded, Is.EqualTo(6));
        }

        [UnityTest]
        public IEnumerator ManualCloseCrossesScheduleStartAtMotorSpeed()
        {
            yield return PrepareDelivery();
            SetElapsed(71.5);
            yield return CheckManualClose();
        }

        [UnityTest]
        public IEnumerator ManualCloseOverridesTimedDoorAtEntranceEdge()
        {
            yield return PrepareDelivery(2.2f);
            SetElapsed(95);
            yield return new WaitForSeconds(1f);
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(.5f).Within(.03f));
            yield return CheckManualClose();
        }

        private IEnumerator CheckManualClose()
        {
            float start = Time.fixedTime;
            float initial = elevator.ActualOpenRatio;
            // 구독된 배송 입력 경로를 그대로 호출한다. 배치 모드에서는 커서 잠금이 보장되지 않는다.
            var input = Object.FindFirstObjectByType<GameplayInput>();
            ((System.Action)typeof(GameplayInput).GetField("DoorTogglePressed", Private).GetValue(input)).Invoke();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Closing), job.Message);
            Assert.That(elevator.TargetOpenRatio, Is.Zero);
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(initial).Within(.001f));
            float previous = initial;
            while (job.State == DeliveryJobState.Closing && Time.fixedTime - start < 2f)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(elevator.TargetOpenRatio, Is.Zero);
                float current = elevator.ActualOpenRatio;
                Assert.That((previous - current) * 2.35f, Is.InRange(-.0001f, 1.5f * Time.fixedDeltaTime + .0001f));
                previous = current;
            }
            float duration = Time.fixedTime - start;
            Debug.Log($"Manual close from {initial:P1} took {duration:F2}s");
            Assert.That(duration, Is.EqualTo(initial * 2.35f / 1.5f).Within(.07f));
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Closed));
            Assert.That(elevator.ActualOpenRatio, Is.LessThan(.002f));
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Settling));
            Assert.That(job.Result.HasValue, Is.False);
            yield return WaitFor(() => job.Result.HasValue);
            Assert.That(Time.fixedTime - start - duration, Is.GreaterThanOrEqualTo(.96f));
            Assert.That(job.Result.Value.Outcome, Is.EqualTo(DeliveryOutcome.Delivered));
            Assert.That(job.Result.Value.Pay, Is.EqualTo(300));
        }

        [UnityTest]
        public IEnumerator ReleaseAndDeliverInSameInputFrameChecksEmptyHandsFirst()
        {
            yield return PrepareDelivery(-2.2f);
            WarpPlayer(new Vector3(0f, .04f, -4f));
            job.RequestCompletion();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Working));
            WarpPlayer(new Vector3(-2.2f, .04f, -1.5f));
            var input = Object.FindFirstObjectByType<GameplayInput>();
            var grabber = Object.FindFirstObjectByType<CargoGrabber>();
            var preferences = InputSystem.settings;
            var background = preferences.backgroundBehavior;
            var focus = preferences.editorInputBehaviorInPlayMode;
            Keyboard keyboard = null;
            Mouse mouse = null;
            try
            {
                preferences.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                preferences.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>();
                mouse = InputSystem.AddDevice<Mouse>();
                keyboard.MakeCurrent();
                mouse.MakeCurrent();
                // 마지막 화물이 이미 영역 안에 있고 아직 왼쪽 버튼을 누른 상태를 구성한다.
                typeof(GameplayInput).GetField("isGrabbing", Private).SetValue(input, true);
                typeof(CargoGrabber).GetField("heldCargo", Private).SetValue(grabber, GameObject.Find("01 SmallBox").GetComponent<CargoObject>());
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                InputSystem.Update();
                Assert.That(mouse.leftButton.isPressed, Is.True);
                Assert.That(keyboard.fKey.wasPressedThisFrame, Is.False);
                job.RequestCompletion();
                Assert.That(job.State, Is.EqualTo(DeliveryJobState.Working));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
                InputSystem.Update();
                Assert.That(keyboard.fKey.wasPressedThisFrame, Is.True);
                Assert.That(mouse.leftButton.wasReleasedThisFrame, Is.True);
                typeof(GameplayInput).GetMethod("ReadGrabAndDelivery", Private).Invoke(input, new object[] { mouse, keyboard });
                Assert.That(grabber.HeldCargo, Is.Null);
                Assert.That(job.State, Is.EqualTo(DeliveryJobState.Closing), job.Message);
                Assert.That(elevator.TargetOpenRatio, Is.Zero);
            }
            finally
            {
                if (mouse != null)
                    InputSystem.RemoveDevice(mouse);
                if (keyboard != null)
                    InputSystem.RemoveDevice(keyboard);
                preferences.backgroundBehavior = background;
                preferences.editorInputBehaviorInPlayMode = focus;
            }
        }

        [UnityTest]
        public IEnumerator ManualClosePinchReopensAndRestartClearsPendingClose()
        {
            yield return PrepareDelivery();
            // 적재 목록을 바꾸지 않고 별도 복합 화물로 문 경로를 막는다.
            var obstacle = Object.Instantiate(GameObject.Find("Refrigerator"), new Vector3(0f, .025f, -.1f), Quaternion.identity);
            Physics.SyncTransforms();
            job.RequestCompletion();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Closing));
            yield return WaitFor(() => elevator.State == ElevatorDoorState.Blocked);
            Assert.That(condition.RepairCost, Is.EqualTo(45));
            Assert.That(job.Result.HasValue, Is.False);
            job.RequestCompletion();
            Assert.That(job.State, Is.EqualTo(DeliveryJobState.Working));
            yield return WaitFor(() => elevator.State == ElevatorDoorState.Open);
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(1f).Within(.001f));
            Object.Destroy(obstacle);
            yield return WaitFor(() => !condition.HasUnclearedPinch);
            job.RequestCompletion();
            yield return new WaitForSeconds(.3f);
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Closing));
            yield return RestartShift();
        }

        [UnityTest]
        public IEnumerator ManualCloseCannotBypassExpiryDuringSettling()
        {
            yield return PrepareDelivery();
            SetElapsed(117);
            yield return new WaitForSeconds(1.7f);
            job.RequestCompletion();
            yield return WaitFor(() => job.State == DeliveryJobState.Settling);
            SetElapsed(119.99);
            yield return WaitFor(() => job.Result.HasValue);
            Assert.That(job.Result.Value.Outcome, Is.EqualTo(DeliveryOutcome.TimeExpired));
            Assert.That(job.Result.Value.Pay, Is.Zero);
        }

        private void SetElapsed(double time) => typeof(DeliveryJobController).GetField("elapsed", Private).SetValue(job, time);

        private void WarpPlayer(Vector3 point)
        {
            player.transform.position = point;
            Physics.SyncTransforms();
        }

        private static CargoObject Put(string name, float x, float z)
        {
            var cargo = GameObject.Find(name).GetComponent<CargoObject>();
            cargo.Body.interpolation = RigidbodyInterpolation.None;
            cargo.transform.SetPositionAndRotation(new Vector3(x, .025f, z), Quaternion.identity);
            cargo.Body.linearVelocity = Vector3.zero;
            cargo.Body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            return cargo;
        }

        private static IEnumerator WaitFor(System.Func<bool> ready)
        {
            float until = Time.realtimeSinceStartup + 7f;
            while (!ready() && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.That(ready(), Is.True, "업무 상태 또는 문 상태 전이 대기 시간 초과");
        }
    }
#endif
}
