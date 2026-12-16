using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ItWillFit.Editor
{
    internal static class PlayerVitalsSetup
    {
        private const string ScenePath = "Assets/_Game/Scenes/CargoFirstPersonPrototype.unity";

        [MenuItem("Tools/IT WILL FIT/플레이어 상태 프로토타입 구성")]
        private static void FromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Configure();
        }

        public static void Configure()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            else if (scene.isDirty)
                throw new InvalidOperationException("1인칭 씬에 저장되지 않은 변경이 있습니다.");

            try
            {
                SceneManager.SetActiveScene(scene);
                GameObject player = Root(scene, "Player");
                PlayerHealth health = GetOrAdd<PlayerHealth>(player);
                PlayerStamina stamina = GetOrAdd<PlayerStamina>(player);
                PlayerDamageHandler damage = GetOrAdd<PlayerDamageHandler>(player);
                CargoGrabber grabber = Root(scene, "Cargo Interaction").GetComponent<CargoGrabber>();
                Set(player.GetComponent<FirstPersonMover>(), ("health",health), ("stamina",stamina), ("damageHandler",damage));
                Set(damage, ("grabber",grabber));
                Set(grabber, ("playerHealth",health));
                Set(Root(scene,"Elevator Test Area").GetComponent<ElevatorController>(), ("playerHealth",health));

                Transform canvas = Root(scene, "Prototype Controls").transform;
                if (canvas.Find("Player Vitals HUD") == null)
                    CreateHud(canvas, health, stamina);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("플레이어 상태 씬 설정을 저장하지 못했습니다.");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void CreateHud(Transform canvas, PlayerHealth health, PlayerStamina stamina)
        {
            RectTransform panel = Rect(canvas, "Player Vitals HUD", Vector2.zero, new Vector2(20f,18f),new Vector2(330f,115f));
            var background = panel.gameObject.AddComponent<Image>();
            background.raycastTarget = false;
            background.color = new Color(.07f,.10f,.14f,.91f);
            Text hp = Label(panel,"Player HP",new Vector2(12f,81f),new Vector2(306f,22f));
            RectTransform hpBar = Bar(panel,"Player HP bar",66f,new Color(.90f,.28f,.32f));
            Text energy = Label(panel,"Player stamina",new Vector2(12f,40f),new Vector2(306f,22f));
            RectTransform energyBar = Bar(panel,"Player stamina bar",25f,new Color(.24f,.80f,.92f));
            Text notice = Label(panel,"Player damage notice",new Vector2(12f,119f),new Vector2(306f,45f));
            notice.color = new Color(1f,.77f,.47f);

            Set(panel.gameObject.AddComponent<PlayerVitalsHud>(), ("health",health), ("stamina",stamina),
                ("hpLabel",hp), ("staminaLabel",energy), ("hpFill",hpBar), ("staminaFill",energyBar), ("notice",notice));
        }

        private static RectTransform Bar(Transform parent, string name, float y, Color color)
        {
            RectTransform track = Rect(parent, name, Vector2.zero, new Vector2(12f,y), new Vector2(306f,9f));
            Image bg = track.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            bg.color = new Color(.2f,.24f,.31f);
            RectTransform fill = Rect(track,"Fill",Vector2.zero,Vector2.zero,Vector2.zero);
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            Image image = fill.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return fill;
        }

        private static Text Label(Transform parent, string name, Vector2 position, Vector2 size)
        {
            Text text = Rect(parent,name,Vector2.zero,position,size).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 16;
            text.raycastTarget = false;
            text.color = Color.white;
            return text;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static T GetOrAdd<T>(GameObject obj) where T : Component =>
            obj.TryGetComponent(out T component) ? component : obj.AddComponent<T>();

        private static GameObject Root(Scene scene, string name) =>
            Array.Find(scene.GetRootGameObjects(), item => item.name == name) ??
            throw new InvalidOperationException($"{name} 오브젝트를 찾을 수 없습니다.");

        private static void Set(Component component, params (string field, UnityEngine.Object value)[] fields)
        {
            var serialized = new SerializedObject(component);
            foreach (var entry in fields)
                serialized.FindProperty(entry.field).objectReferenceValue = entry.value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
