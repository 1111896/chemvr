using UnityEngine;
using System.Collections.Generic;
using ChemistryLab;
using ChemistryLab.Interaction;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 程序化精细器材模型生成器：用Mesh组合生成更精细的
    /// 烧杯（带刻度+壶嘴）、量筒（带底座+刻度）、滴定管（带活塞）、
    /// 酒精灯（带灯芯+灯帽），替代简单的Primitive。
    /// 运行时自动替换场景中的简单器材模型。
    /// </summary>
    public class ProceduralApparatusBuilder : MonoBehaviour
    {
        private static ProceduralApparatusBuilder _instance;
        private bool _built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (ChemistryLab.Core.ChemVRVisualQualityDirector.IsVisualAuthorityActive) return;
            if (_instance != null || FindObjectOfType<ProceduralApparatusBuilder>() != null) return;
            var go = new GameObject("ProceduralApparatusBuilder");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ProceduralApparatusBuilder>();
            _instance.Invoke(nameof(BuildAll), 1.2f);
        }

        private void BuildAll()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_built) return;
            _built = true;

            int count = 0;

            // 替换场景中的简单烧杯
            foreach (var container in FindObjectsOfType<LiquidContainer>(true))
            {
                if (container == null) continue;
                string name = container.gameObject.name.ToLower();

                if (name.Contains("beaker") || name.Contains("烧杯"))
                {
                    EnhanceBeaker(container.gameObject);
                    count++;
                }
                else if (name.Contains("cylinder") || name.Contains("量筒"))
                {
                    EnhanceGraduatedCylinder(container.gameObject);
                    count++;
                }
                else if (name.Contains("flask") || name.Contains("烧瓶"))
                {
                    EnhanceFlask(container.gameObject);
                    count++;
                }
            }

            // 增强玻璃棒
            foreach (var rod in FindObjectsOfType<Interaction.StirringRod>(true))
            {
                if (rod != null) EnhanceStirringRod(rod.gameObject);
            }

            Debug.Log($"[ChemVR][模型] 已增强 {count} 个精细器材模型");
        }

        /// <summary>增强烧杯：添加壶嘴、刻度线、底部加厚</summary>
        private void EnhanceBeaker(GameObject beaker)
        {
            // 壶嘴（小三角形）
            var spout = CreateTriangleMesh("BeakerSpout", new Color(0.9f, 0.95f, 1f, 0.3f));
            spout.transform.SetParent(beaker.transform, false);
            spout.transform.localPosition = new Vector3(0f, 0.15f, 0.12f);
            spout.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
            spout.transform.localScale = new Vector3(0.05f, 0.03f, 0.02f);

            // 刻度线（3条白色细线）
            for (int i = 0; i < 3; i++)
            {
                var line = CreateScaleLine("BeakerScale_" + i, beaker.transform,
                    new Vector3(0f, -0.05f + i * 0.06f, 0.11f),
                    0.08f * (i + 1) / 3f);
            }

            // 底部加厚环
            var baseRing = CreateTorusMesh("BeakerBase", new Color(0.85f, 0.9f, 0.95f, 0.4f));
            baseRing.transform.SetParent(beaker.transform, false);
            baseRing.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            baseRing.transform.localScale = new Vector3(1f, 0.1f, 1f);
        }

        /// <summary>增强量筒：添加底座、刻度线、顶部收口</summary>
        private void EnhanceGraduatedCylinder(GameObject cylinder)
        {
            // 底座（六边形）
            var base_ = CreateHexagonMesh("CylinderBase", new Color(0.85f, 0.9f, 0.95f, 0.5f));
            base_.transform.SetParent(cylinder.transform, false);
            base_.transform.localPosition = new Vector3(0f, -0.2f, 0f);
            base_.transform.localScale = new Vector3(0.12f, 0.02f, 0.12f);

            // 刻度线（5条）
            for (int i = 0; i < 5; i++)
            {
                var line = CreateScaleLine("CylinderScale_" + i, cylinder.transform,
                    new Vector3(0f, -0.1f + i * 0.05f, 0.06f),
                    0.04f);
            }

            // 顶部收口（小圆柱体）
            var top = CreateCylinderMesh("CylinderTop", new Color(0.9f, 0.95f, 1f, 0.3f));
            top.transform.SetParent(cylinder.transform, false);
            top.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            top.transform.localScale = new Vector3(0.04f, 0.02f, 0.04f);
        }

        /// <summary>增强烧瓶：添加圆底、瓶颈</summary>
        private void EnhanceFlask(GameObject flask)
        {
            // 圆底（球体）
            var bottom = CreateSphereMesh("FlaskBottom", new Color(0.85f, 0.92f, 1f, 0.25f));
            bottom.transform.SetParent(flask.transform, false);
            bottom.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            bottom.transform.localScale = new Vector3(0.15f, 0.1f, 0.15f);

            // 瓶颈（细圆柱体）
            var neck = CreateCylinderMesh("FlaskNeck", new Color(0.9f, 0.95f, 1f, 0.3f));
            neck.transform.SetParent(flask.transform, false);
            neck.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            neck.transform.localScale = new Vector3(0.03f, 0.1f, 0.03f);
        }

        /// <summary>增强玻璃棒：添加手握处、两端圆润</summary>
        private void EnhanceStirringRod(GameObject rod)
        {
            // 手握处（粗一点的圆柱体）
            var grip = CreateCylinderMesh("RodGrip", new Color(0.7f, 0.75f, 0.8f, 1f));
            grip.transform.SetParent(rod.transform, false);
            grip.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            grip.transform.localScale = new Vector3(1.3f, 0.15f, 1.3f);

            // 两端圆润（小球）
            var top = CreateSphereMesh("RodTop", new Color(0.8f, 0.85f, 0.9f, 1f));
            top.transform.SetParent(rod.transform, false);
            top.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            top.transform.localScale = Vector3.one * 0.015f;

            var bottom = CreateSphereMesh("RodBottom", new Color(0.8f, 0.85f, 0.9f, 1f));
            bottom.transform.SetParent(rod.transform, false);
            bottom.transform.localPosition = new Vector3(0f, -0.2f, 0f);
            bottom.transform.localScale = Vector3.one * 0.015f;
        }

        // ---------------- 辅助方法：创建各种Mesh ----------------

        private GameObject CreateTriangleMesh(string name, Color color)
        {
            var go = new GameObject(name);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();

            Mesh mesh = new Mesh();
            Vector3[] vertices = {
                new(-0.5f, 0f, 0f),
                new(0.5f, 0f, 0f),
                new(0f, 1f, 0f)
            };
            int[] triangles = { 0, 1, 2 };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            filter.mesh = mesh;

            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Mode", 3);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.SetFloat("_Glossiness", 0.9f);
            renderer.material = mat;

            return go;
        }

        private GameObject CreateScaleLine(string name, Transform parent, Vector3 localPos, float width)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(width, 0.003f, 0.002f);

            var mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(1f, 1f, 1f, 0.8f);
            mat.SetFloat("_Mode", 3);
            mat.EnableKeyword("_ALPHABLEND_ON");
            go.GetComponent<Renderer>().material = mat;
            Destroy(go.GetComponent<Collider>());

            return go;
        }

        private GameObject CreateTorusMesh(string name, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Mode", 3);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.SetFloat("_Glossiness", 0.9f);
            go.GetComponent<Renderer>().material = mat;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject CreateHexagonMesh(string name, Color color)
        {
            var go = new GameObject(name);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();

            Mesh mesh = new Mesh();
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            // 六边形
            vertices.Add(Vector3.zero);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                vertices.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
            }
            for (int i = 0; i < 6; i++)
            {
                triangles.Add(0);
                triangles.Add(i + 1);
                triangles.Add((i + 1) % 6 + 1);
            }

            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            filter.mesh = mesh;

            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Mode", 3);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.SetFloat("_Metallic", 0.3f);
            mat.SetFloat("_Glossiness", 0.6f);
            renderer.material = mat;

            return go;
        }

        private GameObject CreateCylinderMesh(string name, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Mode", 3);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.SetFloat("_Glossiness", 0.9f);
            go.GetComponent<Renderer>().material = mat;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject CreateSphereMesh(string name, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Mode", 3);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.SetFloat("_Glossiness", 0.8f);
            go.GetComponent<Renderer>().material = mat;
            Destroy(go.GetComponent<Collider>());
            return go;
        }
    }
}
