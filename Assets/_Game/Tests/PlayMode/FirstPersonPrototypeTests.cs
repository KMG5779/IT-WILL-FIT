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
    public sealed class FirstPersonPrototypeTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/CargoFirstPersonPrototype.unity";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private FirstPersonMover mover;
        private GameplayInput input;
        private CargoGrabber grabber;
        private CharacterController capsule;
        private Camera camera;
        private ElevatorController elevator;

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            mover = Object.FindFirstObjectByType<FirstPersonMover>();
            input = Object.FindFirstObjectByType<GameplayInput>();
            grabber = Object.FindFirstObjectByType<CargoGrabber>();
            elevator = Object.FindFirstObjectByType<ElevatorController>();
            capsule = mover.GetComponent<CharacterController>();
            camera = Camera.main;
#else
            Assert.Ignore("1인칭 프로토타입은 Editor PlayMode에서 검증한다.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator CapsuleFallsWalksSprintsAndStopsAtTheCorridorWall()
        {
            Assert.That(mover.GetComponentsInChildren<Renderer>().Length, Is.Zero);
            Assert.That(mover.GetComponentsInChildren<Collider>().Length, Is.EqualTo(1));
            Assert.That(camera.orthographic, Is.False);
            FreezeDeviceInput();
            WarpPlayer(new Vector3(-4f, 1.2f, -6.4f));
            yield return new WaitForSeconds(.7f);
            Assert.That(capsule.isGrounded, Is.True);
            Vector3 start = mover.transform.position;
            Write(input, nameof(GameplayInput.MoveAxis), Vector2.right);
            yield return new WaitForSeconds(.28f);
            float walking = mover.transform.position.x - start.x;
            Assert.That(walking, Is.GreaterThan(.50f));

            start = mover.transform.position;
            Write(input, nameof(GameplayInput.IsSprinting), true);
            yield return new WaitForSeconds(.28f);
            Assert.That(mover.transform.position.x - start.x, Is.GreaterThan(walking + .15f));

            WarpPlayer(new Vector3(-4.5f, .04f, -6.4f));
            Write(input, nameof(GameplayInput.MoveAxis), Vector2.left);
            yield return new WaitForSeconds(.45f);
            Assert.That(mover.transform.position.x, Is.InRange(-4.76f, -4.55f));
        }

        [UnityTest]
        public IEnumerator CenterGrabScrollAndRotateDoNotAlsoRotateTheCamera()
        {
            FreezeDeviceInput();
            WarpPlayer(new Vector3(0f, .04f, -6.5f));
            CargoObject desk = Place("Desk", new Vector3(0f, .02f, -4.75f));
            camera.transform.localRotation = Quaternion.Euler(26f, 0f, 0f);
            Physics.SyncTransforms();
            Vector3 deskBefore = desk.Body.position;
            Invoke(grabber, "TryGrab", camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.SameAs(desk));
            Assert.That(Vector3.Distance(deskBefore, desk.Body.position), Is.LessThan(.001f));
            foreach (Collider part in desk.GetComponentsInChildren<Collider>())
                Assert.That(Physics.GetIgnoreCollision(capsule, part), Is.True);

            Quaternion cameraBefore = camera.transform.rotation;
            Quaternion rotationBefore = (Quaternion)typeof(CargoGrabber).GetField("targetRotation", Private).GetValue(grabber);
            Vector3 aimBefore = grabber.TargetPosition;
            Write(input, nameof(GameplayInput.HasPointer), true);
            Write(input, nameof(GameplayInput.IsRotating), true);
            Write(input, nameof(GameplayInput.PointerDelta), new Vector2(32f, -12f));
            Write(input, nameof(GameplayInput.ScrollDelta), 1f);
            Invoke(mover, "Update");
            Invoke(grabber, "Update");
            Quaternion rotationAfter = (Quaternion)typeof(CargoGrabber).GetField("targetRotation", Private).GetValue(grabber);
            Assert.That(Quaternion.Angle(cameraBefore, camera.transform.rotation), Is.LessThan(.01f));
            Assert.That(Quaternion.Angle(rotationBefore, rotationAfter), Is.GreaterThan(4f));
            Assert.That(Vector3.Dot(grabber.TargetPosition - aimBefore, camera.transform.forward), Is.EqualTo(.25f).Within(.01f));

            typeof(GameplayInput).GetField("isGrabbing", Private).SetValue(input, true);
            Invoke(input, "OnApplicationFocus", false);
            Assert.That(grabber.HeldCargo, Is.Null);
            Assert.That(input.IsCursorCaptured, Is.False);
            foreach (Collider part in desk.GetComponentsInChildren<Collider>())
                Assert.That(Physics.GetIgnoreCollision(capsule, part), Is.False);

            Write(input, nameof(GameplayInput.IsCursorCaptured), true);
            Write(input, nameof(GameplayInput.PointerDelta), new Vector2(70f, 0f));
            Invoke(mover, "Update");
            Assert.That(Quaternion.Angle(cameraBefore, camera.transform.rotation), Is.GreaterThan(5f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CarryingHeavyCargoReducesMovementWithoutChangingCargoMass()
        {
            FreezeDeviceInput();
            var speeds = new float[2];
            string[] names = { "01 SmallBox", "Refrigerator" };
            for (int sample = 0; sample < names.Length; sample++)
            {
                WarpPlayer(new Vector3(-1.2f, .04f, -6.5f));
                CargoObject cargo = Place(names[sample], new Vector3(-1.2f, sample == 0 ? 1.43f : .02f, -4.8f));
                float mass = cargo.Body.mass;
                Physics.SyncTransforms();
                Invoke(grabber, "TryGrab", camera.pixelRect.center);
                Assert.That(grabber.HeldCargo, Is.SameAs(cargo));

                Write(input, nameof(GameplayInput.MoveAxis), Vector2.right);
                float started = Time.time;
                float startX = mover.transform.position.x;
                yield return new WaitForSeconds(.36f);
                speeds[sample] = (mover.transform.position.x - startX) / (Time.time - started);
                Assert.That(cargo.Body.mass, Is.EqualTo(mass));
                Write(input, nameof(GameplayInput.MoveAxis), Vector2.zero);
                grabber.SetGrabbingAllowed(false);
                grabber.SetGrabbingAllowed(true);
                Place(cargo.name, new Vector3(-4f, .02f, -5f));
            }

            Assert.That(speeds[1], Is.GreaterThan(1f).And.LessThan(speeds[0] * .8f));
        }

        [UnityTest]
        public IEnumerator NearDoorRequestIsGatedAndPlayerInPathDoesNotGetPushed()
        {
            FreezeDeviceInput();
            Invoke(elevator, "RequestFromInput");
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Open));

            Vector3 player = new Vector3(0f, .04f, -.10f);
            WarpPlayer(player);
            Assert.That(elevator.IsInteractionInRange, Is.True);
            Invoke(elevator, "RequestFromInput");
            Assert.That(elevator.State, Is.EqualTo(ElevatorDoorState.Closing));
            yield return WaitForDoor(ElevatorDoorState.Blocked);
            Assert.That(Vector2.Distance(new Vector2(player.x, player.z),
                new Vector2(mover.transform.position.x, mover.transform.position.z)), Is.LessThan(.04f));
            yield return WaitForDoor(ElevatorDoorState.Open);

            WarpPlayer(new Vector3(0f, .04f, -1.3f));
            Invoke(elevator, "RequestFromInput");
            yield return WaitForDoor(ElevatorDoorState.Closed);
            Write(input, nameof(GameplayInput.MoveAxis), Vector2.up);
            yield return new WaitForSeconds(.75f);
            Assert.That(mover.transform.position.z, Is.LessThan(-.32f));
        }

        [UnityTest]
        public IEnumerator PlayerSafetyRejectsExternalClosingUntilTheDoorsReopen()
        {
            FreezeDeviceInput();
            WarpPlayer(new Vector3(0f, .04f, -.10f));
            Assert.That(elevator.TrySetTargetOpenRatio(0f), Is.True);
            yield return WaitForDoor(ElevatorDoorState.Blocked);
            Assert.That(elevator.ActualOpenRatio, Is.GreaterThan(0f));
            yield return ObserveDoorTravel(ElevatorDoorState.Open, true);
            Assert.That(elevator.TargetOpenRatio, Is.EqualTo(1f));
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(1f).Within(.005f));

            WarpPlayer(new Vector3(0f, .04f, -1.3f));
            Assert.That(elevator.TrySetTargetOpenRatio(.5f), Is.True);
            yield return ObserveDoorTravel(ElevatorDoorState.PartiallyOpen, false);
            Assert.That(elevator.ActualOpenRatio, Is.EqualTo(.5f).Within(.005f));

            // 1인칭 F 입력에서 연결하는 문 요청 경로가 중간 개방에서도 열린다.
            Invoke(elevator, "RequestFromInput");
            yield return WaitForDoor(ElevatorDoorState.Open);
        }

        private IEnumerator ObserveDoorTravel(ElevatorDoorState destination, bool testSafetyOverride)
        {
            var left = elevator.transform.Find("Doors/LeftDoor").GetComponent<Rigidbody>();
            var right = elevator.transform.Find("Doors/RightDoor").GetComponent<Rigidbody>();
            float speed = (float)typeof(ElevatorController).GetField("doorSpeed", Private).GetValue(elevator);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (elevator.State != destination && Time.realtimeSinceStartup < deadline)
            {
                if (testSafetyOverride)
                    Assert.That(elevator.TrySetTargetOpenRatio(0f), Is.False);
                Vector3 lastLeft = left.position;
                Vector3 lastRight = right.position;
                float sampleTime = Time.fixedTime;
                yield return new WaitForFixedUpdate();
                float limit = speed * (Time.fixedTime - sampleTime) + .0015f;
                Assert.That(Vector3.Distance(left.position, lastLeft), Is.LessThanOrEqualTo(limit));
                Assert.That(Vector3.Distance(right.position, lastRight), Is.LessThanOrEqualTo(limit));
            }
            Assert.That(elevator.State, Is.EqualTo(destination));
        }

        [UnityTest]
        public IEnumerator WallsObscureCargoAndGrabHasAFiniteRange()
        {
            FreezeDeviceInput();
            WarpPlayer(new Vector3(0f, .04f, -7f));
            camera.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            CargoObject fridge = Place("Refrigerator", new Vector3(0f, .025f, -2.15f));
            Physics.SyncTransforms();
            Invoke(grabber, "TryGrab", camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.Null);

            Place(fridge.name, new Vector3(0f, .025f, -4.5f));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(new Vector3(0f, .9f, -5.75f), Quaternion.identity);
            wall.transform.localScale = new Vector3(1.7f, 1.8f, .12f);
            Physics.SyncTransforms();
            Invoke(grabber, "TryGrab", camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.Null);
            Object.Destroy(wall);
            yield return null;

            Physics.SyncTransforms();
            Invoke(grabber, "TryGrab", camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.SameAs(fridge));
            Vector3 before = fridge.Body.position;
            WarpPlayer(new Vector3(.35f, .04f, -6.9f));
            Invoke(grabber, "Update");
            Assert.That(Vector3.Distance(fridge.Body.position, before), Is.LessThan(.001f));
            yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Distance(fridge.Body.position, before), Is.LessThan(.16f));
        }

        [UnityTest]
        public IEnumerator RRestoresTheNewSceneAndCursorIsReleased()
        {
            int previous = mover.gameObject.scene.handle;
            var background = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                WarpPlayer(new Vector3(1f, .05f, -2f));
                typeof(GameplayInput).GetField("hasFocus", Private).SetValue(input, true);
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                InputSystem.Update();
                Invoke(input, "Update");
                float end = Time.realtimeSinceStartup + 5f;
                while (SceneManager.GetActiveScene().handle == previous && Time.realtimeSinceStartup < end)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(previous));
                FirstPersonMover restored = Object.FindFirstObjectByType<FirstPersonMover>();
                Assert.That(restored.transform.position.z, Is.EqualTo(-6.7f).Within(.05f));
                Assert.That(Object.FindFirstObjectByType<GameplayInput>().IsCursorCaptured, Is.False);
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

        [UnityTest]
        public IEnumerator CarryTrialMeasuresWalkSprintAndFollowingForThreeMasses()
        {
            FreezeDeviceInput();
            string[] names = { "01 SmallBox", "02 LargeBox", "Refrigerator" };
            float[] heights = { 1.43f, 1.2f, .02f };
            float[] sprint = new float[3];
            float[] follow = new float[3];
            for (int i = 0; i < names.Length; i++)
            {
                WarpPlayer(new Vector3(-1.2f, .04f, -6.5f));
                CargoObject cargo = Place(names[i], new Vector3(-1.2f, heights[i], -4.8f));
                cargo.Body.useGravity = false;
                Physics.SyncTransforms();
                Invoke(grabber, "TryGrab", camera.pixelRect.center);
                Assert.That(grabber.HeldCargo, Is.SameAs(cargo));
                Write(input, nameof(GameplayInput.HasPointer), false);
                Write(grabber, nameof(CargoGrabber.TargetPosition), grabber.TargetPosition + Vector3.right * 2f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                follow[i] = cargo.Body.linearVelocity.x;

                Write(input, nameof(GameplayInput.MoveAxis), Vector2.right);
                Write(input, nameof(GameplayInput.IsSprinting), false);
                float began = Time.time;
                float x = mover.transform.position.x;
                yield return new WaitForSeconds(.30f);
                float walking = (mover.transform.position.x - x) / (Time.time - began);

                Write(input, nameof(GameplayInput.IsSprinting), true);
                began = Time.time;
                x = mover.transform.position.x;
                yield return new WaitForSeconds(.30f);
                sprint[i] = (mover.transform.position.x - x) / (Time.time - began);
                Debug.Log($"P261 motion {names[i]} {cargo.Body.mass:F1}kg walk={walking:F2} sprint={sprint[i]:F2} follow={follow[i]:F2}");
                Assert.That(sprint[i], Is.GreaterThan(walking + .15f));
                Write(input, nameof(GameplayInput.MoveAxis), Vector2.zero);
                grabber.SetGrabbingAllowed(false);
                grabber.SetGrabbingAllowed(true);
                Assert.That(Physics.GetIgnoreCollision(capsule, cargo.GetComponentInChildren<Collider>()), Is.False);
                Place(cargo.name, new Vector3(-4.1f, heights[i], -3.4f - i));
            }

            Assert.That(sprint[0], Is.GreaterThan(sprint[1] + .25f));
            Assert.That(sprint[1], Is.GreaterThan(sprint[2] + .25f));
            Assert.That(follow[0], Is.GreaterThan(follow[1]));
            Assert.That(follow[1], Is.GreaterThan(follow[2]));
        }

        [UnityTest]
        public IEnumerator CarryHeightBlendsAndQuarterTurnChangesOnlyTheRotationTarget()
        {
            FreezeDeviceInput();
            WarpPlayer(new Vector3(0f, .04f, -6.6f));
            CargoObject fridge = Place("Refrigerator", new Vector3(0f, .025f, -4.6f));
            Physics.SyncTransforms();
            Invoke(grabber, "TryGrab", camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.SameAs(fridge));
            Vector3 initialTarget = grabber.TargetPosition;
            float currentDepth = (float)typeof(CargoGrabber).GetField("depth", Private).GetValue(grabber);
            Write(input, nameof(GameplayInput.AdjustCarryHeight), true);
            Write(input, nameof(GameplayInput.ScrollDelta), -3f);
            Invoke(grabber, "Update");
            Assert.That(initialTarget.y - grabber.TargetPosition.y, Is.InRange(0f, .45f));
            Write(input, nameof(GameplayInput.ScrollDelta), 0f);
            yield return new WaitForSeconds(.33f);
            Assert.That((float)typeof(CargoGrabber).GetField("depth", Private).GetValue(grabber), Is.EqualTo(currentDepth));
            Assert.That(grabber.TargetPosition.y, Is.LessThan(initialTarget.y - .4f));

            // 바닥에 눌린 상태와 분리해 공중에서 목표 회전의 물리 추종을 검사한다.
            Write(input, nameof(GameplayInput.ScrollDelta), 3f);
            Invoke(grabber, "Update");
            Invoke(grabber, "Update");
            Write(input, nameof(GameplayInput.ScrollDelta), 0f);
            yield return new WaitForSeconds(.75f);
            Assert.That(fridge.GetComponentInChildren<BoxCollider>().bounds.min.y, Is.GreaterThan(.16f));

            Quaternion targetBefore = ReadRotationTarget();
            Quaternion orientationBefore = fridge.Body.rotation;
            Invoke(grabber, "TurnQuarter", 1);
            Assert.That(Quaternion.Angle(targetBefore, ReadRotationTarget()), Is.EqualTo(90f).Within(.02f));
            Assert.That(Quaternion.Angle(orientationBefore, fridge.Body.rotation), Is.LessThan(.01f));
            yield return new WaitForSeconds(.65f);
            float actualTurn = Quaternion.Angle(orientationBefore, fridge.Body.rotation);
            Debug.Log($"P261 turn raised Refrigerator target 90deg, actual={actualTurn:F1}deg after 0.65s");
            Assert.That(actualTurn, Is.GreaterThan(8f));
        }

        [UnityTest]
        public IEnumerator LargeCarriedCargoRemainsOnThePlayableSideOfTheWall()
        {
            FreezeDeviceInput();
            WarpPlayer(new Vector3(-4f, .04f, -6.6f));
            CargoObject fridge = Place("Refrigerator", new Vector3(-4f, .025f, -4.8f));
            Physics.SyncTransforms();
            Invoke(grabber, "TryGrab", camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.SameAs(fridge));
            Write(input, nameof(GameplayInput.HasPointer), false);
            Write(grabber, nameof(CargoGrabber.TargetPosition), grabber.TargetPosition + Vector3.left * 2.8f);
            Invoke(grabber, "TurnQuarter", -1);
            yield return new WaitForSeconds(1.1f);
            foreach (Collider part in fridge.GetComponentsInChildren<Collider>())
                Assert.That(part.bounds.min.x, Is.GreaterThan(-5.08f), part.name);
            grabber.SetGrabbingAllowed(false);
            foreach (Collider part in fridge.GetComponentsInChildren<Collider>())
                Assert.That(Physics.GetIgnoreCollision(capsule, part), Is.False);
        }

        [UnityTest]
        public IEnumerator CrouchingPreservesFootHeightAndWonTStandUnderACompoundCargoPart()
        {
            FreezeDeviceInput();
            WarpPlayer(new Vector3(-1.2f, .04f, -6.8f));
            yield return new WaitForSeconds(.3f);
            float foot = capsule.bounds.min.y;
            Write(input, nameof(GameplayInput.IsCrouching), true);
            yield return new WaitForSeconds(.23f);
            Assert.That(mover.IsCrouched, Is.True);
            Assert.That(capsule.bounds.min.y, Is.EqualTo(foot).Within(.04f));
            Assert.That(camera.transform.localPosition.y, Is.LessThan(1.05f));

            CargoObject desk = Place("Desk", new Vector3(-1.2f, .52f, -6.8f));
            desk.Body.isKinematic = true;
            Physics.SyncTransforms();
            Write(input, nameof(GameplayInput.IsCrouching), false);
            yield return new WaitForSeconds(.12f);
            Assert.That(mover.IsCrouched, Is.True);
            Write(input, nameof(GameplayInput.MoveAxis), Vector2.down);
            yield return new WaitForSeconds(.65f);
            Assert.That(mover.transform.position.z, Is.LessThan(-7.35f));
            Assert.That(mover.IsCrouched, Is.False);
        }

        [UnityTest]
        public IEnumerator PackedElevatorOpensFromItsRearCornerAndAllowsCrouchedExit()
        {
            FreezeDeviceInput();
            Place("02 LargeBox", new Vector3(-1.45f, .025f, 1.35f));
            CargoObject desk = Place("Desk", new Vector3(1.45f, .025f, .75f));
            WarpPlayer(new Vector3(1.95f, .04f, 2.06f));
            Physics.SyncTransforms();
            Assert.That(elevator.IsInteractionInRange, Is.True);
            Invoke(elevator, "RequestFromInput");
            yield return WaitForDoor(ElevatorDoorState.Closed);
            Invoke(elevator, "RequestFromInput");
            yield return WaitForDoor(ElevatorDoorState.Open);

            WarpPlayer(new Vector3(1.55f, .04f, 1.8f));
            mover.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            camera.transform.localRotation = Quaternion.Euler(34f, 0f, 0f);
            Physics.SyncTransforms();
            Invoke(grabber, "TryGrab", camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.SameAs(desk));
            Vector3 before = desk.Body.position;
            Write(input, nameof(GameplayInput.HasPointer), false);
            Write(grabber, nameof(CargoGrabber.TargetPosition), grabber.TargetPosition + Vector3.right * .42f);
            yield return new WaitForSeconds(.55f);
            Assert.That(Vector3.Distance(before, desk.Body.position), Is.GreaterThan(.14f));
            grabber.SetGrabbingAllowed(false);
            grabber.SetGrabbingAllowed(true);

            WarpPlayer(new Vector3(0f, .04f, .72f));
            camera.transform.localRotation = Quaternion.identity;
            Write(input, nameof(GameplayInput.IsCrouching), true);
            Write(input, nameof(GameplayInput.MoveAxis), Vector2.down);
            yield return new WaitForSeconds(1f);
            Assert.That(mover.IsCrouched, Is.True);
            Assert.That(mover.transform.position.z, Is.LessThan(-.55f));
            Assert.That(elevator.IsInteractionInRange, Is.True);
        }

        [UnityTest]
        public IEnumerator WalkingIntoALightBoxCanClearPartOfTheAisle()
        {
            FreezeDeviceInput();
            WarpPlayer(new Vector3(-2f, .04f, -6.6f));
            CargoObject box = Place("01 SmallBox", new Vector3(-2f, .03f, -5.8f));
            Physics.SyncTransforms();
            float start = box.Body.position.z;
            Write(input, nameof(GameplayInput.MoveAxis), Vector2.up);
            yield return new WaitForSeconds(.8f);
            Assert.That(box.Body.position.z - start, Is.GreaterThan(.22f));
        }

        private Quaternion ReadRotationTarget() =>
            (Quaternion)typeof(CargoGrabber).GetField("targetRotation", Private).GetValue(grabber);

        [UnityTest]
        public IEnumerator LoweringFourBulkyShapesReducesMeasuredCentralOcclusion()
        {
#if UNITY_EDITOR
            FreezeDeviceInput();
            WarpPlayer(new Vector3(-2f, .04f, -6.6f));
            string[] names = { "Refrigerator", "Sofa", "Bed", "Ladder" };
            float[] heights = { .55f, 1.13f, 1.26f, 1.63f };
            for (int i = 0; i < names.Length; i++)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/_Game/Prefabs/StressCargo/{names[i]}.prefab");
                GameObject instance = Object.Instantiate(prefab,
                    new Vector3(-2f, heights[i], -4.45f), Quaternion.identity);
                CargoObject cargo = instance.GetComponent<CargoObject>();
                Physics.SyncTransforms();
                Invoke(grabber, "TryGrab", camera.pixelRect.center);
                Assert.That(grabber.HeldCargo, Is.SameAs(cargo));
                int before = CountBlockedSamples(cargo.Body);
                Write(input, nameof(GameplayInput.AdjustCarryHeight), true);
                Write(input, nameof(GameplayInput.ScrollDelta), -3f);
                Invoke(grabber, "Update");
                Invoke(grabber, "Update");
                Write(input, nameof(GameplayInput.ScrollDelta), 0f);
                yield return new WaitForSeconds(.9f);
                int after = CountBlockedSamples(cargo.Body);
                Debug.Log($"P261 sight {names[i]} center rays {before}/25 -> {after}/25");
                Assert.That(grabber.HeldCargo, Is.SameAs(cargo));
                Assert.That(before, Is.GreaterThan(0), names[i]);
                Assert.That(after, Is.LessThan(before), names[i]);
                grabber.SetGrabbingAllowed(false);
                grabber.SetGrabbingAllowed(true);
                Object.Destroy(instance);
                yield return null;
            }
#else
            Assert.Ignore("프리팹 시야 검사는 Editor PlayMode에서 실행합니다.");
            yield break;
#endif
        }

        private int CountBlockedSamples(Rigidbody body)
        {
            int count = 0;
            for (int x = -2; x <= 2; x++)
                for (int y = -2; y <= 2; y++)
                {
                    Ray ray = camera.ViewportPointToRay(new Vector3(.5f + x * .06f, .5f + y * .05f, 0f));
                    if (Physics.Raycast(ray, out RaycastHit hit, 4f, 1 << LayerMask.NameToLayer("Cargo"),
                        QueryTriggerInteraction.Ignore) && hit.rigidbody == body)
                        count++;
                }
            return count;
        }

        private void FreezeDeviceInput()
        {
            input.enabled = false;
            Write(input, nameof(GameplayInput.IsCursorCaptured), true);
            Write(input, nameof(GameplayInput.HasPointer), true);
        }

        private void WarpPlayer(Vector3 point)
        {
            mover.transform.position = point;
            mover.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
        }

        private static CargoObject Place(string name, Vector3 point)
        {
            var item = GameObject.Find(name).GetComponent<CargoObject>();
            item.Body.interpolation = RigidbodyInterpolation.None;
            item.transform.SetPositionAndRotation(point, Quaternion.identity);
            item.Body.linearVelocity = Vector3.zero;
            return item;
        }

        private IEnumerator WaitForDoor(ElevatorDoorState target)
        {
            float end = Time.realtimeSinceStartup + 8f;
            while (elevator.State != target && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.That(elevator.State, Is.EqualTo(target));
        }

        private static void Write(object target, string property, object value) =>
            target.GetType().GetProperty(property).SetValue(target, value);

        private static void Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private).Invoke(target, args);
    }
}
