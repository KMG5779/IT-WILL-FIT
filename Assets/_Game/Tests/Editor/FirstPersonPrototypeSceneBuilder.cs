using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ItWillFit.Editor
{
    internal static class FirstPersonPrototypeSceneBuilder
    {
        private const string BaseScene = "Assets/_Game/Scenes/CargoStressBasic.unity";
        private const string ScenePath = "Assets/_Game/Scenes/CargoFirstPersonPrototype.unity";
        private const int PlayerLayer = 2; // 기본 Ignore Raycast 레이어. 문 경로 검사에는 명시적으로 포함한다.

        [MenuItem("Tools/IT WILL FIT/1인칭 프로토타입 열기")]
        private static void Open()
        {
            Build();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static void Build()
        {
            bool created = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null;
            if (created && !AssetDatabase.CopyAsset(BaseScene, ScenePath))
                throw new InvalidOperationException("기본 적재 씬을 복제하지 못했습니다.");

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            else if (scene.isDirty)
                throw new InvalidOperationException("열려 있는 1인칭 씬에 저장되지 않은 변경이 있습니다.");
            try
            {
                if (created)
                    Configure(scene);
                else
                {
                    ConfigureDoorSafety(Root(scene, "Elevator Test Area").GetComponent<ElevatorController>(),
                        Root(scene, "Player").GetComponent<CharacterController>());
                    ConfigureUI(Root(scene, "Prototype Controls").transform);
                }
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("1인칭 테스트 씬을 저장하지 못했습니다.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Configure(Scene scene)
        {
            SceneManager.SetActiveScene(scene);
            var elevator = Root(scene, "Elevator Test Area").GetComponent<ElevatorController>();
            GameObject interaction = Root(scene, "Cargo Interaction");
            GameplayInput input = interaction.GetComponent<GameplayInput>();
            CargoGrabber grabber = interaction.GetComponent<CargoGrabber>();
            var player = new GameObject("Player") { layer = PlayerLayer };
            player.transform.position = new Vector3(0f, 0.04f, -6.7f);
            CharacterController capsule = player.AddComponent<CharacterController>();
            capsule.height = 1.8f;
            capsule.radius = 0.30f;
            capsule.center = new Vector3(0f, .9f, 0f);
            capsule.stepOffset = .22f;
            capsule.skinWidth = .03f;
            capsule.minMoveDistance = 0f;

            Camera camera = Root(scene, "Fixed Camera").GetComponent<Camera>();
            camera.name = "First Person Camera";
            camera.transform.SetParent(player.transform, false);
            camera.transform.SetLocalPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.identity);
            camera.orthographic = false;
            camera.fieldOfView = 70f;
            camera.nearClipPlane = .06f;
            if (camera.GetComponent<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();

            var mover = new SerializedObject(player.AddComponent<FirstPersonMover>());
            Reference(mover, "input", input);
            Reference(mover, "grabber", grabber);
            Reference(mover, "eyes", camera);
            mover.ApplyModifiedPropertiesWithoutUndo();

            var controls = new SerializedObject(input);
            Reference(controls, "firstPersonCamera", camera);
            controls.ApplyModifiedPropertiesWithoutUndo();

            var carry = new SerializedObject(grabber);
            Reference(carry, "viewCamera", camera);
            Reference(carry, "carrier", capsule);
            carry.FindProperty("rayDistance").floatValue = 3.2f;
            carry.FindProperty("minDepth").floatValue = .90f;
            carry.FindProperty("maxDepth").floatValue = 3f;
            carry.FindProperty("depthPerScroll").floatValue = .25f;
            carry.ApplyModifiedPropertiesWithoutUndo();

            var keypad = new GameObject("Door interaction point");
            keypad.transform.SetParent(elevator.transform, false);
            keypad.transform.localPosition = new Vector3(0f, 1.15f, -.1f);
            var elevatorConfig = new SerializedObject(elevator);
            Reference(elevatorConfig, "interactionOrigin", camera.transform);
            Reference(elevatorConfig, "interactionPoint", keypad.transform);
            elevatorConfig.ApplyModifiedPropertiesWithoutUndo();
            ConfigureDoorSafety(elevator, capsule);

            Transform cargo = Root(scene, "Cargo").transform;
            AddCargo(scene, cargo, grabber, "Refrigerator", new Vector3(-3.65f, .015f, -4.8f));
            AddCargo(scene, cargo, grabber, "Desk", new Vector3(3.65f, .015f, -4.8f));
            AddCorridor();
            ConfigureUI(Root(scene, "Prototype Controls").transform);
        }

        private static void ConfigureDoorSafety(ElevatorController elevator, CharacterController capsule)
        {
            var elevatorConfig = new SerializedObject(elevator);
            Reference(elevatorConfig, "interiorInteractionZone",
                elevator.GetComponentInChildren<ElevatorCargoZone>().GetComponent<BoxCollider>());
            elevatorConfig.ApplyModifiedPropertiesWithoutUndo();
            foreach (ElevatorDoor door in elevator.GetComponentsInChildren<ElevatorDoor>())
            {
                var settings = new SerializedObject(door);
                Reference(settings, "protectedPlayer", capsule);
                settings.FindProperty("obstacleLayers").intValue &= ~(1 << PlayerLayer);
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AddCargo(Scene scene, Transform parent, CargoGrabber grabber, string name, Vector3 position)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/StressCargo/{name}.prefab");
            if (prefab == null)
                throw new InvalidOperationException($"{name} 프리팹을 찾을 수 없습니다.");

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            var highlight = new SerializedObject(instance.GetComponent<CargoHighlight>());
            Reference(highlight, "grabber", grabber);
            highlight.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddCorridor()
        {
            var corridor = new GameObject("Loading Corridor");
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Data/CargoPrototype/Wall.mat");
            AddWall(corridor.transform, "Left", new Vector3(-5.1f, 1.35f,-4.2f), new Vector3(.2f,2.7f,8.4f), material);
            AddWall(corridor.transform, "Right", new Vector3(5.1f, 1.35f,-4.2f), new Vector3(.2f,2.7f,8.4f), material);
            AddWall(corridor.transform, "Rear", new Vector3(0f,1.35f,-8.4f), new Vector3(10.2f,2.7f,.2f), material);
        }

        private static void AddWall(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = position;
            wall.transform.localScale = scale;
            wall.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void ConfigureUI(Transform canvas)
        {
            Transform panel = canvas.Find("Control Panel");
            var title = panel.Find("Title").GetComponent<Text>();
            title.text = "FIRST PERSON CARGO";
            var help = panel.Find("Controls").GetComponent<Text>();
            help.text = "Click to lock / Esc to unlock   R  Reset\nWASD  Walk   Shift  Sprint   Ctrl  Crouch\nLMB  Hold   Wheel  Depth   Alt+Wheel  Height";
            panel.Find("Door Input").GetComponent<Text>().text = "RMB Drag  Rotate   Shift+RMB  Fine\nQ/E  Roll   Z/X  90°   F  Door";
            ((RectTransform)panel).sizeDelta = new Vector2(390f, 254f);
            ((RectTransform)panel.Find("Door State")).anchoredPosition = new Vector2(16f,-157f);
            ((RectTransform)panel.Find("Cargo Zone Overlap")).anchoredPosition = new Vector2(16f,-183f);
            ((RectTransform)panel.Find("Door Blocked Warning")).anchoredPosition = new Vector2(16f,-211f);

            if (canvas.Find("Crosshair") != null)
                return;

            var sight = new GameObject("Crosshair", typeof(RectTransform), typeof(Text), typeof(Outline));
            sight.transform.SetParent(canvas, false);
            var rect = (RectTransform)sight.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(28f,28f);
            Text label = sight.GetComponent<Text>();
            label.font = help.font;
            label.text = "+";
            label.color = Color.white;
            label.fontSize = 22;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            sight.GetComponent<Outline>().effectColor = Color.black;
        }

        private static GameObject Root(Scene scene, string name) =>
            Array.Find(scene.GetRootGameObjects(), item => item.name == name) ??
            throw new InvalidOperationException($"{name} 오브젝트를 찾을 수 없습니다.");

        private static void Reference(SerializedObject target, string property, Object value) =>
            target.FindProperty(property).objectReferenceValue = value;
    }
}
