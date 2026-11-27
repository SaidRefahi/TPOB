using Game.Core.Interfaces;
using PurrNet;
using TriInspector;
using UnityEngine;

namespace Game.Gameplay.Interactables
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    [DeclareBoxGroup("Configuración")]
    public sealed class GrabbableObject : NetworkBehaviour, IGrabbable, IMagnetic, IPushable, IKickable
    {
        [Group("Configuración")]
        [SerializeField] private Rigidbody _rigidbody;

        [Group("Configuración")]
        [SerializeField] private float _magneticAttractSpeed = 10f;

        [Group("Configuración")]
        [SerializeField] private float _mass = 1.5f;

        public bool IsGrabbed { get; private set; }
        public bool CanBeAttracted => !IsGrabbed;
        public Transform Transform => transform;
        public Rigidbody Rigidbody => _rigidbody;

        protected override void OnSpawned()
        {
            base.OnSpawned();
            ConfigureRigidbodyAuthority();
        }

        private void ConfigureRigidbodyAuthority()
        {
            if (_rigidbody == null)
            {
                return;
            }

            bool isDynamicServer = !IsGrabbed && (!isSpawned || isServer);
            _rigidbody.isKinematic = !isDynamicServer;
            _rigidbody.interpolation = isDynamicServer
                ? RigidbodyInterpolation.Interpolate
                : RigidbodyInterpolation.None;
            _rigidbody.collisionDetectionMode = isDynamicServer
                ? CollisionDetectionMode.ContinuousDynamic
                : CollisionDetectionMode.ContinuousSpeculative;
        }

        private void Awake()
        {
            if (_rigidbody == null)
            {
                _rigidbody = GetComponent<Rigidbody>();
            }

            _rigidbody.mass = _mass;
        }

        private void Start()
        {
            if (!isSpawned)
            {
                ConfigureRigidbodyAuthority();
            }
        }

        private Transform _holdSocket;

        public void OnGrabbed(Transform holdSocket)
        {
            IsGrabbed = true;
            _holdSocket = holdSocket;

            if (_rigidbody != null)
            {
                if (!_rigidbody.isKinematic)
                {
                    _rigidbody.linearVelocity = Vector3.zero;
                    _rigidbody.angularVelocity = Vector3.zero;
                }
                ConfigureRigidbodyAuthority();
            }

            if (_holdSocket != null)
            {
                transform.position = _holdSocket.position;
                transform.rotation = _holdSocket.rotation;
            }

            if (isServer)
            {
                SyncGrabStateObserversRpc(true);
            }
        }

        public void OnReleased(Vector3 throwVelocity)
        {
            IsGrabbed = false;
            _holdSocket = null;

            if (_rigidbody != null)
            {
                ConfigureRigidbodyAuthority();

                bool canSimulate = !isSpawned || isServer;
                if (canSimulate && !_rigidbody.isKinematic)
                {
                    _rigidbody.linearVelocity = throwVelocity;
                }
            }

            if (isServer)
            {
                SyncGrabStateObserversRpc(false);
            }
        }

        [ObserversRpc(runLocally: false)]
        private void SyncGrabStateObserversRpc(bool isGrabbed)
        {
            IsGrabbed = isGrabbed;
            ConfigureRigidbodyAuthority();
        }

        private void FixedUpdate()
        {
            bool canSimulate = !isSpawned || isServer;
            if (canSimulate && IsGrabbed && _holdSocket != null)
            {
                transform.position = _holdSocket.position;
                transform.rotation = _holdSocket.rotation;

                if (_rigidbody != null)
                {
                    _rigidbody.position = _holdSocket.position;
                    _rigidbody.rotation = _holdSocket.rotation;
                }
            }
        }

        public void ApplyMagneticForce(Vector3 magnetOrigin, float force, float deltaTime)
        {
            bool canSimulate = !isSpawned || isServer;
            if (!canSimulate || IsGrabbed || _rigidbody == null || _rigidbody.isKinematic)
            {
                return;
            }

            Vector3 toOrigin = magnetOrigin - transform.position;
            float sqrDist = toOrigin.sqrMagnitude;
            if (sqrDist > 0.01f)
            {
                float dist = Mathf.Sqrt(sqrDist);
                float speedFactor = Mathf.Clamp01(dist / 1.2f);
                float currentSpeed = Mathf.Max(2f, _magneticAttractSpeed * speedFactor);
                Vector3 targetVelocity = (toOrigin / dist) * currentSpeed;
                _rigidbody.linearVelocity = Vector3.MoveTowards(_rigidbody.linearVelocity, targetVelocity, force * deltaTime);
            }
        }

        public void OnPushed(Vector3 direction, float force)
        {
            bool canSimulate = !isSpawned || isServer;
            if (canSimulate && !IsGrabbed && _rigidbody != null)
            {
                _rigidbody.AddForce(direction * force, ForceMode.Impulse);
            }
        }

        public void OnKicked(Vector3 hitPoint, Vector3 direction, float kickForce)
        {
            bool canSimulate = !isSpawned || isServer;
            if (canSimulate && !IsGrabbed && _rigidbody != null)
            {
                _rigidbody.AddForceAtPosition(direction * kickForce, hitPoint, ForceMode.Impulse);
            }
        }
    }
}
