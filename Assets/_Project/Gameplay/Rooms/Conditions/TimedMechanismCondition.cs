using System;
using System.Collections.Generic;
using Game.Core.Interfaces;
using TriInspector;
using UnityEngine;

namespace Game.Gameplay.Rooms.Conditions
{
    [DeclareBoxGroup("Configuración Sincronizada")]
    public sealed class TimedMechanismCondition : ConditionBase
    {
        [Group("Configuración Sincronizada")]
        [SerializeField] private ConditionBase[] _conditions;

        [Group("Configuración Sincronizada")]
        [SerializeField] private float _timeWindow = 3f;

        [Group("Configuración Sincronizada")]
        [SerializeField] private bool _expireWhileHeld = false;

        public IReadOnlyList<ConditionBase> Conditions => _conditions;
        public float TimeWindow => _timeWindow;
        public bool ExpireWhileHeld => _expireWhileHeld;

        [Group("Configuración Sincronizada")]
        [ShowInInspector, ReadOnly]
        public override bool IsSatisfied => EvaluateSatisfaction();

        public override event Action<bool> OnConditionChanged;

        private const float UnsetActivationTime = float.NegativeInfinity;

        private float[] _activationTimes;
        private bool _lastSatisfiedState;

        private void Awake()
        {
            if (_conditions != null && _conditions.Length > 0)
            {
                _activationTimes = new float[_conditions.Length];
                for (int i = 0; i < _activationTimes.Length; i++)
                {
                    _activationTimes[i] = UnsetActivationTime;
                }
            }
        }

        private void OnEnable()
        {
            if (_conditions == null) return;

            for (int i = 0; i < _conditions.Length; i++)
            {
                if (_conditions[i] != null)
                {
                    _conditions[i].OnConditionChanged += OnSubConditionChanged;
                }
            }
        }

        private void OnDisable()
        {
            if (_conditions == null) return;

            for (int i = 0; i < _conditions.Length; i++)
            {
                if (_conditions[i] != null)
                {
                    _conditions[i].OnConditionChanged -= OnSubConditionChanged;
                }
            }
        }

        private void OnSubConditionChanged(bool _)
        {
            if (_conditions == null || _activationTimes == null) return;

            for (int i = 0; i < _conditions.Length && i < _activationTimes.Length; i++)
            {
                if (_conditions[i] != null && _conditions[i].IsSatisfied)
                {
                    if (float.IsNegativeInfinity(_activationTimes[i]))
                    {
                        _activationTimes[i] = Time.time;
                    }
                }
                else
                {
                    _activationTimes[i] = UnsetActivationTime;
                }
            }

            bool satisfied = EvaluateSatisfaction();
            if (satisfied != _lastSatisfiedState)
            {
                _lastSatisfiedState = satisfied;
                OnConditionChanged?.Invoke(satisfied);
            }
        }

        private bool EvaluateSatisfaction()
        {
            if (_conditions == null || _conditions.Length == 0) return false;
            if (_activationTimes == null || _activationTimes.Length < _conditions.Length) return false;

            float now = Time.time;
            float minTime = float.MaxValue;
            float maxTime = float.MinValue;

            for (int i = 0; i < _conditions.Length; i++)
            {
                if (_conditions[i] == null || !_conditions[i].IsSatisfied)
                {
                    return false;
                }

                float t = _activationTimes[i];
                if (float.IsNegativeInfinity(t))
                {
                    return false;
                }

                if (t < minTime) minTime = t;
                if (t > maxTime) maxTime = t;

                if (_timeWindow > 0f && _expireWhileHeld && (now - t) > _timeWindow)
                {
                    return false;
                }
            }

            if (_timeWindow > 0f && (maxTime - minTime) > _timeWindow)
            {
                return false;
            }

            return true;
        }

        private void Update()
        {
            if (!_expireWhileHeld || !_lastSatisfiedState || _timeWindow <= 0f) return;

            bool satisfied = EvaluateSatisfaction();
            if (!satisfied)
            {
                _lastSatisfiedState = false;
                OnConditionChanged?.Invoke(false);
            }
        }

        public void Configure(ConditionBase[] conditions, float timeWindow = 3f, bool expireWhileHeld = false)
        {
            if (isActiveAndEnabled && _conditions != null)
            {
                for (int i = 0; i < _conditions.Length; i++)
                {
                    if (_conditions[i] != null)
                    {
                        _conditions[i].OnConditionChanged -= OnSubConditionChanged;
                    }
                }
            }

            _conditions = conditions;
            _timeWindow = timeWindow;
            _expireWhileHeld = expireWhileHeld;
            int len = conditions != null ? conditions.Length : 0;
            _activationTimes = new float[len];
            for (int i = 0; i < _activationTimes.Length; i++)
            {
                _activationTimes[i] = UnsetActivationTime;
            }
            _lastSatisfiedState = false;

            if (isActiveAndEnabled && _conditions != null)
            {
                for (int i = 0; i < _conditions.Length; i++)
                {
                    if (_conditions[i] != null)
                    {
                        _conditions[i].OnConditionChanged -= OnSubConditionChanged;
                        _conditions[i].OnConditionChanged += OnSubConditionChanged;
                    }
                }
            }
        }
    }
}
