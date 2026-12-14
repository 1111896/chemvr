using UnityEngine;

namespace ChemistryLab.Environment
{
    /// <summary>
    /// 实验室环境细节增强器：添加天花板管道、通风口、电缆线槽、
    /// 实验台编号标签、地面反射板、墙面装饰线等细节，
    /// 让实验室看起来更像真实的高水平3D游戏场景。
    /// </summary>
    public class LabDetailEnhancer : MonoBehaviour
    {
        private static LabDetailEnhancer _instance;
        private bool _enhanced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (ChemistryLab.Core.ChemVRVisualQualityDirector.IsVisualAuthorityActive) return;
            if (_instance != null || FindObjectOfType<LabDetailEnhancer>() != null) return;
            var go = new GameObject("LabDetailEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<LabDetailEnhancer>();
            _instance.Invoke(nameof(Enhance), 1.3f);
        }

        private void Enhance()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_enhanced) return;
            _enhanced = true;

            AddCeilingPipes();
            AddVentilationDucts();
            AddCableTrays();
            AddTableLabels();
            AddWallTrim();

            Debug.Log("[ChemVR][环境] 实验室细节增强完成");
        }

        /// <summary>天花板管道：金属管道横贯天花板</summary>
        private void AddCeilingPipes()
        {
            Material pipeMat = CreateMetalMaterial(new Color(0.4f, 0.42f, 0.45f), 0.7f, 0.5f);

            // 3根主管道
            for (int i = 0; i < 3; i++)
            {
                var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pipe.name = "CeilingPipe_" + i;
                pipe.transform.position = new Vector3(-2f + i * 2f, 3.2f, 0f);
                pipe.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                pipe.transform.localScale = new Vector3(0.08f, 3f, 0.08f);
                pipe.GetComponent<Renderer>().material = pipeMat;
                Destroy(pipe.GetComponent<Collider>());

                // 管道接头
                for (int j = -1; j <= 1; j++)
                {
                    var joint = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    joint.name = "PipeJoint";
                    joint.transform.SetParent(pipe.transform, false);
                    joint.transform.localPosition = new Vector3(j * 1.2f, 0f, 0f);
                    joint.transform.localScale = new Vector3(1.3f, 0.15f, 1.3f);
                    joint.GetComponent<Renderer>().material = pipeMat;
                    Destroy(joint.GetComponent<Collider>());
                }
            }
        }

        /// <summary>通风口：天花板上的方形通风口</summary>
        private void AddVentilationDucts()
        {
            Material ventMat = CreateMetalMaterial(new Color(0.3f, 0.32f, 0.35f), 0.6f, 0.4f);

            Vector3[] ventPositions = {
                new(-1.5f, 3.15f, -1.5f),
                new(1.5f, 3.15f, -1.5f),
                new(0f, 3.15f, 1.5f)
            };

            foreach (var pos in ventPositions)
            {
                var vent = GameObject.CreatePrimitive(PrimitiveType.Cube);
                vent.name = "VentilationDuct";
                vent.transform.position = pos;
                vent.transform.localScale = new Vector3(0.8f, 0.05f, 0.5f);
                vent.GetComponent<Renderer>().material = ventMat;
                Destroy(vent.GetComponent<Collider>());

                // 通风口格栅（细条）
                for (int i = 0; i < 5; i++)
                {
                    var grill = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    grill.name = "VentGrill";
                    grill.transform.SetParent(vent.transform, false);
                    grill.transform.localPosition = new Vector3(-0.3f + i * 0.15f, -0.03f, 0f);
                    grill.transform.localScale = new Vector3(0.02f, 0.02f, 0.45f);
                    grill.GetComponent<Renderer>().material = ventMat;
                    Destroy(grill.GetComponent<Collider>());
                }
            }
        }

        /// <summary>电缆线槽：墙面走线槽</summary>
        private void AddCableTrays()
        {
            Material cableMat = CreateMetalMaterial(new Color(0.25f, 0.27f, 0.3f), 0.5f, 0.3f);

            // 左墙电缆槽
            var tray1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tray1.name = "CableTray_Left";
            tray1.transform.position = new Vector3(-2.95f, 2.5f, 0f);
            tray1.transform.localScale = new Vector3(0.05f, 0.1f, 4f);
            tray1.GetComponent<Renderer>().material = cableMat;
            Destroy(tray1.GetComponent<Collider>());

            // 右墙电缆槽
            var tray2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tray2.name = "CableTray_Right";
            tray2.transform.position = new Vector3(2.95f, 2.5f, 0f);
            tray2.transform.localScale = new Vector3(0.05f, 0.1f, 4f);
            tray2.GetComponent<Renderer>().material = cableMat;
            Destroy(tray2.GetComponent<Collider>());

            // 彩色电缆（从线槽垂下）
            Color[] cableColors = { Color.red, Color.blue, Color.yellow, Color.green };
            for (int i = 0; i < 4; i++)
            {
                var cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cable.name = "Cable_" + i;
                cable.transform.position = new Vector3(-2.9f, 2.2f - i * 0.05f, -1f + i * 0.5f);
                cable.transform.localScale = new Vector3(0.015f, 0.6f, 0.015f);
                var cableMat2 = new Material(Shader.Find("Standard"));
                cableMat2.color = cableColors[i];
                cableMat2.SetFloat("_Metallic", 0.1f);
                cableMat2.SetFloat("_Glossiness", 0.6f);
                cable.GetComponent<Renderer>().material = cableMat2;
                Destroy(cable.GetComponent<Collider>());
            }
        }

        /// <summary>实验台编号标签：每张桌子上方一个发光编号</summary>
        private void AddTableLabels()
        {
            string[] labels = { "实验台 A", "实验台 B", "实验台 C" };
            Vector3[] positions = {
                new(0f, 1.6f, 1.2f),
                new(-1.8f, 1.6f, 0f),
                new(1.8f, 1.6f, 0f)
            };

            for (int i = 0; i < labels.Length; i++)
            {
                var labelGo = new GameObject("TableLabel_" + i);
                labelGo.transform.position = positions[i];
                labelGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                var textMesh = labelGo.AddComponent<TextMesh>();
                textMesh.text = labels[i];
                textMesh.fontSize = 48;
                textMesh.characterSize = 0.02f;
                textMesh.anchor = TextAnchor.MiddleCenter;
                textMesh.alignment = TextAlignment.Center;
                textMesh.color = new Color(0.3f, 0.8f, 1f);

                // 发光效果
                var renderer = labelGo.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.material.color = new Color(0.3f, 0.8f, 1f);
                    renderer.material.SetColor("_EmissionColor", new Color(0.3f, 0.8f, 1f) * 0.5f);
                    renderer.material.EnableKeyword("_EMISSION");
                }
            }
        }

        /// <summary>地面反射板：实验台下方的反光地面</summary>
        private void AddFloorReflection()
        {
            var reflectFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            reflectFloor.name = "ReflectiveFloor";
            reflectFloor.transform.position = new Vector3(0f, 0.01f, 0f);
            reflectFloor.transform.localScale = new Vector3(6f, 1f, 6f);

            var shader = Shader.Find("Standard") ??
                         Shader.Find("Unlit/Color");
            if (shader == null) return;
            var mat = new Material(shader);
            mat.color = new Color(0.16f, 0.2f, 0.22f, 1f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.45f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.72f);
            reflectFloor.GetComponent<Renderer>().material = mat;
            Destroy(reflectFloor.GetComponent<Collider>());
        }

        /// <summary>墙面装饰线：踢脚线和顶角线</summary>
        private void AddWallTrim()
        {
            Material trimMat = CreateMetalMaterial(new Color(0.2f, 0.22f, 0.25f), 0.4f, 0.3f);

            // 踢脚线（四面墙底部）
            Vector3[] baseboardPositions = {
                new(0f, 0.05f, -2.98f),
                new(0f, 0.05f, 2.98f),
                new(-2.98f, 0.05f, 0f),
                new(2.98f, 0.05f, 0f)
            };
            Vector3[] baseboardScales = {
                new(6f, 0.1f, 0.03f),
                new(6f, 0.1f, 0.03f),
                new(0.03f, 0.1f, 6f),
                new(0.03f, 0.1f, 6f)
            };

            for (int i = 0; i < 4; i++)
            {
                var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                trim.name = "Baseboard_" + i;
                trim.transform.position = baseboardPositions[i];
                trim.transform.localScale = baseboardScales[i];
                trim.GetComponent<Renderer>().material = trimMat;
                Destroy(trim.GetComponent<Collider>());
            }

            // 顶角线（四面墙顶部）
            for (int i = 0; i < 4; i++)
            {
                var crown = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crown.name = "CrownMolding_" + i;
                crown.transform.position = baseboardPositions[i] + Vector3.up * 3.1f;
                crown.transform.localScale = baseboardScales[i];
                crown.GetComponent<Renderer>().material = trimMat;
                Destroy(crown.GetComponent<Collider>());
            }
        }

        private Material CreateMetalMaterial(Color color, float metallic, float smoothness)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }
    }
}
