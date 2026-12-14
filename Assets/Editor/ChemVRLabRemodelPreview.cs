using System;
using System.IO;
using System.Linq;
using ChemistryLab.Stations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ChemistryLab.EditorTools
{
    public static class ChemVRLabRemodelPreview
    {
        internal const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        private static readonly string Output = Path.Combine("outputs", "lab-remodel");

        public static void CaptureBefore() => Capture("before");

        [MenuItem("ChemVR/Lab Remodel/Render Review Views")]
        public static void CaptureAfter() => Capture("after");

        private static void Capture(string phase)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            Directory.CreateDirectory(Output);
            var renderers = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MeshRenderer>(true));
            File.WriteAllLines(Path.Combine(Output, phase + "-layout.txt"), renderers
                .Where(r => r.bounds.size.magnitude > 0.25f && !r.GetComponentInParent<Canvas>())
                .Select(r => $"{PathOf(r.transform)} | {r.enabled}/{r.gameObject.activeInHierarchy} | {r.bounds.center:F3} {r.bounds.size:F3} | {string.Join(", ", r.sharedMaterials.Select(m => m ? m.name : "null"))}"));

            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new InvalidOperationException("The lab review requires a graphics device. Omit -nographics.");

            // The review camera does not move the XR origin or run any experiment scripts.
            var cameraObject = new GameObject("Lab review camera") { hideFlags = HideFlags.HideAndDontSave };
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.45f, 0.49f, 0.48f);
            camera.nearClipPlane = 0.06f;
            camera.farClipPlane = 70f;
            camera.allowHDR = false;
            camera.renderingPath = RenderingPath.Forward;
            camera.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));

            AmbientMode oldAmbientMode = RenderSettings.ambientMode;
            Color oldSky = RenderSettings.ambientSkyColor;
            Color oldEquator = RenderSettings.ambientEquatorColor;
            Color oldGround = RenderSettings.ambientGroundColor;
            float oldAmbientIntensity = RenderSettings.ambientIntensity;
            Light[] sceneLights = Object.FindObjectsOfType<Light>(true)
                .Where(light => light.gameObject.scene == scene).ToArray();
            Color[] lightColors = sceneLights.Select(light => light.color).ToArray();
            float[] lightIntensities = sceneLights.Select(light => light.intensity).ToArray();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.76f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.64f, 0.63f);
            RenderSettings.ambientGroundColor = new Color(0.29f, 0.33f, 0.32f);
            RenderSettings.ambientIntensity = 1.15f;
            for (int i = 0; i < sceneLights.Length; i++)
            {
                Light light = sceneLights[i];
                if (light.type == LightType.Directional)
                {
                    light.color = new Color(0.93f, 0.97f, 1f);
                    light.intensity = Mathf.Clamp(light.intensity, 0.75f, 1.1f);
                }
            }

            try
            {
                Render(camera, phase + "-overview", new Vector3(-2.0f, 2.35f, 13.5f), new Vector3(-1.4f, 1.35f, 5.5f), 62f);
                Render(camera, phase + "-aisle", new Vector3(-0.70f, 1.78f, 2.05f), new Vector3(-1.0f, 1.48f, 9.0f), 63f);
                var first = Object.FindObjectsOfType<ChemVRStationRef>(true)
                    .FirstOrDefault(s => s.gameObject.scene == scene && s.name == "Station_AcidDilution");
                if (first != null)
                {
                    Vector3 origin = first.transform.position;
                    Render(camera, phase + "-workbench", origin + new Vector3(-1.52f, 1.74f, 1.68f), origin + new Vector3(0.12f, 1.17f, 0.06f), 54f);
                }
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                RenderSettings.ambientMode = oldAmbientMode;
                RenderSettings.ambientSkyColor = oldSky;
                RenderSettings.ambientEquatorColor = oldEquator;
                RenderSettings.ambientGroundColor = oldGround;
                RenderSettings.ambientIntensity = oldAmbientIntensity;
                for (int i = 0; i < sceneLights.Length; i++)
                {
                    if (sceneLights[i] == null) continue;
                    sceneLights[i].color = lightColors[i];
                    sceneLights[i].intensity = lightIntensities[i];
                }
            }
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        private static void Render(Camera camera, string file, Vector3 position, Vector3 target, float angle)
        {
            const int width = 1600, height = 900;
            RenderTexture previous = RenderTexture.active;
            var surface = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
                camera.fieldOfView = angle;
                camera.targetTexture = surface;
                camera.Render();
                RenderTexture.active = surface;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(Output, file + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(surface);
                Object.DestroyImmediate(frame);
            }
        }
    }
}
