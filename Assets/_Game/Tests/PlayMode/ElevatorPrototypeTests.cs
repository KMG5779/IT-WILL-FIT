using System.Collections;
using System.Collections.Generic;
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
    public sealed class ElevatorPrototypeTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/CargoPrototype.unity";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private ElevatorController elevator;
        private ElevatorCargoZone zone;

        [UnitySetUp]
        public IEnumerator OpenPrototype()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            elevator = Object.FindFirstObjectByType<ElevatorController>();
            zone = Object.FindFirstObjectByType<ElevatorCargoZone>();
            Assert.That(elevator, Is.Not.Null);
            Assert.That(zone, Is.Not.Null);
#else
            Assert.Ignore("프로토타입 씬은 Editor Play Mode에서 검증한다.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator EmptyDoorsCompleteRepeatedCyclesAndIgnoreOpeningRequests()
        {
            var states = new List<ElevatorDoorState>();
            elevator.StateChanged += states.Add;
            for (int cycle = 0; cycle < 2; cycle++)
            {
                elevator.RequestToggle();
                yield return WaitFor(ElevatorDoorState.Closed);
                elevator.RequestToggle();
                elevator.RequestToggle();
                yield return WaitFor(ElevatorDoorState.Open);
            }

            CollectionAssert.AreEqual(new[] {
                ElevatorDoorState.Closing, ElevatorDoorState.Closed, ElevatorDoorState.Opening, ElevatorDoorState.Open,
                ElevatorDoorState.Closing, ElevatorDoorState.Closed, ElevatorDoorState.Opening, ElevatorDoorState.Open
            }, states);
        }

        [UnityTest]
        public IEnumerator DoorTargetsFollowRotatedElevatorLocalCoordinates()
        {
            elevator.transform.SetPositionAndRotation(new Vector3(15f, 0f, 8f), Quaternion.Euler(0f, 37f, 0f));
            Physics.SyncTransforms();
            elevator.RequestToggle();
            yield return WaitFor(ElevatorDoorState.Closed);
            Rigidbody panel = elevator.transform.Find("Doors/LeftDoor").GetComponent<Rigidbody>();
            Vector3 local = elevator.transform.InverseTransformPoint(panel.position);
            Assert.That(local.x, Is.EqualTo(-1.18f).Within(0.005f));
            Assert.That(local.z, Is.EqualTo(-0.10f).Within(0.005f));
            elevator.RequestToggle();
            yield return WaitFor(ElevatorDoorState.Open);
        }

        [UnityTest]
        public IEnumerator ExternalTargetStopsAtPartialOpeningInElevatorCoordinates()
        {
            elevator.transform.SetPositionAndRotation(new Vector3(15f, 0f, 8f), Quaternion.Euler(0f, 37f, 0f));
            Physics.SyncTransforms();
            Transform left = elevator.transform.Find("Doors/LeftDoor");
            Rigidbody body = left.GetComponent<Rigidbody>();
            float openX = left.localPosition.x;
            int closingEvents = 0;
            elevator.StateChanged += state => { if (state == ElevatorDoorState.Closing) closingEvents++; };

            Assert.That(elevator.TrySetTargetOpenRatio(float.NaN), Is.False);
            Assert.That(elevator.TrySetTargetOpenRatio(.7f), Is.True);
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(1f).Within(.001f));
            yield return new WaitForFixedUpdate();
            Assert.That(elevator.TrySetTargetOpenRatio(.35f), Is.True);
            Assert.That(elevator.TargetOpenRatio, Is.EqualTo(.35f));
            Assert.That(elevator.ActualOpenRatio, Is.GreaterThan(.35f));
            yield return WaitFor(ElevatorDoorState.PartiallyOpen);
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(.35f).Within(.005f));
            Assert.That(closingEvents, Is.EqualTo(1));
            Assert.That(elevator.transform.InverseTransformPoint(body.position).x,
                Is.EqualTo(Mathf.Lerp(-1.18f, openX, .35f)).Within(.005f));

            elevator.RequestToggle();
            yield return WaitFor(ElevatorDoorState.Open);
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(1f).Within(.005f));
        }

        [UnityTest]
        public IEnumerator RepeatedExternalTargetsPreserveObstructionTimeoutAndSafetyReopening()
        {
            Rigidbody cargo = Cargo("Dense 14 kg");
            Put(cargo, new Vector3(0f, .42f, -.10f));
            Assert.That(elevator.TrySetTargetOpenRatio(.1f), Is.True);
            float start = Time.time;
            float deadline = start + 4f;
            while (elevator.State == ElevatorDoorState.Closing && Time.time < deadline)
            {
                float target = Mathf.Lerp(.1f, 0f, Mathf.InverseLerp(start, deadline, Time.time));
                Assert.That(elevator.TrySetTargetOpenRatio(target), Is.True);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Blocked));
            Assert.That(elevator.ActualOpenRatio, Is.GreaterThan(elevator.TargetOpenRatio));
            AssertSeparated(cargo.GetComponent<Collider>());
            deadline = Time.time + 4f;
            while (elevator.State != ElevatorDoorState.Open && Time.time < deadline)
            {
                Assert.That(elevator.TrySetTargetOpenRatio(0f), Is.False);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Open));
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(1f).Within(.005f));
        }

        [UnityTest]
        public IEnumerator RequestedRatiosMatchBothPanelsWithinTheConfiguredSpeed()
        {
            var panels = new[]
            {
                elevator.transform.Find("Doors/LeftDoor").GetComponent<Rigidbody>(),
                elevator.transform.Find("Doors/RightDoor").GetComponent<Rigidbody>()
            };
            Vector3[] openPositions = { panels[0].position, panels[1].position };
            var closedPositions = new Vector3[panels.Length];
            for (int i = 0; i < panels.Length; i++)
            {
                var door = panels[i].GetComponent<ElevatorDoor>();
                var closedLocal = (Vector3)typeof(ElevatorDoor).GetField("closedLocalPosition", Private).GetValue(door);
                closedPositions[i] = door.transform.parent.TransformPoint(closedLocal);
            }
            float speed = (float)typeof(ElevatorController).GetField("doorSpeed", Private).GetValue(elevator);
            float[] commands = { 1f, .75f, .5f, .25f, 0f, -1f, 2f };
            var positions = new Vector3[panels.Length];
            foreach (float command in commands)
            {
                Assert.That(elevator.TrySetTargetOpenRatio(command), Is.True);
                float expected = Mathf.Clamp01(command);
                Assert.That(elevator.TargetOpenRatio, Is.EqualTo(expected));
                float deadline = Time.realtimeSinceStartup + 4f;
                while ((elevator.State == ElevatorDoorState.Closing || elevator.State == ElevatorDoorState.Opening) &&
                    Time.realtimeSinceStartup < deadline)
                {
                    for (int i = 0; i < panels.Length; i++)
                        positions[i] = panels[i].position;
                    float sampleTime = Time.fixedTime;
                    yield return new WaitForFixedUpdate();
                    float limit = speed * (Time.fixedTime - sampleTime) + .0015f;
                    for (int i = 0; i < panels.Length; i++)
                        Assert.That(Vector3.Distance(panels[i].position, positions[i]), Is.LessThanOrEqualTo(limit), panels[i].name);
                }

                Assert.That(elevator.State, Is.EqualTo(expected == 1f ? ElevatorDoorState.Open :
                    expected == 0f ? ElevatorDoorState.Closed : ElevatorDoorState.PartiallyOpen));
                Assert.That(elevator.ActualOpenRatio, Is.EqualTo(expected).Within(.005f));
                for (int i = 0; i < panels.Length; i++)
                    Assert.That(Vector3.Distance(panels[i].position, Vector3.Lerp(closedPositions[i], openPositions[i], expected)),
                        Is.LessThan(.005f), panels[i].name);
            }
        }

        [UnityTest]
        public IEnumerator RepeatedExternalTargetsRespectThePushLimitWithChildColliders()
        {
            Rigidbody cargo = Cargo("Flat 2 kg");
            BoxCollider original = cargo.GetComponent<BoxCollider>();
            var parts = new BoxCollider[2];
            for (int i = 0; i < parts.Length; i++)
            {
                var child = new GameObject($"검증용 화물 자식 {i}");
                child.layer = original.gameObject.layer;
                child.transform.SetParent(cargo.transform, false);
                parts[i] = child.AddComponent<BoxCollider>();
                parts[i].size = Vector3.Scale(original.size, new Vector3(1f, .5f, 1f));
                parts[i].center = original.center + Vector3.up * (original.size.y * (i == 0 ? -.25f : .25f));
                parts[i].sharedMaterial = original.sharedMaterial;
                Assert.That(parts[i].attachedRigidbody, Is.SameAs(cargo));
            }
            original.enabled = false;

            const float startX = -1.2f;
            Put(cargo, new Vector3(startX, .18f, -.1f));
            var door = elevator.transform.Find("Doors/LeftDoor").GetComponent<ElevatorDoor>();
            FieldInfo pushed = typeof(ElevatorDoor).GetField("pushedBody", Private);
            FieldInfo pushOrigin = typeof(ElevatorDoor).GetField("pushOrigin", Private);
            Vector3? firstOrigin = null;
            float start = Time.time;
            float deadline = start + 4f;
            Assert.That(elevator.TrySetTargetOpenRatio(.1f), Is.True);
            while (elevator.State == ElevatorDoorState.Closing && Time.time < deadline)
            {
                float target = Mathf.Lerp(.1f, 0f, Mathf.InverseLerp(start, deadline, Time.time));
                Assert.That(elevator.TrySetTargetOpenRatio(target), Is.True);
                yield return new WaitForFixedUpdate();
                if ((Rigidbody)pushed.GetValue(door) == cargo)
                {
                    var currentOrigin = (Vector3)pushOrigin.GetValue(door);
                    firstOrigin ??= currentOrigin;
                    Assert.That(currentOrigin, Is.EqualTo(firstOrigin.Value));
                }
            }

            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Blocked));
            Assert.That(firstOrigin.HasValue, Is.True);
            Assert.That(cargo.position.x - startX, Is.InRange(.02f, .32f));
            foreach (BoxCollider part in parts)
                AssertSeparated(part);
            yield return WaitFor(ElevatorDoorState.Open);
        }

        [UnityTest]
        public IEnumerator ClosingReleasesHeldCargoAndOpeningRestoresGrab()
        {
            CargoGrabber grabber = Object.FindFirstObjectByType<CargoGrabber>();
            Rigidbody cargo = Cargo("Small 1 kg");
            Vector2 pointer = Camera.main.WorldToScreenPoint(cargo.position);
            var tryGrab = typeof(CargoGrabber).GetMethod("TryGrab", Private);
            tryGrab.Invoke(grabber, new object[] { pointer });
            Assert.That(grabber.HeldCargo, Is.EqualTo(cargo.GetComponent<CargoObject>()));
            yield return null;
            Renderer marker = GameObject.Find("Vertical Drop Projection").GetComponent<Renderer>();
            Renderer cargoRenderer = cargo.GetComponent<Renderer>();
            var colors = new MaterialPropertyBlock();
            cargoRenderer.GetPropertyBlock(colors);
            Assert.That(marker.enabled && !colors.isEmpty, Is.True, "잡기 강조와 수직 투영");
            elevator.RequestToggle();
            Assert.That(grabber.HeldCargo, Is.Null);
            tryGrab.Invoke(grabber, new object[] { pointer });
            Assert.That(grabber.HeldCargo, Is.Null);
            yield return null;
            cargoRenderer.GetPropertyBlock(colors);
            Assert.That(!marker.enabled && colors.isEmpty, Is.True, "문 작동 중 강조 및 수직 투영 해제");
            yield return new WaitForSeconds(0.25f);
            elevator.RequestToggle();
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Opening));
            yield return WaitFor(ElevatorDoorState.Open);
            tryGrab.Invoke(grabber, new object[] { pointer });
            Assert.That(grabber.HeldCargo, Is.EqualTo(cargo.GetComponent<CargoObject>()));
        }

        [UnityTest]
        public IEnumerator LargerCargoHasMoreFrictionAndHeavyCargoRisesMoreSlowly()
        {
            var materials = new List<(float volume, PhysicsMaterial material)>();
            foreach (CargoObject cargo in Object.FindObjectsByType<CargoObject>(FindObjectsSortMode.None))
            {
                BoxCollider box = cargo.GetComponent<BoxCollider>();
                Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
                materials.Add((size.x * size.y * size.z, box.sharedMaterial));
            }
            materials.Sort((a, b) => a.volume.CompareTo(b.volume));
            for (int i = 1; i < materials.Count; i++)
            {
                Assert.That(materials[i].material.dynamicFriction, Is.GreaterThan(materials[i - 1].material.dynamicFriction));
                Assert.That(materials[i].material.staticFriction, Is.GreaterThan(materials[i - 1].material.staticFriction));
            }

            CargoGrabber grabber = Object.FindFirstObjectByType<CargoGrabber>();
            grabber.GetComponent<GameplayInput>().enabled = false;
            Rigidbody light = Cargo("Small 1 kg");
            Rigidbody heavy = Cargo("Dense 14 kg");
            var samples = new List<float>();
            foreach (Rigidbody body in new[] { light, heavy })
            {
                Put(body, new Vector3(0f, 2.5f, -1f));
                Vector2 pointer = Camera.main.WorldToScreenPoint(body.position);
                typeof(CargoGrabber).GetMethod("TryGrab", Private).Invoke(grabber, new object[] { pointer });
                Assert.That(grabber.HeldCargo, Is.EqualTo(body.GetComponent<CargoObject>()));
                typeof(CargoGrabber).GetProperty(nameof(CargoGrabber.TargetPosition)).SetValue(
                    grabber, grabber.TargetPosition + Vector3.up * 1.5f);
                yield return WaitForPhysics();
                samples.Add(body.linearVelocity.y);
                grabber.SetGrabbingAllowed(false);
                grabber.SetGrabbingAllowed(true);
                Put(body, new Vector3(-3.5f, 1f, -3.5f));
            }

            Assert.That(samples[1], Is.GreaterThan(0f).And.LessThan(samples[0]));
        }

        [UnityTest]
        public IEnumerator HeavyCargoBlocksWithoutPenetrationThenDoorsReopen()
        {
            Rigidbody cargo = Cargo("Dense 14 kg");
            Put(cargo, new Vector3(0f, 0.42f, -0.10f));
            elevator.RequestToggle();
            yield return WaitFor(ElevatorDoorState.Blocked);
            Assert.That(cargo.position.x, Is.EqualTo(0f).Within(0.03f));
            AssertSeparated(cargo.GetComponent<Collider>());
            yield return WaitFor(ElevatorDoorState.Open);
        }

        [UnityTest]
        public IEnumerator LightCargoIsPushedAtLimitedSpeed()
        {
            Rigidbody cargo = Cargo("Flat 2 kg");
            const float startX = -1.2f;
            Put(cargo, new Vector3(startX, 0.18f, -0.1f));
            elevator.RequestToggle();
            float peak = 0f;
            float deadline = Time.time + 4f;
            while (elevator.State == ElevatorDoorState.Closing && Time.time < deadline)
            {
                peak = Mathf.Max(peak, Mathf.Abs(cargo.linearVelocity.x));
                yield return new WaitForFixedUpdate();
            }

            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Blocked));
            Assert.That(cargo.position.x - startX, Is.InRange(0.02f, 0.32f));
            Assert.That(peak, Is.LessThan(0.8f));
            AssertSeparated(cargo.GetComponent<Collider>());
            yield return WaitFor(ElevatorDoorState.Open);
        }

        [UnityTest]
        public IEnumerator RotatedLongCargoPinnedByAnObstacleBlocksTheDoor()
        {
            Rigidbody cargo = Cargo("Long 3 kg");
            cargo.constraints = RigidbodyConstraints.FreezeAll;
            Put(cargo, new Vector3(0f, 0.48f, -0.10f));
            cargo.transform.rotation = Quaternion.Euler(0f, 55f, 0f);
            Physics.SyncTransforms();
            elevator.RequestToggle();
            yield return WaitFor(ElevatorDoorState.Blocked);
            AssertSeparated(cargo.GetComponent<Collider>());
            yield return WaitFor(ElevatorDoorState.Open);
        }

        [UnityTest]
        public IEnumerator ZoneCountsCompoundCargoOnceAndCleansUpDisabledAndDestroyedContacts()
        {
            Rigidbody cargo = Cargo("Small 1 kg");
            cargo.constraints = RigidbodyConstraints.FreezeAll;
            Put(cargo, new Vector3(0f, 0.6f, 1.25f));
            var child = new GameObject("복합 콜라이더");
            child.transform.SetParent(cargo.transform, false);
            child.AddComponent<BoxCollider>();
            yield return WaitForCount(1, "복합 화물 진입");
            child.transform.localPosition = Vector3.forward * 7f;
            Physics.SyncTransforms();
            yield return WaitForPhysics();
            Assert.That(zone.OverlapCount, Is.EqualTo(1));
            Put(cargo, new Vector3(0f, 0.6f, -1.2f));
            yield return WaitForCount(0, "전체 이탈");
            Put(cargo, new Vector3(0f, 0.6f, 1.25f));
            yield return WaitForCount(1, "재진입");
            cargo.gameObject.SetActive(false);
            yield return WaitForCount(0, "비활성화");
            cargo.gameObject.SetActive(true);
            yield return WaitForCount(1, "재활성화");
            Object.Destroy(cargo.gameObject);
            yield return WaitForCount(0, "삭제");
        }

        [UnityTest]
        public IEnumerator SpaceClosesAndRRestartsWhileMoving()
        {
            var background = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            GameplayInput input = Object.FindFirstObjectByType<GameplayInput>();
            // 배치 실행에서는 Game 뷰 포커스 없이 가상 키보드 입력을 보낸다.
            typeof(GameplayInput).GetField("hasFocus", Private).SetValue(input, true);
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                SendKey(input, keyboard, Key.Space);
                yield return WaitFor(ElevatorDoorState.Closing);
                int sceneHandle = elevator.gameObject.scene.handle;
                SendKey(input, keyboard, Key.R);
                float deadline = Time.realtimeSinceStartup + 5f;
                while (SceneManager.GetActiveScene().handle == sceneHandle && Time.realtimeSinceStartup < deadline)
                    yield return null;

                Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(sceneHandle));
                ElevatorController reloaded = Object.FindFirstObjectByType<ElevatorController>();
                Assert.That(reloaded, Is.Not.Null);
                Assert.That(reloaded.State, Is.EqualTo(ElevatorDoorState.Open));
                Assert.That(reloaded.TargetOpenRatio, Is.EqualTo(1f));
                Assert.That(reloaded.ActualOpenRatio, Is.EqualTo(1f).Within(.005f));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = background;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
