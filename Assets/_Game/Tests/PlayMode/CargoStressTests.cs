using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace ItWillFit.Tests
{
    public sealed class CargoStressTests
    {
        private const string SceneRoot = "Assets/_Game/Scenes/";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnityTest]
        public IEnumerator ExtremeStartsWithDistinctAndSeparatedCargo()
        {
            yield return Load("CargoStressTest");
            var cargo = Object.FindObjectsByType<CargoObject>(FindObjectsSortMode.None);
            Assert.That(cargo.Length, Is.EqualTo(16));
            var types = new HashSet<string>();
            foreach (CargoObject item in cargo)
            {
                types.Add(item.name.Substring(3));
                Assert.That(item.CanGrab);
                Assert.That(item.GetComponentsInChildren<Rigidbody>().Length, Is.EqualTo(1));
                foreach (Collider part in item.GetComponentsInChildren<Collider>())
                {
                    Assert.That(part.bounds.max.z, Is.LessThan(-.17f));
                    Assert.That(part.attachedRigidbody, Is.SameAs(item.Body));
                    if (part is MeshCollider mesh)
                        Assert.That(mesh.convex);
                }
            }

            Assert.That(types.Count, Is.EqualTo(12));
            AssertSeparated(cargo);
            Assert.That(Object.FindFirstObjectByType<ElevatorCargoZone>().OverlapCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BasicPackingSettlesAndTheDoorCloses()
        {
            yield return Load("CargoStressBasic");
            // 해법의 초기 자세를 검증용으로 배치한 뒤 중력과 충돌에 맡긴다.
            Place("01 SmallBox", new Vector3(-1.65f,.045f,.55f));
            Place("02 LargeBox", new Vector3(-.65f,.045f,1.65f));
            Place("03 Drum", new Vector3(.55f,.045f,1.65f));
            Place("04 Dumbbell", new Vector3(1.58f,.045f,1.65f));
            Place("05 SmallBox", new Vector3(1.58f,.045f,.55f));
            Place("06 SmallBox", new Vector3(-.65f,.755f,1.65f));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(1.4f);

            var zone = Object.FindFirstObjectByType<ElevatorCargoZone>();
            var elevator = Object.FindFirstObjectByType<ElevatorController>();
            Assert.That(zone.OverlapCount, Is.EqualTo(6));
            elevator.RequestToggle();
            yield return WaitForDoor(elevator, ElevatorDoorState.Closed);
            yield return new WaitForSeconds(1f);
            Assert.That(zone.OverlapCount, Is.EqualTo(6));
            var cargo = Object.FindObjectsByType<CargoObject>(FindObjectsSortMode.None);
            Bounds interior = zone.GetComponent<BoxCollider>().bounds;
            interior.Expand(.04f);
            foreach (CargoObject item in cargo)
            {
                Assert.That(item.Body.linearVelocity.magnitude, Is.LessThan(.05f), item.name);
                foreach (Collider part in item.GetComponentsInChildren<Collider>())
                    Assert.That(interior.Contains(part.bounds.min) && interior.Contains(part.bounds.max), item.name);
            }

            AssertSeparated(cargo);
        }

        [UnityTest]
        public IEnumerator DeskAcceptsCargoBelowAndEachPartHighlightsAfterChildRaycast()
        {
            yield return Load("CargoStressCompound");
            CargoObject desk = Place("01 Desk", new Vector3(-1.25f,.025f,1.25f));
            CargoObject box = Place("02 SmallBox", new Vector3(-1.25f,.025f,1.25f));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.35f);
            AssertSeparated(new[] { desk, box });
            Assert.That(Object.FindFirstObjectByType<ElevatorCargoZone>().OverlapCount, Is.EqualTo(2));

            var grabber = Object.FindFirstObjectByType<CargoGrabber>();
            Vector2 pointer = Camera.main.WorldToScreenPoint(desk.transform.Find("Top").position);
            typeof(CargoGrabber).GetMethod("TryGrab", Private).Invoke(grabber,new object[] { pointer });
            Assert.That(grabber.HeldCargo, Is.SameAs(desk));
            yield return null;
            var block = new MaterialPropertyBlock();
            foreach (Renderer part in desk.GetComponentsInChildren<Renderer>())
            {
                part.GetPropertyBlock(block);
                Assert.That(block.isEmpty, Is.False, part.name);
            }

            grabber.SetGrabbingAllowed(false);
            yield return null;
            foreach (Renderer part in desk.GetComponentsInChildren<Renderer>())
            {
                part.GetPropertyBlock(block);
                Assert.That(block.isEmpty, Is.True, part.name);
            }
        }

        [UnityTest]
        public IEnumerator CompoundLadderBlocksDoorAndDrumRollsWithPhysics()
        {
            yield return Load("CargoStressTest");
            CargoObject ladder = Place("05 Ladder", new Vector3(0,.018f,-.10f), Quaternion.Euler(0,29,0));
            Physics.SyncTransforms();
            var elevator = Object.FindFirstObjectByType<ElevatorController>();
            elevator.RequestToggle();
            yield return WaitForDoor(elevator, ElevatorDoorState.Blocked);
            Assert.That(ladder.Body.linearVelocity.magnitude, Is.LessThan(.5f));
            yield return WaitForDoor(elevator, ElevatorDoorState.Open);

            CargoObject drum = Place("08 Drum", new Vector3(-5f,.02f,-2f));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.25f);
            Quaternion start = drum.Body.rotation;
            Vector3 position = drum.Body.position;
            drum.Body.AddForce(Vector3.back * 1.4f, ForceMode.VelocityChange);
            yield return new WaitForSeconds(.6f);
            Assert.That(Quaternion.Angle(start,drum.Body.rotation), Is.GreaterThan(12f));
            Assert.That(drum.Body.position.z, Is.LessThan(position.z-.12f));
        }

        [UnityTest]
        public IEnumerator LongCargoRotatesAgainstSideWallWithoutCrossingIt()
        {
            yield return Load("CargoStressCompound");
            CargoObject ladder = Place("05 Ladder",new Vector3(1.10f,.48f,1.15f));
            ladder.Body.useGravity = false;
            Physics.SyncTransforms();
            ladder.Body.AddTorque(Vector3.up * 1.2f,ForceMode.VelocityChange);
            ladder.Body.AddForce(Vector3.right * 1.8f,ForceMode.VelocityChange);
            float maxX = float.NegativeInfinity;
            float end = Time.time+.9f;
            while (Time.time < end)
            {
                foreach (Collider part in ladder.GetComponentsInChildren<Collider>())
                    maxX = Mathf.Max(maxX,part.bounds.max.x);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(Quaternion.Angle(Quaternion.identity,ladder.Body.rotation),Is.GreaterThan(5f));
            Assert.That(maxX,Is.LessThan(2.42f));
        }

        [UnityTest]
        public IEnumerator RemovingSupportTransfersMotionThroughThreeBodies()
        {
            yield return Load("CargoStressTest");
            CargoObject support = Place("10 SmallBox",new Vector3(-5f,.012f,-4f));
            CargoObject middle = Place("09 LargeBox",new Vector3(-5f,.475f,-4f));
            CargoObject top = Place("13 SmallBox",new Vector3(-4.76f,1.19f,-4f));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.75f);
            float topY = top.Body.position.y;
            float middleY = middle.Body.position.y;
            Vector3 supportStart = support.Body.position;
            for (int i = 0; i < 12; i++)
            {
                support.Body.AddForce(Vector3.left * 120f, ForceMode.Acceleration);
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(1.1f);
            Assert.That(support.Body.position.x, Is.LessThan(supportStart.x-.72f), "지지대 인출");
            Assert.That(middle.Body.position.y, Is.LessThan(middleY-.15f),
                $"가운데 화물 낙하. 지지대 {support.Body.position}, 가운데 {middle.Body.position}");
            Assert.That(top.Body.position.y, Is.LessThan(topY-.2f), "맨 위 화물 낙하");
        }

        [UnityTest]
        public IEnumerator RestartRestoresTheExtremeLayout()
        {
            yield return Load("CargoStressTest");
            var input = Object.FindFirstObjectByType<GameplayInput>();
            var camera = Camera.main;
            int originalScene = camera.gameObject.scene.handle;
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
                Place("01 Refrigerator", new Vector3(0,.025f,1f));
                typeof(GameplayInput).GetField("hasFocus",Private).SetValue(input,true);
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));
                InputSystem.Update();
                typeof(GameplayInput).GetMethod("Update",Private).Invoke(input,null);
                float deadline = Time.realtimeSinceStartup+5f;
                while (SceneManager.GetActiveScene().handle == originalScene && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(originalScene));
                Assert.That(GameObject.Find("01 Refrigerator").transform.position.z, Is.LessThan(-1f));
                Assert.That(Object.FindObjectsByType<CargoObject>(FindObjectsSortMode.None).Length, Is.EqualTo(16));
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

        private static IEnumerator Load(string name)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(SceneRoot+name+".unity",new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("이 테스트는 Editor PlayMode에서 실행합니다.");
            yield break;
#endif
        }

        private static CargoObject Place(string name, Vector3 position, Quaternion rotation = default)
        {
            var cargo = GameObject.Find(name).GetComponent<CargoObject>();
            cargo.Body.interpolation = RigidbodyInterpolation.None;
            cargo.transform.SetPositionAndRotation(position, rotation == default ? Quaternion.identity : rotation);
            cargo.Body.linearVelocity = Vector3.zero;
            cargo.Body.angularVelocity = Vector3.zero;
            return cargo;
        }

        private static IEnumerator WaitForDoor(ElevatorController elevator, ElevatorDoorState state)
        {
            float deadline = Time.realtimeSinceStartup + 8f;
            while (elevator.State != state && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(elevator.State, Is.EqualTo(state));
        }

        private static void AssertSeparated(CargoObject[] cargo)
        {
            for (int i=0;i<cargo.Length;i++)
                for (int j=i+1;j<cargo.Length;j++)
                    foreach (Collider a in cargo[i].GetComponentsInChildren<Collider>())
                        foreach (Collider b in cargo[j].GetComponentsInChildren<Collider>())
                        {
                            if (!a.bounds.Intersects(b.bounds))
                                continue;
                            bool overlap = Physics.ComputePenetration(a,a.transform.position,a.transform.rotation,
                                b,b.transform.position,b.transform.rotation,out _,out float depth);
                            Assert.That(!overlap || depth <= .015f,$"{cargo[i].name} / {cargo[j].name}: {depth:F3}m");
                        }
        }
    }
}
