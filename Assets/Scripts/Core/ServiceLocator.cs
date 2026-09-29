using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChemistryLab.Core
{
    /// <summary>
    /// 全局服务定位器——替代单例泛滥，统一管理核心服务引用
    /// </summary>
    public class ServiceLocator : MonoBehaviour
    {
        private static ServiceLocator _instance;
        private static bool _isShuttingDown;

        public static ServiceLocator Instance
        {
            get
            {
                if (_isShuttingDown) return null;
                if (_instance == null)
                {
                    _instance = FindObjectOfType<ServiceLocator>();
                    if (_instance == null)
                    {
                        var go = new GameObject("[ServiceLocator]");
                        _instance = go.AddComponent<ServiceLocator>();
                        DontDestroyOnLoad(go);
                    }
                }
                return _instance;
            }
        }

        private readonly Dictionary<Type, object> _services = new();

        public static T Get<T>() where T : class
        {
            var locator = Instance;
            if (locator == null) return null;
            if (locator._services.TryGetValue(typeof(T), out var service))
                return service as T;
            // Fallback: try FindObjectOfType
            var found = FindObjectOfType(typeof(T));
            if (found != null)
            {
                Register<T>(found as T);
                return found as T;
            }
            return null;
        }

        public static void Register<T>(T service) where T : class
        {
            var locator = Instance;
            if (locator == null) return;
            locator._services[typeof(T)] = service;
        }

        public static void Unregister<T>() where T : class
        {
            if (_instance == null) return;
            _instance._services.Remove(typeof(T));
        }

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void OnApplicationQuit()
        {
            _isShuttingDown = true;
        }
    }
}
