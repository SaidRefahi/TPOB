using System.Collections.Generic;
using System.Reflection;
using Game.Gameplay.Interactables;
using NUnit.Framework;
using UnityEngine;

namespace Game.Editor.Tests
{
    [TestFixture]
    public sealed class TargetButtonUnitTests
    {
        private readonly List<GameObject> _createdObjects = new();
        private int _stateChangeCount;
        private bool _lastState;

        [SetUp]
        public void SetUp()
        {
            _stateChangeCount = 0;
            _lastState = false;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private GameObject CreateTrackedObject(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private void HandleStateChanged(bool state)
        {
            _stateChangeCount++;
            _lastState = state;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}");
            field.SetValue(target, value);
        }

        [Test]
        public void TargetButton_DoubleKickWithinCooldown_ActivatesOnlyOnceAndStaysActive()
        {
            var go = CreateTrackedObject("TestTargetButton");
            var button = go.AddComponent<TargetButton>();
            button.OnStateChanged += HandleStateChanged;

            Assert.IsFalse(button.IsActivated);

            button.OnKicked(Vector3.zero, Vector3.forward, 10f);
            button.OnKicked(Vector3.zero, Vector3.forward, 10f);

            Assert.IsTrue(button.IsActivated);
            Assert.AreEqual(1, _stateChangeCount);
            Assert.IsTrue(_lastState);

            button.OnStateChanged -= HandleStateChanged;
        }

        [Test]
        public void TargetButton_ToggleMode_SecondKickAfterCooldown_DeactivatesCleanly()
        {
            var go = CreateTrackedObject("TestTargetButtonToggle");
            var button = go.AddComponent<TargetButton>();
            button.OnStateChanged += HandleStateChanged;

            button.OnKicked(Vector3.zero, Vector3.forward, 10f);
            Assert.IsTrue(button.IsActivated);
            Assert.AreEqual(1, _stateChangeCount);

            // Simulate elapsed time beyond cooldown
            SetPrivateField(button, "_lastTriggerTime", Time.time - (button.Cooldown + 0.1f));

            button.OnKicked(Vector3.zero, Vector3.forward, 10f);
            Assert.IsFalse(button.IsActivated);
            Assert.AreEqual(2, _stateChangeCount);
            Assert.IsFalse(_lastState);

            button.OnStateChanged -= HandleStateChanged;
        }

        [Test]
        public void TargetButton_NonToggleMode_RemainsActiveOnRepeatedKicks()
        {
            var go = CreateTrackedObject("TestTargetButtonNonToggle");
            var button = go.AddComponent<TargetButton>();
            SetPrivateField(button, "_isToggle", false);
            SetPrivateField(button, "_resetDelay", 0f);
            button.OnStateChanged += HandleStateChanged;

            button.OnKicked(Vector3.zero, Vector3.forward, 10f);
            SetPrivateField(button, "_lastTriggerTime", Time.time - (button.Cooldown + 0.1f));
            button.OnKicked(Vector3.zero, Vector3.forward, 10f);

            Assert.IsTrue(button.IsActivated);
            Assert.AreEqual(1, _stateChangeCount);

            button.OnStateChanged -= HandleStateChanged;
        }
    }
}
