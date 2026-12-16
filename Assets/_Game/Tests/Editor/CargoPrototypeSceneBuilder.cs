using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ItWillFit.Editor
{
    internal static class CargoPrototypeSceneBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/CargoPrototype.unity";
        private const string CargoLayerName = "Cargo";
        private const string StylePath = "Assets/_Game/Data/CargoPrototype";

        [MenuItem("Tools/IT WILL FIT/물리 조작 테스트 씬 열기 또는 생성")]
        private static void OpenOrCreate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            Create();
        }

        [MenuItem("Tools/IT WILL FIT/물리 조작 테스트 씬 업그레이드")]
        private static void UpgradeFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                UpgradeSavedScene();
        }

        [MenuItem("Tools/IT WILL FIT/엘리베이터 프로토타입 구성")]
        private static void AddElevatorFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                AddElevatorToSavedScene();
        }

        public static void AddElevatorToSavedScene()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            AddElevator(scene);
            Save(scene);
        }

        // 배치 실행에서도 저장된 씬의 기존 오브젝트와 참조를 유지한다.
        public static void UpgradeSavedScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                Create();
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            Upgrade(scene);
            Save(scene);
        }

        private static void Create()
        {
            int cargoLayer = GetOrCreateCargoLayer();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject room = new GameObject("Elevator Test Area");
            CreatePrimitive(PrimitiveType.Plane, "Floor", room.transform, Vector3.zero, Vector3.one);
            CreatePrimitive(PrimitiveType.Cube, "Back Wall", room.transform,
                new Vector3(0f, 1.5f, 2.5f), new Vector3(5f, 3f, 0.3f));
            CreatePrimitive(PrimitiveType.Cube, "Left Wall", room.transform,
                new Vector3(-2.5f, 1.5f, 1.25f), new Vector3(0.3f, 3f, 2.5f));
            CreatePrimitive(PrimitiveType.Cube, "Right Wall", room.transform,
                new Vector3(2.5f, 1.5f, 1.25f), new Vector3(0.3f, 3f, 2.5f));

            GameObject cargo = new GameObject("Cargo");
            CreateCargo("Small 1 kg", cargo.transform, new Vector3(0.8f, 0.35f, -2.3f),
                new Vector3(0.7f, 0.7f, 0.7f), 1f, cargoLayer);
            CreateCargo("Long 3 kg", cargo.transform, new Vector3(-1.3f, 0.4f, -1.8f),
                new Vector3(1.6f, 0.8f, 0.65f), 3f, cargoLayer);
            CreateCargo("Large 8 kg", cargo.transform, new Vector3(1f, 0.6f, -0.4f),
                new Vector3(1.2f, 1.2f, 1.2f), 8f, cargoLayer);

            Camera camera = new GameObject("Fixed Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(3f, 7f, -9.5f);
            camera.transform.LookAt(new Vector3(0f, 0.7f, -0.4f));
            camera.fieldOfView = 47f;

            Light light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            GameObject interaction = new GameObject("Cargo Interaction");
            GameplayInput input = interaction.AddComponent<GameplayInput>();
            CargoGrabber grabber = interaction.AddComponent<CargoGrabber>();
            SerializedObject inspector = new SerializedObject(grabber);
            inspector.FindProperty("input").objectReferenceValue = input;
            inspector.FindProperty("viewCamera").objectReferenceValue = camera;
            inspector.FindProperty("cargoLayers").intValue = 1 << cargoLayer;
            inspector.ApplyModifiedPropertiesWithoutUndo();

            if (!AssetDatabase.IsValidFolder("Assets/_Game/Scenes"))
                AssetDatabase.CreateFolder("Assets/_Game", "Scenes");

            Upgrade(scene);
            Save(scene);
        }

        private static void Save(Scene scene)
        {
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("물리 조작 테스트 씬을 저장하지 못했습니다.");
            AssetDatabase.SaveAssets();
        }

        private static void Upgrade(Scene scene)
        {
            int cargoLayer = GetOrCreateCargoLayer();
            if (!AssetDatabase.IsValidFolder(StylePath))
                AssetDatabase.CreateFolder("Assets/_Game/Data", "CargoPrototype");

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null)
                throw new InvalidOperationException("프로토타입에 필요한 URP 셰이더를 찾지 못했습니다.");

            GameObject room = FindRoot(scene, "Elevator Test Area");
            GameObject cargoRoot = FindRoot(scene, "Cargo");
            Camera camera = FindRoot(scene, "Fixed Camera").GetComponent<Camera>();
            GameObject interaction = FindRoot(scene, "Cargo Interaction");
            CargoGrabber grabber = interaction.GetComponent<CargoGrabber>();
            GameplayInput input = interaction.GetComponent<GameplayInput>();
            camera.orthographic = true;
            camera.orthographicSize = 4.45f;
            camera.transform.position = new Vector3(3.2f, 8.1f, -10.5f);
            camera.transform.LookAt(new Vector3(0f, 0.3f, -0.1f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(27, 35, 43, 255);

            Material exterior = GetMaterial(lit, "Exterior", new Color32(91, 104, 116, 255));
            Material interior = GetMaterial(lit, "Interior", new Color32(46, 119, 110, 255));
            Material wall = GetMaterial(lit, "Wall", new Color32(61, 77, 99, 255));
            room.transform.Find("Floor").GetComponent<Renderer>().sharedMaterial = exterior;
            foreach (string wallName in new[] { "Left Wall", "Right Wall", "Back Wall" })
                room.transform.Find(wallName).GetComponent<Renderer>().sharedMaterial = wall;

            GameObject floor = FindOrCreateCube(room.transform, "Elevator Floor");
            // 외부 Plane보다 2cm 높여 겹치는 표면을 구분한다.
            floor.transform.localPosition = new Vector3(0f, -0.08f, 1.25f);
            floor.transform.localScale = new Vector3(4.7f, 0.2f, 2.45f);
            floor.GetComponent<Renderer>().sharedMaterial = interior;

            StyleCargo(cargoRoot.transform, "Small 1 kg", new Vector3(0.65f, 0.35f, -2.45f),
                new Vector3(0.7f, 0.7f, 0.7f), 1f, new Color32(247, 190, 64, 255));
            StyleCargo(cargoRoot.transform, "Long 3 kg", new Vector3(-1.55f, 0.4f, -2.15f),
                new Vector3(1.6f, 0.8f, 0.65f), 3f, new Color32(237, 124, 65, 255));
            StyleCargo(cargoRoot.transform, "Large 8 kg", new Vector3(1.45f, 0.6f, -0.8f),
                new Vector3(1.2f, 1.2f, 1.2f), 8f, new Color32(72, 151, 219, 255));
            StyleCargo(cargoRoot.transform, "Flat 2 kg", new Vector3(-0.15f, 0.17f, -3.55f),
                new Vector3(1.35f, 0.34f, 0.8f), 2f, new Color32(173, 123, 225, 255));
            StyleCargo(cargoRoot.transform, "Tall 5 kg", new Vector3(-1.7f, 0.83f, -0.7f),
                new Vector3(0.64f, 1.66f, 0.65f), 5f, new Color32(112, 193, 117, 255));
            StyleCargo(cargoRoot.transform, "Dense 14 kg", new Vector3(2.05f, 0.41f, -2.5f),
                new Vector3(0.9f, 0.82f, 0.95f), 14f, new Color32(200, 90, 105, 255));

            foreach (CargoObject cargo in cargoRoot.GetComponentsInChildren<CargoObject>())
            {
                CargoHighlight highlight = GetOrAdd<CargoHighlight>(cargo.gameObject);
                Assign(highlight, "grabber", grabber);
                Assign(highlight, "targetRenderer", cargo.GetComponent<Renderer>());
            }

            Renderer marker = CreateMarker(interaction.transform, unlit);
            CargoPlacementIndicator indicator = GetOrAdd<CargoPlacementIndicator>(interaction);
            Assign(indicator, "grabber", grabber);
            Assign(indicator, "marker", marker);
            SerializedObject indicatorSettings = new SerializedObject(indicator);
            indicatorSettings.FindProperty("surfaceLayers").intValue = 1 | (1 << cargoLayer);
            indicatorSettings.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject grabSettings = new SerializedObject(grabber);
            grabSettings.FindProperty("maxAcceleration").floatValue = 32f;
            grabSettings.FindProperty("maxAngularAcceleration").floatValue = 26f;
            grabSettings.ApplyModifiedPropertiesWithoutUndo();

            CreateControls(scene, input);
            AddElevator(scene);
        }

        private static void AddElevator(Scene scene)
        {
            GameObject room = FindRoot(scene, "Elevator Test Area");
            GameObject interaction = FindRoot(scene, "Cargo Interaction");
            GameplayInput input = interaction.GetComponent<GameplayInput>();
            CargoGrabber grabber = interaction.GetComponent<CargoGrabber>();
            int cargoLayer = GetOrCreateCargoLayer();
            int doorLayer = GetOrCreateLayer("Door");
            int obstacleMask = (1 << cargoLayer) | 1;
            Transform doors = FindOrCreateChild(room.transform, "Doors");
            Material wall = room.transform.Find("Back Wall").GetComponent<Renderer>().sharedMaterial;
            ElevatorDoor left = BuildDoor(doors, "LeftDoor", -1f, doorLayer, obstacleMask, wall);
            ElevatorDoor right = BuildDoor(doors, "RightDoor", 1f, doorLayer, obstacleMask, wall);

            Transform zoneObject = FindOrCreateChild(room.transform, "CargoZone");
            zoneObject.localPosition = new Vector3(0f, 1.51f, 1.25f);
            BoxCollider volume = GetOrAdd<BoxCollider>(zoneObject.gameObject);
            volume.isTrigger = true;
            volume.size = new Vector3(4.7f, 2.98f, 2.45f);
            ElevatorCargoZone zone = GetOrAdd<ElevatorCargoZone>(zoneObject.gameObject);
            ElevatorController elevator = GetOrAdd<ElevatorController>(room);
            Assign(elevator, "input", input);
            Assign(elevator, "grabber", grabber);
            Assign(elevator, "leftDoor", left);
            Assign(elevator, "rightDoor", right);
            SerializedObject grabSettings = new SerializedObject(grabber);
            grabSettings.FindProperty("blockingLayers").intValue |= 1 << doorLayer;
            grabSettings.ApplyModifiedPropertiesWithoutUndo();

            GameObject canvas = FindRoot(scene, "Prototype Controls");
            CargoPrototypeControls controls = canvas.GetComponent<CargoPrototypeControls>();
            RectTransform panel = (RectTransform)canvas.transform.Find("Control Panel");
            panel.sizeDelta = new Vector2(Mathf.Max(390f, panel.sizeDelta.x), 241f);
            Assign(controls, "elevator", elevator);
            Assign(controls, "cargoZone", zone);
            Color text = new Color32(238, 243, 248, 255);
            SetLabel(panel, "Door Input", "Space  Open / Close Door", new Vector2(16f, -111f), 16, text);
            Assign(controls, "doorStateLabel", SetLabel(panel, "Door State", "Door State  Open",
                new Vector2(16f, -142f), 16, text));
            Assign(controls, "overlapLabel", SetLabel(panel, "Cargo Zone Overlap", "Cargo Zone Overlap  0",
                new Vector2(16f, -168f), 16, text));
            Text warning = SetLabel(panel, "Door Blocked Warning", "Door blocked. Reopening...",
                new Vector2(16f, -197f), 16, new Color32(255, 188, 88, 255));
            warning.enabled = false;
            Assign(controls, "blockedWarning", warning);
        }

        private static ElevatorDoor BuildDoor(Transform parent, string name, float side, int layer,
            int obstacleMask, Material material)
        {
            GameObject door = FindOrCreateCube(parent, name);
            Vector3 open = new Vector3(side * 3.53f, 1.50f, -0.10f);
            Vector3 closed = new Vector3(side * 1.18f, 1.50f, -0.10f);
            door.layer = layer;
            door.transform.localPosition = open;
            door.transform.localScale = new Vector3(2.34f, 2.92f, 0.12f);
            door.GetComponent<Renderer>().sharedMaterial = material;
            Rigidbody body = GetOrAdd<Rigidbody>(door);
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            ElevatorDoor component = GetOrAdd<ElevatorDoor>(door);
            SerializedObject settings = new SerializedObject(component);
            settings.FindProperty("openLocalPosition").vector3Value = open;
            settings.FindProperty("closedLocalPosition").vector3Value = closed;
            settings.FindProperty("obstacleLayers").intValue = obstacleMask;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        private static Transform FindOrCreateChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null)
                return child;

            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void StyleCargo(Transform parent, string name, Vector3 position,
            Vector3 scale, float mass, Color color)
        {
            GameObject cargo = FindOrCreateCube(parent, name);
            cargo.layer = GetOrCreateCargoLayer();
            cargo.transform.localPosition = position;
            cargo.transform.localScale = scale;
            Rigidbody body = GetOrAdd<Rigidbody>(cargo);
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.solverIterations = 12;
            body.solverVelocityIterations = 4;
            body.maxDepenetrationVelocity = 2.5f;
            GetOrAdd<CargoObject>(cargo);
            cargo.GetComponent<Renderer>().sharedMaterial =
                GetMaterial(Shader.Find("Universal Render Pipeline/Lit"), name, color);

            string path = $"{StylePath}/{name}.physicMaterial";
            PhysicsMaterial physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (physics == null)
            {
                physics = new PhysicsMaterial(name);
                AssetDatabase.CreateAsset(physics, path);
            }
            // 테스트 화물은 부피가 커질수록 마찰이 높아진다.
            float volume = scale.x * scale.y * scale.z;
            float friction = Mathf.Round(Mathf.Clamp(0.01f + 0.30f * Mathf.Sqrt(volume), 0.11f, 0.41f) * 1000f) / 1000f;
            physics.dynamicFriction = friction;
            physics.staticFriction = friction + 0.1f;
            physics.frictionCombine = PhysicsMaterialCombine.Average;
            physics.bounciness = 0f;
            EditorUtility.SetDirty(physics);
            cargo.GetComponent<Collider>().sharedMaterial = physics;
        }

        private static Renderer CreateMarker(Transform parent, Shader shader)
        {
            Transform existing = parent.Find("Vertical Drop Projection");
            GameObject marker;
            if (existing != null)
                marker = existing.gameObject;
            else
            {
                marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = "Vertical Drop Projection";
                marker.transform.SetParent(parent, false);
                marker.transform.localScale = new Vector3(0.45f, 0.007f, 0.45f);
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
            }

            marker.layer = LayerMask.NameToLayer("Ignore Raycast");
            Renderer renderer = marker.GetComponent<Renderer>();
            renderer.sharedMaterial = GetMaterial(shader, "Projection", new Color32(255, 222, 97, 255));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.enabled = false;
            return renderer;
        }

        private static void CreateControls(Scene scene, GameplayInput input)
        {
            GameObject canvasObject = Array.Find(scene.GetRootGameObjects(), obj => obj.name == "Prototype Controls");
            if (canvasObject == null)
                canvasObject = new GameObject("Prototype Controls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));

            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            CargoPrototypeControls controls = GetOrAdd<CargoPrototypeControls>(canvasObject);
            Assign(controls, "input", input);

            Transform existing = canvasObject.transform.Find("Control Panel");
            GameObject panel = existing != null ? existing.gameObject :
                new GameObject("Control Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvasObject.transform, false);
            RectTransform panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(22f, -22f);
            panelRect.sizeDelta = new Vector2(390f, 128f);
            Image background = panel.GetComponent<Image>();
            background.color = new Color32(23, 32, 40, 236);
            background.raycastTarget = false;

            SetLabel(panel.transform, "Title", "CARGO HANDLING", new Vector2(16f, -12f), 21,
                new Color32(255, 222, 97, 255));
            SetLabel(panel.transform, "Controls",
                "LMB  Grab / release     Wheel  Depth\nRMB + mouse or Q / E  Rotate     R  Restart\nYellow marker  Vertical projection only",
                new Vector2(16f, -44f), 16, new Color32(238, 243, 248, 255));
        }

        private static Text SetLabel(Transform parent, string name, string content, Vector2 position,
            int size, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject label = existing != null ? existing.gameObject :
                new GameObject(name, typeof(RectTransform), typeof(Text));
            label.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)label.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(-32f, 78f);
            Text text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static GameObject FindRoot(Scene scene, string name) =>
            Array.Find(scene.GetRootGameObjects(), obj => obj.name == name) ??
            throw new InvalidOperationException($"테스트 씬에서 {name} 오브젝트를 찾지 못했습니다.");

        private static GameObject FindOrCreateCube(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            return existing != null ? existing.gameObject :
                CreatePrimitive(PrimitiveType.Cube, name, parent, Vector3.zero, Vector3.one);
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component =>
            target.TryGetComponent(out T component) ? component : target.AddComponent<T>();

        private static void Assign(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            SerializedObject settings = new SerializedObject(target);
            settings.FindProperty(field).objectReferenceValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material GetMaterial(Shader shader, string name, Color color)
        {
            string path = $"{StylePath}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreateCargo(string name, Transform parent, Vector3 position,
            Vector3 size, float mass, int cargoLayer)
        {
            GameObject cargo = CreatePrimitive(PrimitiveType.Cube, name, parent, position, size);
            cargo.layer = cargoLayer;
            Rigidbody body = cargo.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.solverIterations = 12;
            body.solverVelocityIterations = 4;
            cargo.AddComponent<CargoObject>();
        }

        private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent,
            Vector3 position, Vector3 scale)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = position;
            primitive.transform.localScale = scale;
            return primitive;
        }

        private static int GetOrCreateCargoLayer() => GetOrCreateLayer(CargoLayerName);

        private static int GetOrCreateLayer(string name)
        {
            int existingLayer = LayerMask.NameToLayer(name);
            if (existingLayer >= 0)
                return existingLayer;

            SerializedObject settings = new SerializedObject(
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = settings.FindProperty("layers");
            for (int index = 8; index < layers.arraySize; index++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(index);
                if (!string.IsNullOrEmpty(layer.stringValue))
                    continue;

                layer.stringValue = name;
                settings.ApplyModifiedPropertiesWithoutUndo();
                return index;
            }

            throw new InvalidOperationException($"{name} 레이어를 추가할 빈 사용자 레이어가 없습니다.");
        }
    }
}
