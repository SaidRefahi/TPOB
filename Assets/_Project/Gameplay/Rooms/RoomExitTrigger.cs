using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Game.Core.Interfaces;
using Game.Gameplay.Player.Legs;
using Game.Gameplay.Player.Robot;
using Game.Gameplay.Player.Torso;
using PurrNet;
using TriInspector;
using UnityEngine;
using VContainer;

namespace Game.Gameplay.Rooms
{
    public enum ExitTransitionAction
    {
        AdvanceToNextRoom = 0,
        LoadVictoryScene = 1,
        LoadSpecificRoom = 2
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    [DeclareBoxGroup("Configuración de Salida")]
    [DeclareBoxGroup("Feedback Visual")]
    [DeclareBoxGroup("Estado")]
    public sealed class RoomExitTrigger : NetworkBehaviour
    {
        [Group("Configuración de Salida")]
        [SerializeField] private ExitTransitionAction _transitionAction = ExitTransitionAction.AdvanceToNextRoom;

        [Group("Configuración de Salida")]
        [ShowIf(nameof(IsSpecificRoomAction))]
        [SerializeField] private int _targetRoomIndex;

        [Group("Feedback Visual")]
        [SerializeField] private Renderer _gatewayIndicator;

        [Group("Feedback Visual")]
        [SerializeField] private Color _readyColor = new Color(0.1f, 0.7f, 1f);

        [Group("Feedback Visual")]
        [SerializeField] private Color _activeTransitionColor = new Color(0.2f, 1f, 0.3f);

        [Group("Estado")]
        [ShowInInspector, ReadOnly]
        private bool _isTransitioning;

        [Group("Estado")]
        [ShowInInspector, ReadOnly]
        private bool _hasLegs;

        [Group("Estado")]
        [ShowInInspector, ReadOnly]
        private bool _hasTorso;

        private ILevelManager _levelManager;
        private IRobotCoordinator _robotCoordinator;
        private BoxCollider _triggerCollider;
        private MaterialPropertyBlock _propBlock;
        private readonly HashSet<Collider> _legsColliders = new(8);
        private readonly HashSet<Collider> _torsoColliders = new(8);
        private readonly List<Collider> _pruneBuffer = new(8);

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        private bool IsSpecificRoomAction => _transitionAction == ExitTransitionAction.LoadSpecificRoom;

        public ExitTransitionAction TransitionAction => _transitionAction;
        public int TargetRoomIndex => _targetRoomIndex;
        public bool IsTransitioning => _isTransitioning;
        public bool HasLegs => _hasLegs;
        public bool HasTorso => _hasTorso;

        public event Action OnExitTriggered;

        [Inject]
        public void Construct(ILevelManager levelManager = null, IRobotCoordinator robotCoordinator = null)
        {
            _levelManager = levelManager;
            _robotCoordinator = robotCoordinator;
        }

        private void Awake()
        {
            _triggerCollider = GetComponent<BoxCollider>();
            _triggerCollider.isTrigger = true;
            _propBlock = new MaterialPropertyBlock();

            UpdateVisualState(_readyColor);
        }

        private void OnDisable()
        {
            _legsColliders.Clear();
            _torsoColliders.Clear();
            _pruneBuffer.Clear();
            _hasLegs = false;
            _hasTorso = false;
        }

        private void Start()
        {
            if (_levelManager == null)
            {
                _levelManager = FindFirstObjectByType<Game.Network.Services.LevelManager>();
            }

            if (_robotCoordinator == null)
            {
                _robotCoordinator = FindFirstObjectByType<RobotCoordinator>();
            }
        }

        private void PruneDeadColliders(HashSet<Collider> set)
        {
            if (set.Count == 0) return;

            _pruneBuffer.Clear();
            foreach (var col in set)
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy)
                {
                    _pruneBuffer.Add(col);
                }
            }

