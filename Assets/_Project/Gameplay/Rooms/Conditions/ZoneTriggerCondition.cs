using System;
using TriInspector;
using UnityEngine;

namespace Game.Gameplay.Rooms.Conditions
{
    [RequireComponent(typeof(Collider))]
    [DeclareBoxGroup("Condición de Zona")]
    public sealed class ZoneTriggerCondition : ConditionBase
    {
        [Group("Condición de Zona")]
        [SerializeField] private string _targetTag = "Player";

        [Group("Condición de Zona")]
        [SerializeField] private int _requiredCount = 1;

        [Group("Condición de Zona")]
        [ShowInInspector]
        private int _currentCount;

        private readonly System.Collections.Generic.Dictionary<Collider, int> _activeColliders = new(16);
        private readonly System.Collections.Generic.List<Collider> _pruneBuffer = new(8);
        private readonly System.Collections.Generic.HashSet<int> _distinctEntities = new(8);

        public override event Action<bool> OnConditionChanged;

        public override bool IsSatisfied => _currentCount >= _requiredCount;

        private void OnDisable()
        {
            _activeColliders.Clear();
            _pruneBuffer.Clear();
            _distinctEntities.Clear();
            _currentCount = 0;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            if (!MatchesTargetTag(other)) return;

            _activeColliders[other] = GetRootEntityId(other);
            PruneAndRecalculate(true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == null) return;

            _activeColliders.Remove(other);
            PruneAndRecalculate(true);
        }

        public void PruneInactiveColliders()
        {
            PruneAndRecalculate(true);
        }

        private void PruneAndRecalculate(bool notifyIfChanged)
        {
            if (_activeColliders.Count > 0)
            {
                _pruneBuffer.Clear();
                foreach (var kvp in _activeColliders)
                {
                    Collider col = kvp.Key;
                    if (col == null || !col.enabled || !col.gameObject.activeInHierarchy)
                    {
                        _pruneBuffer.Add(col);
                    }
                }

                for (int i = 0; i < _pruneBuffer.Count; i++)
                {
                    _activeColliders.Remove(_pruneBuffer[i]);
                }
                _pruneBuffer.Clear();
            }

            _distinctEntities.Clear();
            foreach (var kvp in _activeColliders)
            {
                _distinctEntities.Add(kvp.Value);
            }

            int newCount = _distinctEntities.Count;
            if (newCount != _currentCount)
            {
                _currentCount = newCount;
                if (notifyIfChanged)
                {
                    OnConditionChanged?.Invoke(IsSatisfied);
                }
            }
        }

        private bool MatchesTargetTag(Collider other)
        {
            if (string.IsNullOrEmpty(_targetTag)) return true;
            if (other.CompareTag(_targetTag)) return true;
            return other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(_targetTag);
        }

        private static int GetRootEntityId(Collider other)
        {
            if (other.attachedRigidbody != null)
            {
                return other.attachedRigidbody.gameObject.GetInstanceID();
            }
            return other.transform.root.gameObject.GetInstanceID();
        }

        public void Configure(string targetTag, int requiredCount = 1)
        {
            _targetTag = targetTag;
            _requiredCount = requiredCount;
        }
    }
}
