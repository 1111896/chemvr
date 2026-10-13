using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChemistryLab.Environment
{
    /// <summary>
    /// 实验室环境增强器：运行时自动添加实验室细节道具、氛围灯光、
    /// 墙面装饰、设备架子等，让实验室更生动、更像高水平3D游戏。
    /// 纯视觉层，不影响交互和实验逻辑。
    /// </summary>
    public class LabEnvironmentEnhancer : MonoBehaviour
    {
        private static LabEnvironmentEnhancer _instance;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<LabEnvironmentEnhancer>() != null) return;
            var go = new GameObject("LabEnvironmentEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<LabEnvironmentEnhancer>();
            _instance.StartCoroutine(_instance.Enhance());
        }

        private IEnumerator Enhance()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) yield break;
            yield return new WaitForSeconds(0.5f); // 等场景初始化完成

            CreateWallShelves();
            CreateHangingLamps();
            CreateSafetyPosters();
            CreateFloorGridGlow();
            CreateAmbientSteam();
            CreateLabEquipmentDetails();

            Debug.Log($"[ChemVR][环境] 实验室增强完成，新增 {_spawned.Count} 个视觉对象");
        }

        /// <summary>墙面置物架（放试剂瓶）</summary>
        private void CreateWallShelves()
        {
            // 后墙置物架
            CreateShelf(new Vector3(0f, 1.8f, -2.5f), new Vector3(3f, 0.05f, 0.3f));
            CreateShelf(new Vector3(0f, 2.3f, -2.5f), new Vector3(3f, 0.05f, 0.3f));

            // 架子上的试剂瓶
            for (int i = 0; i < 6; i++)
            {
                CreateReagentBottle(
                    new Vector3(-1.2f + i * 0.45f, 1.95f, -2.5f),
                    new Color(Random.value * 0.5f + 0.3f, Random.value * 0.5f + 0.3f, Random.value * 0.5f + 0.3f, 0.8f)
                );
            }
        }

        private void CreateShelf(Vector3 pos, Vector3 scale)
        {
            var shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shelf.name = "WallShelf";
            shelf.transform.position = pos;
            shelf.transform.localScale = scale;
            SetMaterial(shelf, new Color(0.4f, 0.35f, 0.3f, 1f), metallic: 0.3f, smoothness: 0.5f);
            _spawned.Add(shelf);
        }

        private void CreateReagentBottle(Vector3 pos, Color liquidColor)
        {
            var bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bottle.name = "WallReagentBottle";
            bottle.transform.position = pos;
            bottle.transform.localScale = new Vector3(0.08f, 0.15f, 0.08f);

            // 瓶身（玻璃）
            Renderer bottleRenderer = bottle.GetComponent<Renderer>();
            var mat = CreateMaterialWithFallback(new[] { "Standard", "Universal Render Pipeline/Lit", "Unlit/Color" }, bottleRenderer != null ? bottleRenderer.sharedMaterial : null);
            if (mat != null)
            {
                if (mat.HasProperty("_Color")) mat.color = new Color(0.9f, 0.95f, 1f, 0.3f);
                if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3); // Fade
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.8f);
                if (bottleRenderer != null) bottleRenderer.material = mat;
            }

            // 液体（内部小球）
            var liquid = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            liquid.transform.SetParent(bottle.transform);
            liquid.transform.localPosition = new Vector3(0, -0.02f, 0);
            liquid.transform.localScale = new Vector3(0.8f, 0.5f, 0.8f);
            Renderer liquidRenderer = liquid.GetComponent<Renderer>();
            var liquidMat = CreateMaterialWithFallback(new[] { "Standard", "Universal Render Pipeline/Lit", "Unlit/Color" }, liquidRenderer != null ? liquidRenderer.sharedMaterial : null);
            if (liquidMat != null)
            {
                if (liquidMat.HasProperty("_Color")) liquidMat.color = liquidColor;
                if (liquidMat.HasProperty("_Mode")) liquidMat.SetFloat("_Mode", 3);
                if (liquidRenderer != null) liquidRenderer.material = liquidMat;
            }

            Destroy(liquid.GetComponent<Collider>());
            _spawned.Add(bottle);
        }

        /// <summary>悬挂吊灯</summary>
        private void CreateHangingLamps()
        {
            Vector3[] positions = {
                new(-1.5f, 2.8f, 0f),
                new(1.5f, 2.8f, 0f),
                new(0f, 2.8f, -1.5f)
            };

            foreach (var pos in positions)
            {
                // 吊线
                var wire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wire.name = "LampWire";
                wire.transform.position = new Vector3(pos.x, 3.2f, pos.z);
                wire.transform.localScale = new Vector3(0.01f, 0.4f, 0.01f);
                SetMaterial(wire, new Color(0.2f, 0.2f, 0.2f, 1f));
                _spawned.Add(wire);

                // 灯罩
                var shade = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shade.name = "HangingLamp";
                shade.transform.position = pos;
                shade.transform.localScale = new Vector3(0.25f, 0.15f, 0.25f);
                SetMaterial(shade, new Color(0.9f, 0.85f, 0.7f, 1f), metallic: 0.6f, smoothness: 0.4f);
                _spawned.Add(shade);

                // 光源
                var light = new GameObject("LampLight").AddComponent<Light>();
                light.transform.position = pos + Vector3.down * 0.1f;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.95f, 0.8f);
                light.intensity = 1.5f;
                light.range = 3f;
                _spawned.Add(light.gameObject);
            }
        }

        /// <summary>安全海报（墙面）</summary>
        private void CreateSafetyPosters()
        {
            string[] posters = { "安全第一", "必须佩戴护目镜", "通风橱内制毒气", "酸入水搅拌" };
            for (int i = 0; i < posters.Length; i++)
            {
                var poster = GameObject.CreatePrimitive(PrimitiveType.Quad);
                poster.name = "SafetyPoster";
                poster.transform.position = new Vector3(-2.49f, 1.5f + i * 0.4f, -1f + i * 0.3f);
                poster.transform.rotation = Quaternion.Euler(0, 90, 0);
                poster.transform.localScale = new Vector3(0.5f, 0.35f, 1f);

                Renderer posterRenderer = poster.GetComponent<Renderer>();
                var mat = CreateMaterialWithFallback(new[] { "Unlit/Texture", "Universal Render Pipeline/Unlit", "Sprites/Default", "Unlit/Color" }, posterRenderer != null ? posterRenderer.sharedMaterial : null);
                if (mat != null)
                {
                    if (mat.HasProperty("_Color")) mat.color = new Color(0.95f, 0.9f, 0.8f, 1f);
                    if (posterRenderer != null) posterRenderer.material = mat;
                }
                _spawned.Add(poster);
            }
        }

        /// <summary>地板网格发光</summary>
        private void CreateFloorGridGlow()
        {
            var grid = new GameObject("FloorGridGlow");
            grid.transform.position = new Vector3(0, 0.01f, 0);
            grid.transform.localScale = new Vector3(8f, 1f, 8f);

            var renderer = grid.AddComponent<MeshRenderer>();
            var filter = grid.AddComponent<MeshFilter>();
            filter.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            var mat = CreateMaterialWithFallback(new[] { "Unlit/Transparent", "Universal Render Pipeline/Unlit", "Sprites/Default", "Unlit/Color" }, renderer.sharedMaterial);
            if (mat != null)
            {
                if (mat.HasProperty("_Color")) mat.color = new Color(0.1f, 0.6f, 0.8f, 0.05f);
                renderer.material = mat;
            }
            _spawned.Add(grid);
        }

        /// <summary>环境蒸汽粒子（实验室氛围）</summary>
        private void CreateAmbientSteam()
        {
            var steam = new GameObject("AmbientSteam");
            steam.transform.position = new Vector3(0, 0.5f, 0);
            var ps = steam.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startSize = 0.1f;
            main.startSpeed = 0.3f;
            main.startLifetime = 3f;
            main.loop = true;
            main.maxParticles = 50;
            main.startColor = new Color(1f, 1f, 1f, 0.1f);

            var emission = ps.emission;
            emission.rateOverTime = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4f, 0.1f, 4f);

            _spawned.Add(steam);
        }

        /// <summary>实验室设备细节（灭火器、洗眼器等）</summary>
        private void CreateLabEquipmentDetails()
        {
            // 灭火器
            var extinguisher = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            extinguisher.name = "FireExtinguisher";
            extinguisher.transform.position = new Vector3(-2.4f, 0.6f, 1.5f);
            extinguisher.transform.localScale = new Vector3(0.1f, 0.4f, 0.1f);
            SetMaterial(extinguisher, new Color(0.8f, 0.1f, 0.1f, 1f), metallic: 0.4f, smoothness: 0.3f);
            _spawned.Add(extinguisher);

            // 急救箱
            var firstAid = GameObject.CreatePrimitive(PrimitiveType.Cube);
            firstAid.name = "FirstAidKit";
            firstAid.transform.position = new Vector3(2.4f, 1.2f, 1.5f);
            firstAid.transform.localScale = new Vector3(0.3f, 0.2f, 0.15f);
            SetMaterial(firstAid, new Color(0.9f, 0.9f, 0.9f, 1f));
            _spawned.Add(firstAid);

            // 垃圾桶
            var bin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bin.name = "LabTrashBin";
            bin.transform.position = new Vector3(2f, 0.3f, -1.5f);
            bin.transform.localScale = new Vector3(0.2f, 0.3f, 0.2f);
            SetMaterial(bin, new Color(0.3f, 0.6f, 0.3f, 1f), metallic: 0.2f, smoothness: 0.5f);
            _spawned.Add(bin);
        }

        private static void SetMaterial(GameObject go, Color color, float metallic = 0f, float smoothness = 0.5f)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null) return;
            var mat = CreateMaterialWithFallback(new[] { "Standard", "Universal Render Pipeline/Lit", "Unlit/Color" }, renderer.sharedMaterial);
            if (mat == null) return;
            if (mat.HasProperty("_Color")) mat.color = color;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            renderer.material = mat;
        }

        private static Material CreateMaterialWithFallback(string[] shaderNames, Material existing)
        {
            if (shaderNames != null)
            {
                for (int i = 0; i < shaderNames.Length; i++)
                {
                    Shader shader = Shader.Find(shaderNames[i]);
                    if (shader != null) return new Material(shader);
                }
            }
            return existing;
        }
    }
}