            for (int i = 0; i < _pruneBuffer.Count; i++)
            {
                set.Remove(_pruneBuffer[i]);
            }
            _pruneBuffer.Clear();
        }

        private void OnTriggerEnter(Collider other)
        {
            EvaluatePlayer(other, true);
        }

        private void OnTriggerExit(Collider other)
        {
            EvaluatePlayer(other, false);
        }

        private void EvaluatePlayer(Collider col, bool entered)
        {
            if (_isTransitioning || col == null) return;

            var rb = col.attachedRigidbody;
            bool isLegs = false;
            bool isTorso = false;

            if (rb != null)
            {
                isLegs = rb.TryGetComponent<LegsController>(out _);
                isTorso = rb.TryGetComponent<TorsoController>(out _);
            }
            else
            {
                isLegs = col.TryGetComponent<LegsController>(out _);
                isTorso = col.TryGetComponent<TorsoController>(out _);
            }

            if (!isLegs && !isTorso)
            {
                isLegs = col.GetComponentInParent<LegsController>() != null;
                isTorso = col.GetComponentInParent<TorsoController>() != null;
            }

            if (isLegs)
            {
                if (entered) _legsColliders.Add(col);
                else _legsColliders.Remove(col);
            }

            if (isTorso)
            {
                if (entered) _torsoColliders.Add(col);
                else _torsoColliders.Remove(col);
            }

            CheckAdvanceCondition();
        }

        public void EvaluatePresenceState(bool hasLegs, bool hasTorso)
        {
            if (_isTransitioning) return;

            _hasLegs = hasLegs;
            _hasTorso = hasTorso;

            if (AreBothPlayersPresent())
            {
                TriggerAdvance();
            }
        }

        private void CheckAdvanceCondition()
        {
            if (_isTransitioning) return;

            PruneDeadColliders(_legsColliders);
            PruneDeadColliders(_torsoColliders);
            _hasLegs = _legsColliders.Count > 0;
            _hasTorso = _torsoColliders.Count > 0;

            if (AreBothPlayersPresent())
            {
                TriggerAdvance();
            }
        }

        private bool AreBothPlayersPresent()
        {
            bool isFused = _robotCoordinator != null && _robotCoordinator.IsFused;
            return isFused ? (_hasLegs || _hasTorso) : (_hasLegs && _hasTorso);
        }

        private void TriggerAdvance()
        {
            bool canExecute = !isSpawned || isServer;
            if (!canExecute) return;

            _isTransitioning = true;
            UpdateVisualState(_activeTransitionColor);
            OnExitTriggered?.Invoke();

            if (_levelManager == null)
            {
                _levelManager = FindFirstObjectByType<Game.Network.Services.LevelManager>();
            }

            if (_levelManager == null) return;

            switch (_transitionAction)
            {
                case ExitTransitionAction.LoadVictoryScene:
                    _levelManager.LoadVictorySceneAsync().Forget();
                    break;
                case ExitTransitionAction.LoadSpecificRoom:
                    _levelManager.LoadRoomAsync(_targetRoomIndex).Forget();
                    break;
                default:
                    _levelManager.AdvanceToNextRoomAsync().Forget();
                    break;
            }
        }

        private void UpdateVisualState(Color color)
        {
            if (_gatewayIndicator == null) return;

            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            _gatewayIndicator.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorPropId, color);
            _propBlock.SetColor(ColorPropId, color);
            _propBlock.SetColor(EmissionColorPropId, color * 1.5f);
            _gatewayIndicator.SetPropertyBlock(_propBlock);
        }

        public void Configure(Renderer indicator, ExitTransitionAction action = ExitTransitionAction.AdvanceToNextRoom, int targetRoomIndex = 0)
        {
            if (indicator != null) _gatewayIndicator = indicator;
            _transitionAction = action;
            _targetRoomIndex = targetRoomIndex;
        }

        [Button("Forzar Avance de Sala")]
        private void DebugForceAdvance()
        {
            TriggerAdvance();
        }
    }
}
