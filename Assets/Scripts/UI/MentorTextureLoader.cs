using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using ChemistryLab.Stations;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 导师立绘运行时加载器：从 StreamingAssets 加载动漫女导师图片，
    /// 自动设置到所有 ChemVRStationRef.mentorPortrait，确保立绘投影有实际图片。
    /// 加载失败时安全降级为蓝色半透明占位（不影响功能）。
    /// </summary>
    public class MentorTextureLoader : MonoBehaviour
    {
        private static MentorTextureLoader _instance;
        private static Texture2D _fullbodyTexture;
        private static Texture2D _portraitTexture;
        private static bool _loading;
        private static bool _loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (_instance != null || FindObjectOfType<MentorTextureLoader>() != null) return;
            var go = new GameObject("MentorTextureLoader");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MentorTextureLoader>();
            _instance.StartCoroutine(_instance.LoadAndApply());
        }

        private IEnumerator LoadAndApply()
        {
            if (_loaded) { ApplyToAllStations(); yield break; }
            if (_loading) yield break;
            _loading = true;

            // 加载全身立绘
            string fullbodyPath = System.IO.Path.Combine(Application.streamingAssetsPath, "mentor_fullbody.png");
            yield return LoadTexture(fullbodyPath, tex => _fullbodyTexture = tex);

            // 加载头像立绘
            string portraitPath = System.IO.Path.Combine(Application.streamingAssetsPath, "mentor_portrait.png");
            yield return LoadTexture(portraitPath, tex => _portraitTexture = tex);

            _loaded = true;
            _loading = false;

            if (_fullbodyTexture != null)
            {
                Debug.Log($"[ChemVR][导师] 立绘加载成功: {_fullbodyTexture.width}x{_fullbodyTexture.height}");
            }
            else
            {
                Debug.LogWarning("[ChemVR][导师] 立绘加载失败，使用占位材质");
            }

            ApplyToAllStations();
        }

        private IEnumerator LoadTexture(string path, System.Action<Texture2D> onComplete)
        {
            string url = path;
            // Android 上 streamingAssetsPath 是 jar://，需要用 UnityWebRequest
            if (Application.platform == RuntimePlatform.Android)
            {
                url = Application.streamingAssetsPath + "/mentor_fullbody.png";
            }

            using (var req = UnityWebRequestTexture.GetTexture(url))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    Texture2D tex = DownloadHandlerTexture.GetContent(req);
                    tex.wrapMode = TextureWrapMode.Clamp;
                    onComplete?.Invoke(tex);
                }
                else
                {
                    Debug.LogWarning($"[ChemVR][导师] 图片加载失败: {url} - {req.error}");
                    onComplete?.Invoke(null);
                }
            }
        }

        private static void ApplyToAllStations()
        {
            if (_fullbodyTexture == null) return;
            var stations = ChemVRStationRef.FindAllStations();
            foreach (var station in stations)
            {
                if (station == null) continue;
                if (station.mentorPortrait == null)
                {
                    station.mentorPortrait = _fullbodyTexture;
                }
            }
            Debug.Log($"[ChemVR][导师] 已应用立绘到 {stations.Count} 个实验站");
        }

        /// <summary>外部获取已加载的全身立绘（供其他组件使用）</summary>
        public static Texture2D GetFullbodyTexture() => _fullbodyTexture;

        /// <summary>外部获取已加载的头像立绘</summary>
        public static Texture2D GetPortraitTexture() => _portraitTexture;
    }
}
