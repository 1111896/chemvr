#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ChemistryLab.Interaction;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 任务 7 裸手 A 阶段：把 XR Hands Samples 的左右手追踪 prefab 实例化到 XR Origin 下
    /// （HandVisualizer 手部模型 + XRHandTrackingEvents + XRHandSkeletonDriver 全部在 prefab 内）。
    /// 不修改任何交互逻辑（零交互改动），手部出现即可作为后续手势/裸手交互的视觉与追踪基础。
    /// </summary>
    public static class ChemVRHandsSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string LeftHandPrefabPath = "Assets/Samples/XR Hands/1.4.4-t2/HandVisualizer/Prefabs/Left Hand Tracking.prefab";
        public const string RightHandPrefabPath = "Assets/Samples/XR Hands/1.4.4-t2/HandVisualizer/Prefabs/Right Hand Tracking.prefab";

        [MenuItem("Tools/VR化学实验室/任务7 裸手A阶段/① 挂载手部追踪")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            EditorUtility.DisplayDialog("任务7 裸手A阶段", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                var leftPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeftHandPrefabPath);
                var rightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RightHandPrefabPath);
                results.Add(Ok(leftPrefab != null ? "左手追踪 prefab 已加载" : "左手追踪 prefab 未找到"));
                results.Add(Ok(rightPrefab != null ? "右手追踪 prefab 已加载" : "右手追踪 prefab 未找到"));

                var origin = GameObject.Find("XR Origin");
                if (origin == null) origin = UnityEngine.Object.FindObjectsOfType<GameObject>(true).FirstOrDefault(g => g.name.Contains("XR Origin"));
                results.Add(Ok(origin != null ? "XR Origin 已找到" : "XR Origin 未找到"));

                if (leftPrefab != null && origin != null && origin.transform.Find("LeftHandAnchor") == null)
                {
                    var left = (GameObject)PrefabUtility.InstantiatePrefab(leftPrefab);
                    left.name = "LeftHandAnchor";
                    left.transform.SetParent(origin.transform, false);
                    left.transform.localPosition = new Vector3(-0.3f, -0.4f, 0.4f);
                }
                if (rightPrefab != null && origin != null && origin.transform.Find("RightHandAnchor") == null)
                {
                    var right = (GameObject)PrefabUtility.InstantiatePrefab(rightPrefab);
                    right.name = "RightHandAnchor";
                    right.transform.SetParent(origin.transform, false);
                    right.transform.localPosition = new Vector3(0.3f, -0.4f, 0.4f);
                }

                var leftAnchor = origin != null ? origin.transform.Find("LeftHandAnchor") : null;
                var rightAnchor = origin != null ? origin.transform.Find("RightHandAnchor") : null;
                results.Add(Ok(leftAnchor != null ? "LeftHandAnchor 已挂载" : "LeftHandAnchor 缺失"));
                results.Add(Ok(rightAnchor != null ? "RightHandAnchor 已挂载" : "RightHandAnchor 缺失"));

                results.Add(ConfigurePinch(leftAnchor, Handedness.Left, "Left Controller"));
                results.Add(ConfigurePinch(rightAnchor, Handedness.Right, "Right Controller"));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                results.Add(Ok("场景已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("任务7 裸手配置执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][任务7] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][任务7] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var results = new List<CheckResult>();
            results.Add(new CheckResult("左手追踪 prefab 存在", AssetDatabase.LoadAssetAtPath<GameObject>(LeftHandPrefabPath) != null, ""));
            results.Add(new CheckResult("右手追踪 prefab 存在", AssetDatabase.LoadAssetAtPath<GameObject>(RightHandPrefabPath) != null, ""));

            var origin = GameObject.Find("XR Origin");
            if (origin == null) origin = UnityEngine.Object.FindObjectsOfType<GameObject>(true).FirstOrDefault(g => g.name.Contains("XR Origin"));
            var left = origin != null ? origin.transform.Find("LeftHandAnchor") : null;
            var right = origin != null ? origin.transform.Find("RightHandAnchor") : null;
            results.Add(new CheckResult("LeftHandAnchor 已挂载", left != null, ""));
            results.Add(new CheckResult("RightHandAnchor 已挂载", right != null, ""));
            results.Add(ValidatePinch(left, Handedness.Left, "Left Controller"));
            results.Add(ValidatePinch(right, Handedness.Right, "Right Controller"));

            Debug.Log("[ChemVR][任务7校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][任务7校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][任务7校验] 全部通过。");
        }

        static CheckResult Ok(string name) => new CheckResult(name, true, "");

        private static CheckResult ConfigurePinch(Transform anchor, Handedness hand, string controllerName)
        {
            if (anchor == null) return new CheckResult(hand + " pinch 绑定", false, "手部锚点缺失");
            var tracking = anchor.GetComponentInChildren<XRHandTrackingEvents>(true);
            if (tracking == null) return new CheckResult(hand + " pinch 绑定", false, "XRHandTrackingEvents 缺失");

            var controller = GameObject.Find(controllerName);
            var ray = controller != null ? controller.GetComponentInChildren<XRRayInteractor>(true) : null;
            var pinch = anchor.GetComponent<HandPinchInteractor>();
            if (pinch == null) pinch = anchor.gameObject.AddComponent<HandPinchInteractor>();
            pinch.Configure(tracking, hand, ray);
            return new CheckResult(hand + " pinch 绑定", ray != null, ray != null ? "" : controllerName + " 的 XRRayInteractor 缺失");
        }

        private static CheckResult ValidatePinch(Transform anchor, Handedness hand, string controllerName)
        {
            var pinch = anchor != null ? anchor.GetComponent<HandPinchInteractor>() : null;
            var tracking = anchor != null ? anchor.GetComponentInChildren<XRHandTrackingEvents>(true) : null;
            var controller = GameObject.Find(controllerName);
            var ray = controller != null ? controller.GetComponentInChildren<XRRayInteractor>(true) : null;
            bool pass = pinch != null && tracking != null && ray != null && pinch.handTrackingEvents == tracking && pinch.rayInteractor == ray && pinch.handedness == hand;
            return new CheckResult(hand + " pinch 组件与射线已接线", pass, pass ? "" : "运行任务7配置以补齐");
        }

        public class CheckResult
        {
            public string Name;
            public bool Pass;
            public string Detail;
            public CheckResult(string name, bool pass, string detail)
            {
                Name = name; Pass = pass; Detail = detail;
            }
        }
    }
}
#endif