#endif
            }
        }

        private static void SendKey(GameplayInput input, Keyboard keyboard, Key key)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            InputSystem.Update();
            Assert.That(keyboard[key].wasPressedThisFrame, Is.True, "가상 키보드 입력이 처리되어야 한다.");
            typeof(GameplayInput).GetMethod("Update", Private).Invoke(input, null);
        }

        private static Rigidbody Cargo(string name) => GameObject.Find(name).GetComponent<Rigidbody>();

        private static void Put(Rigidbody body, Vector3 position)
        {
            body.interpolation = RigidbodyInterpolation.None;
            body.transform.position = position;
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static void AssertSeparated(Collider cargo)
        {
            foreach (ElevatorDoor door in Object.FindObjectsByType<ElevatorDoor>(FindObjectsSortMode.None))
            {
                Rigidbody panel = door.GetComponent<Rigidbody>();
                Collider collider = door.GetComponent<Collider>();
                bool overlaps = Physics.ComputePenetration(collider, panel.position, panel.rotation,
                    cargo, cargo.transform.position, cargo.transform.rotation, out _, out float distance);
                Assert.That(!overlaps || distance < 0.005f, $"문 관통 깊이 {distance:F3}m");
            }
        }

        private IEnumerator WaitFor(ElevatorDoorState target)
        {
            float deadline = Time.realtimeSinceStartup + 8f;
            while (elevator.State != target && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(elevator.State, Is.EqualTo(target));
        }

        private IEnumerator WaitForCount(int count, string step)
        {
            yield return WaitForPhysics();
            float deadline = Time.realtimeSinceStartup + 3f;
            while (zone.OverlapCount != count && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(zone.OverlapCount, Is.EqualTo(count), step);
        }

        private static IEnumerator WaitForPhysics()
        {
            for (int i = 0; i < 4; i++)
                yield return new WaitForFixedUpdate();
        }
    }
}
