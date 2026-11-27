using System;
using System.Collections.Generic;
using TriInspector;
using UnityEngine;

namespace Game.Gameplay.Rooms.Conditions
{
    [DeclareBoxGroup("Composición AND")]
    public sealed class AndCondition : ConditionBase
    {
        [Group("Composición AND")]
        [SerializeField] private ConditionBase[] _conditions;

        public IReadOnlyList<ConditionBase> Conditions => _conditions;
        public override event Action<bool> OnConditionChanged;

        public override bool IsSatisfied
        {
            get
            {
                if (_conditions == null || _conditions.Length == 0)
                {
                    return false;
                }

                for (int i = 0; i < _conditions.Length; i++)
                {
                    ConditionBase condition = _conditions[i];
                    if (condition == null || !condition.IsSatisfied)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        private void OnEnable()
        {
            if (_conditions == null) return;

            for (int i = 0; i < _conditions.Length; i++)
            {
                ConditionBase condition = _conditions[i];
                if (condition != null)
                {
                    condition.OnConditionChanged += HandleChildConditionChanged;
                }
            }
        }

        private void OnDisable()
        {
            if (_conditions == null) return;

            for (int i = 0; i < _conditions.Length; i++)
            {
                ConditionBase condition = _conditions[i];
                if (condition != null)
                {
                    condition.OnConditionChanged -= HandleChildConditionChanged;
                }
            }
        }

        private void HandleChildConditionChanged(bool _)
        {
            OnConditionChanged?.Invoke(IsSatisfied);
        }

        public void SetConditions(ConditionBase[] conditions)
        {
            if (isActiveAndEnabled && _conditions != null)
            {
                for (int i = 0; i < _conditions.Length; i++)
                {
                    if (_conditions[i] != null)
                    {
                        _conditions[i].OnConditionChanged -= HandleChildConditionChanged;
                    }
                }
            }

            _conditions = conditions;

            if (isActiveAndEnabled && _conditions != null)
            {
                for (int i = 0; i < _conditions.Length; i++)
                {
                    if (_conditions[i] != null)
                    {
                        _conditions[i].OnConditionChanged -= HandleChildConditionChanged;
                        _conditions[i].OnConditionChanged += HandleChildConditionChanged;
                    }
                }
            }
        }
    }
}
