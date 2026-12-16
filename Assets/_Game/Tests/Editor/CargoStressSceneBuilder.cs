using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ItWillFit.Editor
{
    internal static class CargoStressSceneBuilder
    {
        private const string Prototype = "Assets/_Game/Scenes/CargoPrototype.unity";
        private const string Scenes = "Assets/_Game/Scenes";
        private const string Prefabs = "Assets/_Game/Prefabs/StressCargo";
        private const string Materials = "Assets/_Game/Data/StressCargo";
        private const string Palette = "Assets/_Game/Data/CargoPrototype";

        [MenuItem("Tools/IT WILL FIT/스트레스 테스트 씬 열기")]
        private static void OpenStressScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(Scenes + "/CargoStressTest.unity");
        }

        // 별도 배치 씬과 프리팹만 저장한다.
        public static void Generate()
        {
            if (!AssetDatabase.IsValidFolder(Prefabs))
                AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "StressCargo");
            if (!AssetDatabase.IsValidFolder(Materials))
                AssetDatabase.CreateFolder("Assets/_Game/Data", "StressCargo");

            int layer = LayerMask.NameToLayer("Cargo");
            if (layer < 0)
                throw new InvalidOperationException("Cargo 레이어가 필요합니다.");

            GameObject[] cargo =
            {
                Prefab("SmallBox", 1.5f, new Vector3(.45f,.45f,.45f), "Small 1 kg", layer, root =>
                    Box(root,"Carton",0,.225f,0,.45f,.45f,.45f)),
                Prefab("LargeBox", 6f, new Vector3(.85f,.7f,.72f), "Large 8 kg", layer, root =>
                    Box(root,"Crate",0,.35f,0,.85f,.7f,.72f)),
                Prefab("Refrigerator", 28f, new Vector3(.7f,1.72f,.73f), "Interior", layer, root =>
                {
                    Box(root,"Cabinet",0,.86f,0,.7f,1.72f,.65f);
                    Box(root,"Upper handle",.22f,1.26f,-.36f,.06f,.28f,.08f);
                    Box(root,"Lower handle",.22f,.66f,-.36f,.06f,.29f,.08f);
                }, new Vector3(0,.77f,0)),
                Prefab("Sofa", 21f, new Vector3(1.8f,.88f,.75f), "Dense 14 kg", layer, root =>
                {
                    Box(root,"Seat",0,.19f,0,1.8f,.38f,.75f);
                    Box(root,"Back",0,.61f,.29f,1.8f,.5f,.17f);
                    foreach (int side in new[] {-1,1})
                        Box(root,"Arm",side*.82f,.49f,-.04f,.16f,.36f,.65f);
                }),
                Prefab("Desk", 12f, new Vector3(1.32f,.78f,.68f), "Long 3 kg", layer, root =>
                {
                    Box(root,"Top",0,.735f,0,1.32f,.09f,.68f);
                    Legs(root,.56f,.25f,.69f,.09f);
                }),
                Prefab("Chair", 4.5f, new Vector3(.48f,.9f,.49f), "Tall 5 kg", layer, root =>
                {
                    Box(root,"Seat",0,.44f,0,.48f,.08f,.48f);
                    Legs(root,.19f,.19f,.4f,.07f);
                    Box(root,"Back",0,.68f,.205f,.44f,.44f,.08f);
                }),
                Prefab("Bed", 18f, new Vector3(1.15f,.72f,1.88f), "Flat 2 kg", layer, root =>
                {
                    Box(root,"Mattress",0,.29f,0,1.15f,.30f,1.88f);
                    Legs(root,.48f,.81f,.14f,.1f);
                    Box(root,"Headboard",0,.36f,.88f,1.13f,.72f,.11f);
                }),
                Prefab("Drum", 8f, new Vector3(.72f,.64f,.64f), "Interior", layer, root =>
                    Part(root,"Rolling drum",PrimitiveType.Cylinder,new Vector3(0,.32f,0),
                        new Vector3(.64f,.36f,.64f),Quaternion.Euler(0,0,90))),
                Prefab("Ladder", 5f, new Vector3(2.1f,.12f,.48f), "Large 8 kg", layer, root =>
                {
                    foreach (int side in new[] {-1,1})
                        Box(root,"Rail",0,.06f,side*.2f,2.1f,.12f,.08f);
                    for (int i=-2;i<=2;i++)
                        Box(root,"Rung",i*.39f,.06f,0,.075f,.08f,.35f);
                }),
                Prefab("CoatRack", 5.5f, new Vector3(.7f,1.48f,.7f), "Tall 5 kg", layer, root =>
                {
                    Box(root,"Post",0,.72f,0,.09f,1.44f,.09f);
                    Box(root,"Foot X",0,.04f,0,.65f,.08f,.095f);
                    Box(root,"Foot Z",0,.045f,0,.095f,.09f,.65f);
                    for (int i=0;i<4;i++)
                    {
                        Transform hook = Box(root,"Hook",0,1.30f,0,.36f,.08f,.08f);
                        Quaternion rotation = Quaternion.Euler(0,i*90,-24);
                        hook.localRotation = rotation;
                        hook.localPosition += rotation * Vector3.right * .18f;
                    }
                }, new Vector3(0,.39f,0)),
                Prefab("Tire", 7f, new Vector3(.73f,.73f,.24f), "Wall", layer, root =>
                {
                    for (int i=0;i<12;i++)
                    {
                        float angle = i*30f;
                        Quaternion rotation = Quaternion.Euler(0,0,angle);
                        Vector3 center = new Vector3(0,.37f,0) + rotation * Vector3.up * .30f;
                        Part(root,"Rubber segment",PrimitiveType.Cube,center,new Vector3(.18f,.12f,.24f),rotation);
                    }
                }),
                Prefab("Dumbbell", 16f, new Vector3(.55f,.22f,.22f), "Wall", layer, root =>
                {
                    Box(root,"Grip",0,.11f,0,.43f,.08f,.08f);
                    foreach (int side in new[] {-1,1})
                        Part(root,"Weight",PrimitiveType.Sphere,new Vector3(side*.165f,.11f,0),
                            Vector3.one*.22f,Quaternion.identity);
                })
            };

            CargoDamageSetup.ApplyToPrefabs();
            BuildScene("CargoStressBasic", "A  BASIC", cargo, new[] {0,1,7,11,0,0});
            BuildScene("CargoStressCompound", "B  COMPOUND", cargo, new[] {4,0,5,3,8,9,10,1});
            BuildScene("CargoStressTest", "C  EXTREME", cargo, new[] {2,3,4,6,8,9,10,7,1,0,5,11,0,1,7,5});
            AssetDatabase.SaveAssets();
        }

        private static GameObject Prefab(string name, float mass, Vector3 dimensions, string palette, int layer,
            Action<Transform> createParts, Vector3? center = null)
        {
            var root = new GameObject(name) { layer = layer };
            try
            {
                createParts(root.transform);
                PhysicsMaterial physics = GetPhysicsMaterial(name, dimensions);
                Material color = AssetDatabase.LoadAssetAtPath<Material>($"{Palette}/{palette}.mat");
                foreach (Collider child in root.GetComponentsInChildren<Collider>())
                {
                    child.sharedMaterial = physics;
                    child.gameObject.layer = layer;
                    child.GetComponent<Renderer>().sharedMaterial = color;
                }

                Rigidbody body = root.AddComponent<Rigidbody>();
                body.mass = mass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = name == "Drum"
                    ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.ContinuousDynamic;
                body.maxDepenetrationVelocity = 2.5f;
                body.solverIterations = 12;
                body.solverVelocityIterations = 4;
                if (center.HasValue)
                    body.centerOfMass = center.Value;

                SetReference(root.AddComponent<CargoObject>(), "selectionCollider", root.GetComponentInChildren<Collider>());
                root.AddComponent<CargoHighlight>();
                return PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{name}.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static PhysicsMaterial GetPhysicsMaterial(string name, Vector3 size)
        {
            string path = $"{Materials}/{name}.physicMaterial";
            PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null)
            {
                material = new PhysicsMaterial(name);
                AssetDatabase.CreateAsset(material, path);
            }

            float volume = size.x * size.y * size.z;
            material.dynamicFriction = Mathf.Clamp(0.01f + 0.30f * Mathf.Sqrt(volume), 0.11f, 0.41f);
            material.staticFriction = material.dynamicFriction + 0.10f;
            material.frictionCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Legs(Transform root, float x, float z, float height, float width)
        {
            foreach (int a in new[] {-1,1})
                foreach (int b in new[] {-1,1})
                    Box(root,"Leg",a*x,height*.5f,b*z,width,height,width);
        }

        private static Transform Box(Transform root, string name, float x, float y, float z,
            float width, float height, float depth) =>
            Part(root,name,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(width,height,depth),Quaternion.identity);

        private static Transform Part(Transform root, string name, PrimitiveType primitive, Vector3 position,
            Vector3 size, Quaternion rotation)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(root,false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.transform.localRotation = rotation;
            if (primitive == PrimitiveType.Cylinder)
            {
                UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
                MeshCollider mesh = part.AddComponent<MeshCollider>();
                mesh.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                mesh.convex = true;
            }

            return part.transform;
        }

        private static void BuildScene(string sceneName, string title, GameObject[] prefabs, int[] layout)
        {
            Scene scene = EditorSceneManager.OpenScene(Prototype);
            GameObject cargo = FindRoot(scene, "Cargo");
            for (int i = cargo.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(cargo.transform.GetChild(i).gameObject);

            bool extreme = layout.Length > 8;
            CargoGrabber grabber = FindRoot(scene,"Cargo Interaction").GetComponent<CargoGrabber>();
            for (int i = 0; i < layout.Length; i++)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[layout[i]], scene);
                instance.name = $"{i+1:00} {instance.name}";
                instance.transform.SetParent(cargo.transform,false);
                int columns = extreme ? 4 : 3;
                instance.transform.localPosition = new Vector3((i%columns-(columns-1)*.5f)*2.55f,
                    0.012f, -1.50f-i/columns*1.85f);
                SetReference(instance.GetComponent<CargoHighlight>(),"grabber",grabber);
            }

            Camera camera = FindRoot(scene,"Fixed Camera").GetComponent<Camera>();
            camera.orthographicSize = extreme ? 5.95f : 4.9f;
            camera.transform.position = new Vector3(3.6f,10.2f,-13.2f);
            camera.transform.LookAt(new Vector3(0,.45f,extreme ? -2.35f : -1.5f));
            FindRoot(scene,"Elevator Test Area").transform.Find("Floor").localScale = new Vector3(1.35f,1f,1.75f);
            FindRoot(scene,"Prototype Controls").transform.Find("Control Panel/Title").GetComponent<Text>().text = title;
            if (!EditorSceneManager.SaveScene(scene,$"{Scenes}/{sceneName}.unity", true))
                throw new InvalidOperationException($"테스트 씬 저장 실패: {sceneName}");
        }

        private static GameObject FindRoot(Scene scene, string name) =>
            Array.Find(scene.GetRootGameObjects(), item => item.name == name);

        private static void SetReference(Component target, string field, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
