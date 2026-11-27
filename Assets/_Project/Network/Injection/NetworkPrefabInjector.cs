using Game.Network.Scopes;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Game.Network.Injection
{
    public interface INetworkPrefabInjector
    {
        GameObject InstantiateAndInject(GameObject prefab, Vector3 position, Quaternion rotation);
        void InjectExisting(GameObject instance);
    }

    public sealed class NetworkPrefabInjector : INetworkPrefabInjector
    {
        private readonly IObjectResolver _container;

        public NetworkPrefabInjector(IObjectResolver container)
        {
            _container = container;
        }

        public GameObject InstantiateAndInject(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var instance = Object.Instantiate(prefab, position, rotation);
            _container.InjectGameObject(instance);
            return instance;
        }

        public void InjectExisting(GameObject instance)
        {
            if (instance != null)
            {
                _container.InjectGameObject(instance);
            }
        }

        public static bool TryInjectFromActiveScope(GameObject instance)
        {
            if (instance == null)
            {
                return false;
            }

            var scene = instance.scene;
            if (scene.IsValid() && scene.isLoaded)
            {
                var scopes = Object.FindObjectsByType<LifetimeScope>(FindObjectsSortMode.None);
                for (int i = 0; i < scopes.Length; i++)
                {
                    var scope = scopes[i];
                    if (scope != null && scope != GameLifetimeScope.Instance && scope.gameObject.scene == scene && scope.Container != null)
                    {
                        scope.Container.InjectGameObject(instance);
                        return true;
                    }
                }
            }

            if (GameLifetimeScope.Instance != null && GameLifetimeScope.Instance.Container != null)
            {
                GameLifetimeScope.Instance.Container.InjectGameObject(instance);
                return true;
            }

            return false;
        }
    }
}
