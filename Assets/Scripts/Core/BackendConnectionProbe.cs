using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace ChemistryLab.Core
{
    /// <summary>
    /// Non-blocking probe for the Java VR API. It is intentionally independent
    /// from experiment logic: a missing backend must never stop local VR play.
    /// </summary>
    public sealed class BackendConnectionProbe : MonoBehaviour
    {
        public static BackendConnectionProbe Instance { get; private set; }

        [Tooltip("Seconds between health checks after the first successful response.")]
        [Min(5f)] public float healthyInterval = 30f;
        [Tooltip("Seconds before retrying after a failed health check.")]
        [Min(2f)] public float retryInterval = 5f;

        public bool IsBackendAvailable { get; private set; }
        public long LastResponseCode { get; private set; }
        public string LastError { get; private set; }
        public string LastCheckedUrl { get; private set; }
        public DateTime LastCheckedAtUtc { get; private set; }

        private AppConfig _config;
        private Coroutine _probeCoroutine;
        private bool _loggedUnavailable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindObjectOfType<BackendConnectionProbe>(true) != null) return;

            var go = new GameObject("ChemVRBackendConnectionProbe");
            DontDestroyOnLoad(go);
            go.AddComponent<BackendConnectionProbe>();
        }

        public static BackendConnectionProbe EnsureExists()
        {
            if (Instance != null) return Instance;

            var existing = FindObjectOfType<BackendConnectionProbe>(true);
            if (existing != null) return existing;

            var go = new GameObject("ChemVRBackendConnectionProbe");
            DontDestroyOnLoad(go);
            return go.AddComponent<BackendConnectionProbe>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            _config = AppConfig.Load();
        }

        private void Start()
        {
            if (_probeCoroutine == null)
                _probeCoroutine = StartCoroutine(ProbeLoop());
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public string BuildSystemStatusUrl()
        {
            var cfg = _config ?? AppConfig.Load();
            string server = (cfg != null ? cfg.EffectiveServerUrl : string.Empty) ?? string.Empty;
            string prefix = (cfg != null ? cfg.apiPrefix : string.Empty) ?? string.Empty;
            server = server.Trim().TrimEnd('/');
            prefix = "/" + prefix.Trim().Trim('/');
            if (prefix == "/") prefix = string.Empty;
            return server + prefix + "/system/status";
        }

        private IEnumerator ProbeLoop()
        {
            // Let scene services finish loading before the first request.
            yield return null;

            while (true)
            {
                yield return ProbeOnce();
                yield return new WaitForSecondsRealtime(IsBackendAvailable
                    ? Mathf.Max(5f, healthyInterval)
                    : Mathf.Max(2f, retryInterval));
            }
        }

        public IEnumerator ProbeOnce()
        {
            string url = BuildSystemStatusUrl();
            LastCheckedUrl = url;
            LastCheckedAtUtc = DateTime.UtcNow;

            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                SetUnavailable("无效的后台地址: " + url, 0);
                yield break;
            }

            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = Mathf.Max(2, _config != null ? (int)_config.webRequestTimeout : 5);
                yield return request.SendWebRequest();

                LastResponseCode = request.responseCode;
                // A 4xx still proves that the configured host/port is reachable
                // (for example, a deployment may require a VR token).
                if (request.responseCode >= 200 && request.responseCode < 500)
                {
                    bool wasUnavailable = !IsBackendAvailable;
                    IsBackendAvailable = true;
                    LastError = request.result == UnityWebRequest.Result.Success
                        ? string.Empty
                        : $"HTTP {request.responseCode}: {request.error}";
                    _loggedUnavailable = false;
                    if (wasUnavailable)
                        Debug.Log($"[ChemVR][Network] Java 后台可达: {url} (HTTP {request.responseCode})", this);
                }
                else
                {
                    SetUnavailable(string.IsNullOrWhiteSpace(request.error)
                        ? $"HTTP {request.responseCode}"
                        : request.error, request.responseCode);
                }
            }
        }

        private void SetUnavailable(string error, long responseCode)
        {
            IsBackendAvailable = false;
            LastResponseCode = responseCode;
            LastError = error ?? "unknown error";
            if (_loggedUnavailable) return;

            _loggedUnavailable = true;
            Debug.LogWarning($"[ChemVR][Network] Java 后台不可达，继续本地运行。URL={LastCheckedUrl}; error={LastError}", this);
        }
    }
}
