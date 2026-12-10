using System;
using System.Collections.Generic;
using UnityEngine;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Minimal service locator (simple dependency injection).
    /// The GameBootstrapper registers every core service here at startup;
    /// MonoBehaviours resolve services instead of using FindObjectOfType
    /// or a single God GameManager.
    /// </summary>
    public static class ServiceRegistry
    {
        private static readonly Dictionary<Type, object> Services = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            Services[typeof(T)] = service;
        }

        public static T Get<T>() where T : class
        {
            if (Services.TryGetValue(typeof(T), out object service))
                return (T)service;

            Debug.LogError($"[ServiceRegistry] Service not registered: {typeof(T).Name}");
            return null;
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (Services.TryGetValue(typeof(T), out object found))
            {
                service = (T)found;
                return true;
            }
            service = null;
            return false;
        }

        public static bool IsRegistered<T>() where T : class => Services.ContainsKey(typeof(T));

        public static void Clear() => Services.Clear();
    }
}
