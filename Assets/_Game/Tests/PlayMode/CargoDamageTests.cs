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
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace ItWillFit.Tests
{
    public sealed class CargoDamageTests
    {
        private const string ScenePath = "Assets/_Game/Scenes/CargoFirstPersonPrototype.unity";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject rig;

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            rig = new GameObject("Damage test fixtures");
#else
            Assert.Ignore("화물 피해 검증은 Editor PlayMode에서 실행합니다.");
            yield break;
#endif
        }

        [UnityTearDown]
        public IEnumerator ClearFixtures()
        {
            if (rig != null)
                Object.Destroy(rig);
            yield return null;
        }

        [UnityTest]
        public IEnumerator InstancesOwnHpAndValueLossTelescopesThroughDestruction()
        {
            CargoHealth first = Spawn("Refrigerator", new Vector3(16f, 4f, 0f));
            CargoHealth second = Spawn("Refrigerator", new Vector3(18f, 4f, 0f));
            Assert.That(first.Definition, Is.SameAs(second.Definition));
            int destroyed = 0;
            int events = 0;
            int eventLoss = 0;
            first.Destroyed += _ => destroyed++;
            first.DamageApplied += (_, change) => { events++; eventLoss += change.ValueLost; };
            first.ApplyDamage(-4);
            first.ApplyDamage(35);
            Assert.That(first.CurrentHp, Is.EqualTo(65));
            Assert.That(first.CurrentValue, Is.EqualTo(780));
            Assert.That(first.TotalLoss, Is.EqualTo(420));
            Assert.That(second.CurrentHp, Is.EqualTo(100));
            Assert.That(second.CurrentValue, Is.EqualTo(1200));
            first.ApplyDamage(int.MaxValue);
            first.ApplyDamage(1);
            Assert.That(first.CurrentHp, Is.Zero);
            Assert.That(first.HpRatio, Is.Zero);
            Assert.That(first.CurrentValue, Is.Zero);
            Assert.That(first.TotalLoss, Is.EqualTo(1200));
            Assert.That(eventLoss, Is.EqualTo(first.TotalLoss));
            Assert.That(events, Is.EqualTo(2));
            Assert.That(destroyed, Is.EqualTo(1));
            Assert.That(first.GetComponent<CargoObject>().CanGrab, Is.False);
            Assert.That(second.GetComponent<CargoObject>().CanGrab, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DropSeriesSeparatesPlacementFromImpacts()
        {
            Wall("Floor",new Vector3(18f,-.12f,0f),new Vector3(12f,.24f,9f));
            float[] heights = { .06f, .60f, 1.60f };
            var boxes = new List<CargoHealth>();
            for (int i=0; i<heights.Length; i++)
                boxes.Add(Spawn("SmallBox", new Vector3(15f+i*3f,heights[i],0f)));

            yield return new WaitForSeconds(1.3f);
            for (int i=0; i<heights.Length; i++)
                Report($"drop {heights[i]:F2}m", boxes[i]);
            Assert.That(boxes[0].TotalLoss, Is.Zero);
            Assert.That(boxes[1].LastDamage.AppliedHp, Is.GreaterThan(0));
            Assert.That(boxes[2].LastDamage.AppliedHp, Is.GreaterThan(boxes[1].LastDamage.AppliedHp));
            int loss = boxes[2].TotalLoss;
            yield return new WaitForSeconds(.7f);
            Assert.That(boxes[2].TotalLoss, Is.EqualTo(loss));
        }

        [UnityTest]
        public IEnumerator SoftWallContactIsFreeAndHardWallContactCostsValue()
        {
            Wall("Damage wall",new Vector3(19f,2f,2f),new Vector3(8f,4f,.2f));
            CargoHealth gentle = Spawn("LargeBox",new Vector3(17f,.65f,1.3f), false);
            CargoHealth violent = Spawn("LargeBox",new Vector3(21f,.65f,-.1f), false);
            Body(gentle).linearVelocity = Vector3.forward * .65f;
            Body(violent).linearVelocity = Vector3.forward * 6f;
            yield return new WaitForSeconds(.85f);
            Report("wall 0.65m/s",gentle);
            Report("wall 6m/s",violent);
            Assert.That(gentle.CurrentHp, Is.EqualTo(gentle.MaxHp));
            Assert.That(violent.CurrentHp, Is.LessThan(violent.MaxHp));
            Assert.That(violent.LastDamage.Impact.Source.name, Is.EqualTo("Damage wall"));
        }

        [UnityTest]
        public IEnumerator CompoundWallContactCostsOnceAndRearmsAfterSeparation()
        {
            Wall("Compound wall",new Vector3(18f,2f,2f),new Vector3(8f,4f,.2f));
            CargoHealth box = Spawn("LargeBox",new Vector3(18f,.7f,.8f), false);
            var extra = new GameObject("Second contact box");
            extra.transform.SetParent(box.transform,false);
            extra.transform.localPosition = new Vector3(.84f,.35f,0f);
            extra.AddComponent<BoxCollider>().size = new Vector3(.85f,.7f,.72f);
            Rigidbody body = Body(box);
            body.constraints = RigidbodyConstraints.FreezeRotation;
            int count = 0;
            int eventsLoss = 0;
            box.DamageApplied += (_, loss) => { count++; eventsLoss += loss.ValueLost; };
            Physics.SyncTransforms();
            body.linearVelocity = Vector3.forward * 5f;
            yield return new WaitForSeconds(.48f);
            Assert.That(count, Is.EqualTo(1));
            for (int i = 0; i < 12; i++)
            {
                body.AddForce(Vector3.forward * 35f, ForceMode.Force);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(count, Is.EqualTo(1));
            body.position = new Vector3(18f,.7f,.55f);
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            body.linearVelocity = Vector3.forward * 5f;
            yield return new WaitForSeconds(.5f);
            Assert.That(count, Is.EqualTo(2));
            Assert.That(eventsLoss, Is.EqualTo(box.TotalLoss));
        }

        [UnityTest]
        public IEnumerator ChainImpactDamagesBothSidesAndThenTheNextCargo()
        {
            CargoHealth heavy = Spawn("LargeBox", new Vector3(18f,1f,-2.3f), false);
            CargoHealth first = Spawn("SmallBox", new Vector3(18f,1f,-1f), false);
            CargoHealth second = Spawn("SmallBox", new Vector3(18f,1f,-.1f), false);
            foreach (CargoHealth item in new[] {heavy,first,second})
                Body(item).constraints = RigidbodyConstraints.FreezeRotation;
            Body(heavy).linearVelocity = Vector3.forward * 8f;
            yield return new WaitForSeconds(.85f);
            Report("chain 6kg striker",heavy);
            Report("chain 1.5kg first",first);
            Report("chain 1.5kg second",second);
            Assert.That(heavy.TotalLoss, Is.GreaterThan(0));
            Assert.That(first.TotalLoss, Is.GreaterThan(0));
            Assert.That(second.TotalLoss, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator HeavyCargoFallingOntoLightCargoCausesDamage()
        {
            Wall("Landing floor",new Vector3(18f,-.1f,0f),new Vector3(5f,.2f,5f));
            CargoHealth light = Spawn("SmallBox",new Vector3(18f,.015f,0f));
            yield return new WaitForSeconds(.3f);
            CargoHealth heavy = Spawn("LargeBox",new Vector3(18f,1.85f,0f));
            yield return new WaitForSeconds(.9f);
            Report("6kg falls on 1.5kg target",light);
            Report("6kg falling cargo",heavy);
            Assert.That(light.CurrentHp, Is.LessThan(light.MaxHp));
            Assert.That(heavy.CurrentHp, Is.LessThan(heavy.MaxHp));
        }

        [UnityTest]
        public IEnumerator OpposingMovingCargoBothTakeDamageOnlyOnce()
        {
            CargoHealth heavy = Spawn("LargeBox", new Vector3(18f, 1f, -1f), false);
            CargoHealth light = Spawn("SmallBox", new Vector3(18f, 1f, 1f), false);
            Body(heavy).constraints = Body(light).constraints = RigidbodyConstraints.FreezeRotation;
            int heavyHits = 0;
            int lightHits = 0;
            heavy.DamageApplied += (_, _) => heavyHits++;
            light.DamageApplied += (_, _) => lightHits++;
            Body(heavy).linearVelocity = Vector3.forward * 5f;
            Body(light).linearVelocity = Vector3.back * 5f;
            yield return new WaitForSeconds(.4f);
            Assert.That(heavyHits, Is.EqualTo(1));
            Assert.That(lightHits, Is.EqualTo(1));
            Assert.That(heavy.TotalLoss, Is.Positive);
            Assert.That(light.TotalLoss, Is.Positive);
            Report("head-on heavy cargo", heavy);
            Report("head-on light cargo", light);
        }

        [UnityTest]
        public IEnumerator HeldCargoBreaksReleasesAndRetainsItsSettlementRecord()
        {
            var input = Object.FindFirstObjectByType<GameplayInput>();
            input.enabled = false;
            var grabber = Object.FindFirstObjectByType<CargoGrabber>();
            Camera camera = Camera.main;
            Vector3 eye = camera.transform.position;
            CargoHealth box = Spawn("SmallBox", eye + camera.transform.forward * 1.55f - Vector3.up * .22f, false);
            Physics.SyncTransforms();
            Invoke(grabber,"TryGrab",camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.SameAs(box.GetComponent<CargoObject>()));
            Wall("Held cargo wall",box.transform.position+new Vector3(.31f,.4f,0f),new Vector3(.06f,2f,2f));
            Physics.SyncTransforms();
            Body(box).linearVelocity = Vector3.right * 7f;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Report("held cargo against wall",box);
            Assert.That(box.CurrentHp, Is.LessThan(box.MaxHp));
            Assert.That(grabber.HeldCargo, Is.SameAs(box.GetComponent<CargoObject>()));

            var capsule = Object.FindFirstObjectByType<CharacterController>();
            var parts = box.GetComponentsInChildren<Collider>();
            Assert.That(Physics.GetIgnoreCollision(capsule, parts[0]), Is.True);
            int broken = 0;
            int lastLoss = 0;
            box.Destroyed += _ => broken++;
            box.DamageApplied += (_, damage) => lastLoss += damage.ValueLost;
            int remainingValue = box.CurrentValue;
            box.ApplyDamage(int.MaxValue);
            box.ApplyDamage(int.MaxValue);
            Assert.That(grabber.HeldCargo, Is.Null);
            Assert.That(Physics.GetIgnoreCollision(capsule, parts[0]), Is.False);
            Assert.That(Body(box).isKinematic && !Body(box).detectCollisions);
            foreach (Collider part in parts)
                Assert.That(part.enabled, Is.False);
            foreach (Renderer visual in box.GetComponentsInChildren<Renderer>())
                Assert.That(visual.enabled, Is.False);
            Physics.SyncTransforms();
            Invoke(grabber,"TryGrab",camera.pixelRect.center);
            Assert.That(grabber.HeldCargo, Is.Null);
            Assert.That(box.IsDestroyed);
            Assert.That(broken, Is.EqualTo(1));
            Assert.That(lastLoss, Is.EqualTo(remainingValue));
            Assert.That(box.TotalLoss, Is.EqualTo(box.InitialValue));
            Assert.That(box.CurrentValue, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DoorContactsAreExcludedFromGeneralDamage()
        {
            GameObject panel = Wall("Door test panel", new Vector3(18f,1f,1.5f), new Vector3(4f,3f,.3f));
            panel.AddComponent<Rigidbody>().isKinematic = true;
            panel.AddComponent<ElevatorDoor>();
            CargoHealth cargo = Spawn("SmallBox",new Vector3(18f,1f,0f), false);
            Body(cargo).linearVelocity = Vector3.forward * 6f;
            yield return new WaitForSeconds(.45f);
            Assert.That(Body(cargo).linearVelocity.z, Is.LessThan(1f));
            Assert.That(cargo.CurrentHp, Is.EqualTo(cargo.MaxHp));
            Assert.That(cargo.TotalLoss, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RestartResetsEveryLoadedCargoAndHudTotals()
        {
            CargoHealth target = GameObject.Find("Refrigerator").GetComponent<CargoHealth>();
            target.ApplyDamage(35);
            var hud = Object.FindFirstObjectByType<CargoDamageHud>();
            Assert.That(hud, Is.Not.Null, "임시 HUD가 1인칭 씬에 저장되어야 합니다.");
            var totals = (UnityEngine.UI.Text)typeof(CargoDamageHud).GetField("totals", Private).GetValue(hud);
            StringAssert.Contains("$420", totals.text);
            var input = Object.FindFirstObjectByType<GameplayInput>();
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
                int scene = input.gameObject.scene.handle;
                typeof(GameplayInput).GetField("hasFocus", Private).SetValue(input, true);
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));
                InputSystem.Update();
                Invoke(input,"Update");
                float deadline = Time.realtimeSinceStartup+5f;
                while (SceneManager.GetActiveScene().handle == scene && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;
                Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(scene));
                CargoHealth[] cargo = Object.FindObjectsByType<CargoHealth>(FindObjectsSortMode.None);
                Assert.That(cargo.Length, Is.EqualTo(8));
                foreach (CargoHealth item in cargo)
                {
                    Assert.That(item.CurrentHp, Is.EqualTo(item.MaxHp));
                    Assert.That(item.TotalLoss, Is.Zero);
                }
                hud = Object.FindFirstObjectByType<CargoDamageHud>();
                totals = (UnityEngine.UI.Text)typeof(CargoDamageHud).GetField("totals", Private).GetValue(hud);
                StringAssert.Contains("$0", totals.text);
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

        private CargoHealth Spawn(string name, Vector3 position, bool gravity = true)
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/StressCargo/{name}.prefab");
            var item = Object.Instantiate(prefab, position, Quaternion.identity, rig.transform);
            item.GetComponent<Rigidbody>().useGravity = gravity;
            return item.GetComponent<CargoHealth>();
#else
            return null;
#endif
        }

        private GameObject Wall(string name, Vector3 center, Vector3 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(rig.transform,false);
            wall.transform.position = center;
            wall.AddComponent<BoxCollider>().size = size;
            return wall;
        }

        private static Rigidbody Body(CargoHealth health) => health.GetComponent<Rigidbody>();

        private static void Report(string scenario, CargoHealth item)
        {
            CargoDamage last = item.LastDamage;
            Debug.Log($"P3A {scenario} | impulse={last.Impact.Impulse:F2} Ns speed={last.Impact.NormalSpeed:F2} m/s " +
                $"hp={item.CurrentHp}/{item.MaxHp} last={last.AppliedHp} loss=${item.TotalLoss} value=${item.CurrentValue}");
        }

        private static void Invoke(object target, string method, params object[] arguments) =>
            target.GetType().GetMethod(method, Private).Invoke(target, arguments);
    }
}
