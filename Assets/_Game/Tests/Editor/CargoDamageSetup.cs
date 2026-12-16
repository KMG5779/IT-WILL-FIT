using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ItWillFit.Editor
{
    internal static class CargoDamageSetup
    {
        private const string DefinitionFolder = "Assets/_Game/Data/CargoDefinitions";
        private const string FirstPersonScene = "Assets/_Game/Scenes/CargoFirstPersonPrototype.unity";

        [MenuItem("Tools/IT WILL FIT/화물 피해 프로토타입 구성")]
        private static void FromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Configure();
        }

        public static void Configure()
        {
            ApplyToPrefabs();

            Scene scene = SceneManager.GetSceneByPath(FirstPersonScene);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(FirstPersonScene, OpenSceneMode.Additive);
            else if (scene.isDirty)
                throw new InvalidOperationException("1인칭 씬에서 저장되지 않은 변경을 먼저 처리해야 합니다.");

            Scene previous = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);
                GameObject controls = Array.Find(scene.GetRootGameObjects(), obj => obj.name == "Prototype Controls");
                GameObject interaction = Array.Find(scene.GetRootGameObjects(), obj => obj.name == "Cargo Interaction");
                if (controls.transform.Find("Cargo Damage HUD") == null)
                    CreateHud(controls.transform, interaction.GetComponent<CargoGrabber>());
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("화물 피해 HUD를 저장하지 못했습니다.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        internal static void ApplyToPrefabs()
        {
            if (!AssetDatabase.IsValidFolder(DefinitionFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Data", "CargoDefinitions");

            Install("SmallBox", "small-box", "작은 박스", 50, 60, 1.0f, 2.2f, 1f);
            Install("LargeBox", "large-box", "큰 박스", 100, 80, 2.0f, 5f, 1f);
            Install("Refrigerator", "refrigerator", "냉장고", 1200, 100, 4f, 14f, 1.15f);
            Install("Sofa", "sofa", "소파", 800, 120, 5f, 12f, .80f);
            Install("Desk", "desk", "책상", 350, 80, 2.6f, 7f, 1.1f);
            Install("Chair", "chair", "의자", 150, 60, 1.65f, 4f, 1.1f);
            Install("Bed", "bed", "침대", 900, 120, 4.5f, 10f, .85f);
            Install("Drum", "drum", "드럼통", 80, 150, 3.4f, 8f, .85f);
            Install("Ladder", "ladder", "사다리", 120, 100, 2.2f, 5f, 1f);
            Install("CoatRack", "coat-rack", "옷걸이", 60, 40, 1.6f, 4.5f, 1.2f);
            Install("Tire", "tire", "타이어", 150, 200, 4.2f, 8f, .65f);
            Install("Dumbbell", "dumbbell", "덤벨", 80, 250, 7f, 12f, .65f);
            AssetDatabase.SaveAssets();
        }

        private static void Install(string name, string id, string title, int price, int hp,
            float resistance, float minimumImpulse, float multiplier)
        {
            string prefabPath = $"Assets/_Game/Prefabs/StressCargo/{name}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                throw new InvalidOperationException($"{name} 프리팹을 찾을 수 없습니다.");

            string path = $"{DefinitionFolder}/{name}.asset";
            CargoDefinition definition = AssetDatabase.LoadAssetAtPath<CargoDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<CargoDefinition>();
                var values = new SerializedObject(definition);
                values.FindProperty("dataId").stringValue = id;
                values.FindProperty("displayName").stringValue = title;
                values.FindProperty("prefab").objectReferenceValue = prefab;
                values.FindProperty("initialValue").intValue = price;
                values.FindProperty("maxHp").intValue = hp;
                values.FindProperty("impactResistance").floatValue = resistance;
                values.FindProperty("minimumImpulse").floatValue = minimumImpulse;
                values.FindProperty("damageMultiplier").floatValue = multiplier;
                values.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(definition, path);
            }

            if (prefab.TryGetComponent(out CargoHealth existing) &&
                existing.Definition == definition && prefab.GetComponent<CargoDamageHandler>() != null)
                return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (contents.GetComponent<CargoDamageHandler>() == null)
                    contents.AddComponent<CargoDamageHandler>();
                var health = new SerializedObject(contents.GetComponent<CargoHealth>());
                health.FindProperty("definition").objectReferenceValue = definition;
                health.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void CreateHud(Transform canvas, CargoGrabber grabber)
        {
            RectTransform root = Rect(canvas, "Cargo Damage HUD", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform card = Rect(root, "Cargo damage panel", Vector2.one, Vector2.one, new Vector2(-18, -18), new Vector2(360, 142));
            card.gameObject.AddComponent<Image>().color = new Color(.09f, .12f, .16f, .89f);
            card.GetComponent<Image>().raycastTarget = false;

            Text totals = Label(card, "Cargo totals", new Vector2(-12, -9), new Vector2(336, 26), 17);
            Text details = Label(card, "Target details", new Vector2(-12, -41), new Vector2(336, 69), 16);
            RectTransform bar = Rect(card, "Health bar", Vector2.one, Vector2.one, new Vector2(-12, -116), new Vector2(336, 10));
            var track = bar.gameObject.AddComponent<Image>();
            track.color = new Color(.20f, .25f, .29f, 1f);
            track.raycastTarget = false;
            RectTransform fillRect = Rect(bar, "Health fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.color = new Color(.3f, .85f, .56f, 1f);
            fill.raycastTarget = false;
            Text notice = Label(card, "Impact notice", new Vector2(-12, -150), new Vector2(336, 48), 16);
            notice.color = new Color(1f, .76f, .46f, 1f);

            var view = new SerializedObject(root.gameObject.AddComponent<CargoDamageHud>());
            view.FindProperty("grabber").objectReferenceValue = grabber;
            view.FindProperty("details").objectReferenceValue = details;
            view.FindProperty("healthFill").objectReferenceValue = fill;
            view.FindProperty("healthBar").objectReferenceValue = bar.gameObject;
            view.FindProperty("totals").objectReferenceValue = totals;
            view.FindProperty("impactNotice").objectReferenceValue = notice;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
        {
            RectTransform rect = Rect(parent, name, Vector2.one, Vector2.one, position, size);
            Text label = rect.gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = fontSize;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max,
            Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
