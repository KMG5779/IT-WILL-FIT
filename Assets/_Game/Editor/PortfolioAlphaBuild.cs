using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ItWillFit.Editor
{
    public static class PortfolioAlphaBuild
    {
        private const string Prototype = "Assets/_Game/Scenes/CargoFirstPersonPrototype.unity";
        private const string ScenePath = "Assets/_Game/Scenes/PortfolioAlpha.unity";
        private const string SettingsPath = "Assets/_Game/Data/PortfolioJob.asset";
        private const string DefaultBuild = "Builds/PortfolioAlpha-v0.1.3/IT WILL FIT.exe";
        private static readonly Color Ink = new(.055f, .075f, .085f, .96f);
        private static readonly Color Paper = new(.89f, .94f, .93f);
        private static readonly Color Signal = new(.98f, .76f, .39f);

        [MenuItem("Tools/IT WILL FIT/Build Portfolio Alpha (Windows)")]
        public static void BuildWindows()
        {
            PrepareScene();
            string path = Environment.GetEnvironmentVariable("ITWILLFIT_PORTFOLIO_OUTPUT") ?? DefaultBuild;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string previousVersion = PlayerSettings.bundleVersion;
            try
            {
                PlayerSettings.bundleVersion = "0.1.3";
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = path,
                    options = BuildOptions.StrictMode
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"Windows 빌드 실패: {report.summary.result}, {report.summary.totalErrors} errors");
                Debug.Log($"PORTFOLIO BUILD SUCCEEDED {Path.GetFullPath(path)} ({report.summary.totalSize} bytes)");
            }
            finally
            {
                PlayerSettings.bundleVersion = previousVersion;
            }
        }

        [MenuItem("Tools/IT WILL FIT/Create Portfolio Alpha Scene")]
        public static void PrepareScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                return;
            DeliveryJobSettings settings = AssetDatabase.LoadAssetAtPath<DeliveryJobSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<DeliveryJobSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            if (!AssetDatabase.CopyAsset(Prototype, ScenePath))
                throw new InvalidOperationException("포트폴리오 씬을 복제하지 못했습니다.");

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                Configure(scene, settings);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("포트폴리오 씬을 저장하지 못했습니다.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Configure(Scene scene, DeliveryJobSettings settings)
        {
            GameObject lift = Root(scene, "Elevator Test Area");
            GameObject player = Root(scene, "Player");
            GameObject controls = Root(scene, "Prototype Controls");
            GameObject interaction = Root(scene, "Cargo Interaction");
            var elevator = lift.GetComponent<ElevatorController>();
            var input = interaction.GetComponent<GameplayInput>();
            var grabber = interaction.GetComponent<CargoGrabber>();
            var loadVolume = lift.transform.Find("CargoZone").GetComponent<BoxCollider>();
            SetNumber(player.GetComponent<PlayerHealth>(), "maximumHp", 40);
            SetNumber(player.GetComponent<PlayerStamina>(), "maximum", 40f);
            SetNumber(player.GetComponent<FirstPersonMover>(), "walkSpeed", 2.8f);
            SetNumber(player.GetComponent<FirstPersonMover>(), "sprintSpeed", 4.5f);
            Transform entrance = lift.transform.Find("Door interaction point");
            var zone = new GameObject("Doorway pinch clearance");
            zone.transform.SetParent(lift.transform, false);
            zone.transform.localPosition = entrance.localPosition + Vector3.up * .35f;
            var doorway = zone.AddComponent<BoxCollider>();
            doorway.isTrigger = true;
            doorway.size = new Vector3(loadVolume.size.x, 3f, .8f);

            var unit = new GameObject("Training shift");
            var validator = unit.AddComponent<DeliveryValidator>();
            var job = unit.AddComponent<DeliveryJobController>();
            var condition = lift.AddComponent<ElevatorCondition>();
            string[] manifest = { "01 SmallBox", "02 LargeBox", "03 Drum", "04 Dumbbell", "Desk", "Refrigerator" };
            Transform staging = Root(scene, "Cargo").transform;
            var parts = new CargoObject[manifest.Length];
            for (int i = 0; i < manifest.Length; i++)
                parts[i] = staging.Find(manifest[i]).GetComponent<CargoObject>();
            foreach (CargoObject cargo in staging.GetComponentsInChildren<CargoObject>())
                if (!parts.Contains(cargo))
                    Object.DestroyImmediate(cargo.gameObject);

            SetReferences(validator, ("loadVolume", loadVolume), ("entrance", entrance),
                ("player", player.GetComponent<CharacterController>()));
            var serialized = new SerializedObject(validator);
            SerializedProperty required = serialized.FindProperty("requiredCargo");
            required.arraySize = parts.Length;
            for (int i = 0; i < parts.Length; i++)
                required.GetArrayElementAtIndex(i).objectReferenceValue = parts[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            serialized = new SerializedObject(elevator);
            serialized.FindProperty("manualInput").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            SetReferences(condition, ("elevator", elevator), ("doorway", doorway));
            SetReferences(job, ("settings", settings), ("input", input), ("grabber", grabber),
                ("playerHealth", player.GetComponent<PlayerHealth>()), ("elevator", elevator),
                ("condition", condition), ("validator", validator));
            controls.transform.Find("Control Panel").gameObject.SetActive(false);
            CreateHud(controls.transform, job, elevator, condition);
        }

        private static void CreateHud(Transform canvas, DeliveryJobController job, ElevatorController elevator, ElevatorCondition condition)
        {
            Vector2 topLeft = new(0f, 1f);
            RectTransform panel = Rect(canvas, "Shift HUD", topLeft, topLeft, new Vector2(24f, -24f), new Vector2(452f, 217f));
            Background(panel, Ink);
            Background(Rect(panel, "Accent", topLeft, topLeft, Vector2.zero, new Vector2(452f, 4f)), Signal);
            Label(panel, "IT WILL FIT  /  TRAINING SHIFT", 17, 14, 414, 27, Signal);
            Text timer = Label(panel, "02:00", 38, 43, 414, 43, Paper, FontStyle.Bold);
            Text progress = Label(panel, string.Empty, 17, 91, 414, 25, Paper);
            Text status = Label(panel, string.Empty, 16, 121, 414, 42, Paper);
            Label(panel, "WASD Move  ·  LMB Hold  ·  F Deliver  ·  R Restart\nRMB + Mouse Rotate  ·  Wheel Reach  ·  Alt + Wheel Height",
                14, 173, 414, 38, Paper);

            RectTransform overlay = Rect(canvas, "Delivery results", new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            Background(overlay, new Color(.02f, .03f, .04f, .84f));
            Vector2 middle = new(.5f, .5f);
            RectTransform receipt = Rect(overlay, "Receipt", middle, middle, Vector2.zero, new Vector2(580f, 445f));
            Background(receipt, Ink);
            Background(Rect(receipt, "Accent", topLeft, topLeft, Vector2.zero, new Vector2(580f, 5f)), Signal);
            Label(receipt, "IT WILL FIT  /  PORTFOLIO ALPHA", 17, 24, 530, 28, Signal);
            Text title = Label(receipt, string.Empty, 34, 65, 530, 55, Paper, FontStyle.Bold);
            Text details = Label(receipt, string.Empty, 24, 132, 530, 240, Paper);
            Label(receipt, "R   RESTART SHIFT", 20, 389, 530, 30, Signal, FontStyle.Bold);
            overlay.gameObject.SetActive(false);

            var audio = panel.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            SetReferences(panel.gameObject.AddComponent<DeliveryHud>(), ("job", job), ("elevator", elevator),
                ("condition", condition), ("timer", timer), ("progress", progress), ("status", status),
                ("resultOverlay", overlay.gameObject), ("resultTitle", title), ("resultDetails", details), ("warningSource", audio));
        }

        private static Text Label(Transform parent, string content, int fontSize, float y, float width, float height,
            Color color, FontStyle style = FontStyle.Normal)
        {
            Vector2 corner = new(0f, 1f);
            RectTransform rect = Rect(parent, content.Length == 0 ? "Dynamic text" : content.Split('\n')[0], corner, corner,
                new Vector2(20f, -y), new Vector2(width, height));
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.text = content;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Background(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static GameObject Root(Scene scene, string name) =>
            Array.Find(scene.GetRootGameObjects(), item => item.name == name) ??
            throw new InvalidOperationException($"씬 오브젝트 누락: {name}");

        private static void SetReferences(Object component, params (string field, Object value)[] fields)
        {
            var serialized = new SerializedObject(component);
            foreach (var entry in fields)
                serialized.FindProperty(entry.field).objectReferenceValue = entry.value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetNumber(Component component, string field, float value)
        {
            var config = new SerializedObject(component);
            SerializedProperty property = config.FindProperty(field);
            if (property.propertyType == SerializedPropertyType.Integer)
                property.intValue = Mathf.RoundToInt(value);
            else
                property.floatValue = value;
            config.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
