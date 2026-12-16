using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace ItWillFit.Tests
{
#if UNITY_EDITOR
    public sealed class PlayerVitalsTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/CargoFirstPersonPrototype.unity";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Vector3 StartingPoint = new(-2f, .04f, -6.65f);
        private FirstPersonMover mover;
        private GameplayInput input;
        private CargoGrabber grabber;
        private ElevatorController elevator;
        private PlayerHealth health;
        private PlayerStamina stamina;

        [UnitySetUp]
        public IEnumerator LoadPrototype()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            mover = Object.FindFirstObjectByType<FirstPersonMover>();
            input = Object.FindFirstObjectByType<GameplayInput>();
            grabber = Object.FindFirstObjectByType<CargoGrabber>();
            elevator = Object.FindFirstObjectByType<ElevatorController>();
            health = mover.GetComponent<PlayerHealth>();
            stamina = mover.GetComponent<PlayerStamina>();
            Assert.That(health, Is.Not.Null);
            Assert.That(stamina, Is.Not.Null);
            input.enabled = false;
            Write(nameof(GameplayInput.IsCursorCaptured), true);
            Write(nameof(GameplayInput.HasPointer), true);
            Warp(StartingPoint);
        }

        [Test]
        public void HealthClampsAndDepletionFiresOnce()
        {
            int damageEvents = 0;
            int depletionEvents = 0;
            health.Damaged += (_, _) => damageEvents++;
            health.Depleted += _ => depletionEvents++;
            Assert.That(health.CurrentHp, Is.EqualTo(100));
            health.ApplyDamage(15, default);
            health.Recover(30);
            Assert.That(health.CurrentHp, Is.EqualTo(100));
            health.SetMaximumHp(120);
            Assert.That(health.CurrentHp, Is.EqualTo(120));
            health.ApplyDamage(500, default);
            health.ApplyDamage(1, default);
            health.Recover(100);
            Assert.That(health.CurrentHp, Is.Zero);
            Assert.That(damageEvents, Is.EqualTo(2));
            Assert.That(depletionEvents, Is.EqualTo(1));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void StaminaRatesAndHysteresisUseElapsedTime(int steps)
        {
            SimulateSecond(steps, true, true, false, 0f);
            Assert.That(stamina.Current, Is.EqualTo(92f).Within(.002f));
            SimulateSecond(steps, true, true, true, 0f);
            Assert.That(stamina.Current, Is.EqualTo(82f).Within(.002f));
            SimulateSecond(steps, true, true, true, 1f);
            Assert.That(stamina.Current, Is.EqualTo(66f).Within(.002f));
            SimulateSecond(steps, false, false, true, 0f);
            Assert.That(stamina.Current, Is.EqualTo(65f).Within(.002f));
            SimulateSecond(steps, true, false, true, 1f);
            Assert.That(stamina.Current, Is.EqualTo(61f).Within(.002f));
            SimulateSecond(steps, true, false, false, 0f);
            Assert.That(stamina.Current, Is.EqualTo(69f).Within(.002f));
            SimulateSecond(steps, false, false, false, 0f);
            Assert.That(stamina.Current, Is.EqualTo(84f).Within(.002f));
            stamina.Advance(10f, true, true, true, 1f);
            Assert.That(stamina.Current, Is.Zero);
            Assert.That(stamina.IsExhausted, Is.True);
            Assert.That(stamina.CarrySpeedMultiplier(1f), Is.EqualTo(.75f));
            stamina.Advance(1.6f, false, true, false, 0f);
            Assert.That(stamina.Current, Is.EqualTo(24f).Within(.001f));
            Assert.That(stamina.IsExhausted, Is.True);
            stamina.Advance(.1f, false, true, false, 0f);
            Assert.That(stamina.IsExhausted, Is.False);
            Assert.That(health.CurrentHp, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator SprintingImpactUsesCargoMassAndCountsOneCompoundContact()
        {
            string[] names = { "SmallBox", "Refrigerator", "SmallBox" };
            int[] low = { 2, 10, 2 };
            int[] high = { 5, 20, 5 };
            CargoObject smallBox = null;
            for (int i = 0; i < names.Length; i++)
            {
                // 냉장고 손잡이 모서리에 비스듬히 닿는 경우와 본체 정면 충돌을 구분한다.
                Warp(i == 1 ? StartingPoint + Vector3.left * .30f : StartingPoint);
                var impactPosition = new Vector3(-2f, .022f, -4.96f);
                CargoObject cargo = i == 2 ? smallBox : Spawn(names[i], impactPosition);
                if (i == 0)
                    smallBox = cargo;
                cargo.Body.position = impactPosition;
                cargo.Body.constraints = RigidbodyConstraints.FreezeAll;
                CargoHealth targetHealth = cargo.GetComponent<CargoHealth>();
                int cargoHpBefore = targetHealth.CurrentHp;
                Physics.SyncTransforms();
                int damageEvents = 0;
                void Count(int _, PlayerImpact impact)
                {
                    if (impact.Cargo == cargo)
                        damageEvents++;
                }

                health.Damaged += Count;
                Write(nameof(GameplayInput.MoveAxis), Vector2.up);
                Write(nameof(GameplayInput.IsSprinting), true);
                yield return new WaitForSeconds(.58f);
                int applied = 100 - health.CurrentHp;
                Debug.Log($"P3B active {names[i]} {cargo.Body.mass:F1}kg: -{applied} HP at {health.LastImpact.ClosingSpeed:F2} m/s ({health.LastImpact.Kind}); events={damageEvents}");
                Assert.That(applied, Is.InRange(low[i], high[i]));
                Assert.That(health.LastImpact.Kind, Is.EqualTo(PlayerImpactKind.PlayerCollision));
                Assert.That(damageEvents, Is.EqualTo(1));
                Assert.That(targetHealth.CurrentHp, Is.LessThan(cargoHpBefore));
                Write(nameof(GameplayInput.MoveAxis), Vector2.zero);
                health.Damaged -= Count;
                health.Recover(100);
                if (i == 0)
                    cargo.Body.position = new Vector3(-3.5f, .022f, -4.96f);
                else
                    Object.Destroy(cargo.gameObject);
                yield return new WaitForFixedUpdate();
            }
        }

        [UnityTest]
        public IEnumerator WalkingIntoCargoAndRunningIntoAStaticWallDoNotHurt()
        {
            CargoObject box = Spawn("SmallBox", new Vector3(-2f, .022f, -5.45f));
            Write(nameof(GameplayInput.MoveAxis), Vector2.up);
            yield return new WaitForSeconds(.55f);
            Assert.That(health.CurrentHp, Is.EqualTo(100));
            Assert.That(box.Body.position.z, Is.GreaterThan(-5.4f));
            Assert.That(box.GetComponent<CargoHealth>().TotalLoss, Is.Zero);
            Write(nameof(GameplayInput.MoveAxis), Vector2.left);
            Write(nameof(GameplayInput.IsSprinting), true);
            yield return new WaitForSeconds(.8f);
            Assert.That(health.CurrentHp, Is.EqualTo(100));
            Assert.That(mover.transform.position.x, Is.LessThan(-4.5f));
        }

        [UnityTest]
        public IEnumerator StationaryPlayerTakesDamageFromDistinctFallingAndRollingCargo()
        {
            string[] names = { "SmallBox", "Refrigerator", "Tire" };
            Vector3[] positions = { new(-2f, 3.35f, -6.65f), new(-2f, 3.35f, -6.65f), new(-2f, .55f, -4.85f) };
            int[] low = { 5, 15, 1 };
            int[] high = { 10, 40, 40 };
            for (int i = 0; i < names.Length; i++)
            {
                CargoObject cargo = Spawn(names[i], positions[i]);
                if (i == 2)
                    cargo.Body.linearVelocity = Vector3.back * 5f;

                int reached = 0;
                void Count(int _, PlayerImpact impact)
                {
                    if (impact.Cargo == cargo)
                        reached++;
                }

                int before = health.CurrentHp;
                health.Damaged += Count;
                yield return new WaitForSeconds(.78f);
                int applied = before - health.CurrentHp;
                Debug.Log($"P3B incoming {names[i]} {cargo.Body.mass:F1}kg: -{applied} HP at {health.LastImpact.ClosingSpeed:F2} m/s; events={reached}");
                Assert.That(applied, Is.InRange(low[i], high[i]), names[i]);
                Assert.That(health.LastImpact.Kind, Is.EqualTo(PlayerImpactKind.IncomingCargo));
                Assert.That(health.LastImpact.Cargo, Is.SameAs(cargo));
                Assert.That(reached, Is.EqualTo(1));
                health.Damaged -= Count;
                Object.Destroy(cargo.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator CarriedCargoIsIgnoredUntilItsCollisionsAreRestoredOnRelease()
        {
            CargoObject box = Spawn("SmallBox", new Vector3(-2f, 1.43f, -5.15f));
            Grab(box);
            var capsule = mover.GetComponent<CharacterController>();
            var part = box.GetComponentInChildren<Collider>();
            Assert.That(Physics.GetIgnoreCollision(capsule, part), Is.True);
            Write(nameof(GameplayInput.HasPointer), false);
            box.Body.position = StartingPoint + new Vector3(0f, 1.98f, 0f);
            box.Body.linearVelocity = Vector3.down * 4f;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(health.CurrentHp, Is.EqualTo(100));
            grabber.SetGrabbingAllowed(false);
            grabber.SetGrabbingAllowed(true);
            Assert.That(Physics.GetIgnoreCollision(capsule, part), Is.False);
            box.Body.position = new Vector3(-2f, 3.35f, -6.65f);
            box.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.78f);
            Assert.That(health.CurrentHp, Is.LessThan(100));
            Assert.That(health.LastImpact.Cargo, Is.SameAs(box));
        }

        [UnityTest]
        public IEnumerator CargoChainTransfersMotionAndNearbyImpactsAreIndependent()
        {
            var strike = Spawn("LargeBox", new Vector3(-2f, 4.05f, -6.65f));
            var falling = Spawn("SmallBox", new Vector3(-2f, 3.05f, -6.65f));
            var other = Spawn("Tire", new Vector3(-2f, .55f, -4.45f));
            strike.Body.linearVelocity = Vector3.down * 6f;
            other.Body.linearVelocity = Vector3.back * 5f;
            var hits = new System.Collections.Generic.HashSet<CargoObject>();
            health.Damaged += (_, impact) => hits.Add(impact.Cargo);
            yield return new WaitForSeconds(.66f);
            Assert.That(hits, Does.Contain(falling), "위쪽 화물의 충격을 전달받은 작은 박스");
            Assert.That(hits, Does.Contain(other), "연달아 도착한 타이어");
            Assert.That(health.CurrentHp, Is.LessThan(100));
        }

        [UnityTest]
        public IEnumerator ExhaustionKeepsHeavyCargoAndReducesActualSprintSpeed()
        {
            CargoObject fridge = Spawn("Refrigerator", new Vector3(-2f, .02f, -4.9f));
            Grab(fridge);
            Write(nameof(GameplayInput.MoveAxis), Vector2.right);
            Write(nameof(GameplayInput.IsSprinting), true);
            float before = mover.transform.position.x;
            float time = Time.time;
            yield return new WaitForSeconds(.46f);
            float sprint = (mover.transform.position.x - before) / (Time.time - time);
            stamina.Advance(30f, true, true, true, 1f);
            Assert.That(stamina.IsExhausted, Is.True);
            yield return new WaitForSeconds(.25f);
            before = mover.transform.position.x;
            time = Time.time;
            yield return new WaitForSeconds(.46f);
            float tired = (mover.transform.position.x - before) / (Time.time - time);
            Debug.Log($"P3B heavy carry: sprint {sprint:F2} m/s, exhausted Shift movement {tired:F2} m/s");
            Assert.That(tired, Is.GreaterThan(.5f).And.LessThan(sprint * .75f));
            Assert.That(grabber.HeldCargo, Is.SameAs(fridge));
            Assert.That(stamina.Current, Is.Zero);
            Write(nameof(GameplayInput.MoveAxis), Vector2.zero);
            grabber.SetGrabbingAllowed(false);
            Assert.That(grabber.HeldCargo, Is.Null);
            yield return new WaitForSeconds(1.87f);
            Assert.That(stamina.IsExhausted, Is.False);
            Assert.That(stamina.Current, Is.GreaterThan(25f));
            Assert.That(mover.GetMoveSpeed(null, true), Is.GreaterThan(mover.GetMoveSpeed(null, false)));
        }

        [UnityTest]
        public IEnumerator DoorAlreadyClosingStillReopensWhenThePlayerDepletes()
        {
            Warp(new Vector3(0f, .04f, -.10f));
            elevator.RequestToggle();
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Closing));
            health.ApplyDamage(100, default);
            bool blocked = false;
            elevator.StateChanged += state => blocked |= state == ElevatorDoorState.Blocked;
            float deadline = Time.time + 5f;
            while (elevator.State != ElevatorDoorState.Open && Time.time < deadline)
                yield return null;
            Assert.That(blocked, Is.True);
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Open));
            elevator.RequestToggle();
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Open));
        }

        [UnityTest]
        public IEnumerator DepletionReleasesCargoLocksActionsAndRRestoresThePrototype()
        {
            CargoObject fridge = Spawn("Refrigerator", new Vector3(-2f, .02f, -4.9f));
            Grab(fridge);
            var capsule = mover.GetComponent<CharacterController>();
            var part = fridge.GetComponentInChildren<Collider>();
            var cargoHealth = GameObject.Find("01 SmallBox").GetComponent<CargoHealth>();
            cargoHealth.ApplyDamage(15);
            int cargoLoss = cargoHealth.TotalLoss;
            stamina.Advance(3f, true, true, true, 1f);
            Vector3 before = mover.transform.position;
            health.ApplyDamage(100, new PlayerImpact(PlayerImpactKind.IncomingCargo, fridge, 5f));
            Assert.That(grabber.HeldCargo, Is.Null);
            Assert.That(Physics.GetIgnoreCollision(capsule, part), Is.False);
            grabber.SetGrabbingAllowed(true);
            Invoke(grabber, "TryGrab", Camera.main.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.Null);
            elevator.RequestToggle();
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Open));
            Write(nameof(GameplayInput.MoveAxis), Vector2.up);
            yield return new WaitForSeconds(.3f);
            Assert.That(mover.transform.position.z, Is.EqualTo(before.z).Within(.01f));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(cargoHealth.TotalLoss, Is.EqualTo(cargoLoss));

            int oldScene = mover.gameObject.scene.handle;
            int oldPlayer = mover.GetInstanceID();
            int restartEvents = 0;
            input.RestartPressed += () => restartEvents++;
            var background = InputSystem.settings.backgroundBehavior;
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                typeof(GameplayInput).GetField("hasFocus", Private).SetValue(input, true);
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                InputSystem.Update();
                Invoke(input, "Update");
                Assert.That(restartEvents, Is.EqualTo(1));
                float end = Time.realtimeSinceStartup + 5f;
                while ((SceneManager.GetActiveScene().handle == oldScene || SceneManager.GetActiveScene().path != ScenePath) &&
                    Time.realtimeSinceStartup < end)
                    yield return null;
                Scene restoredScene = SceneManager.GetActiveScene();
                Assert.That(restoredScene.handle, Is.Not.EqualTo(oldScene));
                Assert.That(restoredScene.path, Is.EqualTo(ScenePath));
                yield return null;
                GameObject restoredPlayer = System.Array.Find(restoredScene.GetRootGameObjects(), root => root.name == "Player");
                var restoredHealth = restoredPlayer.GetComponent<PlayerHealth>();
                Assert.That(restoredPlayer.GetComponent<FirstPersonMover>().GetInstanceID(), Is.Not.EqualTo(oldPlayer));
                Assert.That(restoredHealth.CurrentHp, Is.EqualTo(100),
                    $"재시작 후 위치 {restoredPlayer.transform.position}, 최근 충돌 {restoredHealth.LastImpact.Cargo}");
                Assert.That(restoredPlayer.GetComponent<PlayerStamina>().Current, Is.EqualTo(100f));
                var restoredCargo = System.Array.Find(Object.FindObjectsByType<CargoHealth>(FindObjectsSortMode.None),
                    item => item.gameObject.scene == restoredScene && item.name == "01 SmallBox");
                Assert.That(restoredCargo.CurrentHp, Is.EqualTo(restoredCargo.MaxHp));
                Assert.That(restoredCargo.TotalLoss, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
            }
        }

        private void SimulateSecond(int steps, bool moving, bool sprint, bool carrying, float load)
        {
            for (int i = 0; i < steps; i++)
                stamina.Advance(1f / steps, moving, sprint, carrying, load);
        }

        private static CargoObject Spawn(string name, Vector3 position)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/StressCargo/{name}.prefab");
            Assert.That(prefab, Is.Not.Null, name);
            var cargo = Object.Instantiate(prefab, position, Quaternion.identity).GetComponent<CargoObject>();
            cargo.Body.interpolation = RigidbodyInterpolation.None;
            Physics.SyncTransforms();
            return cargo;
        }

        private void Grab(CargoObject cargo)
        {
            Invoke(grabber, "TryGrab", Camera.main.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.SameAs(cargo));
        }

        private void Warp(Vector3 point)
        {
            mover.transform.SetPositionAndRotation(point, Quaternion.identity);
            Physics.SyncTransforms();
        }

        private void Write(string property, object value) =>
            typeof(GameplayInput).GetProperty(property).SetValue(input, value);

        private static void Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private).Invoke(target, args);
    }
#endif
}
