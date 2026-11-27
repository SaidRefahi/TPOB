using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Core.Enums;
using Game.Core.Interfaces;
using Game.Gameplay.Checkpoints;
using Game.Gameplay.Rooms;
using Game.Gameplay.Rooms.Conditions;
using NUnit.Framework;
using UnityEngine;

namespace Game.Editor.Tests
{
    [TestFixture]
    public sealed class GameplayMechanicsUnitTests
    {
        private readonly List<GameObject> _createdObjects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
            Game.Gameplay.UI.UIInputModuleFixer.ResetInstanceForTests();
        }

        private GameObject CreateTrackedObject(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private sealed class MockInteractableMechanism : MonoBehaviour, IInteractableMechanism
        {
            private bool _isActivated;
            public bool IsActivated => _isActivated;
            public event Action<bool> OnStateChanged;

            public void Toggle(GameObject user)
            {
                SetActivated(!_isActivated);
            }

            public void SetActivated(bool active)
            {
                if (_isActivated == active) return;
                _isActivated = active;
                OnStateChanged?.Invoke(_isActivated);
            }
        }

        #region 1. Condition Tree & Dynamic Subscription Tests

        private bool _lastAndEvent;
        private bool _lastOrEvent;

        private void HandleAndConditionChanged(bool value)
        {
            _lastAndEvent = value;
        }

        private void HandleOrConditionChanged(bool value)
        {
            _lastOrEvent = value;
        }

        [Test]
        public void AndOrConditions_DynamicReconfiguration_SubscribesAndEvaluatesCorrectly()
        {
            var go = CreateTrackedObject("ConditionHost");
            var mechA = go.AddComponent<MockInteractableMechanism>();
            var mechB = go.AddComponent<MockInteractableMechanism>();

            var condA = go.AddComponent<MechanismCondition>();
            condA.Configure(mechA, true);

            var condB = go.AddComponent<MechanismCondition>();
            condB.Configure(mechB, true);

            var andCond = go.AddComponent<AndCondition>();
            var orCond = go.AddComponent<OrCondition>();

            // Configure after OnEnable has already run
            andCond.SetConditions(new ConditionBase[] { condA, condB });
            orCond.SetConditions(new ConditionBase[] { condA, condB });

            _lastAndEvent = false;
            _lastOrEvent = false;
            andCond.OnConditionChanged += HandleAndConditionChanged;
            orCond.OnConditionChanged += HandleOrConditionChanged;

            Assert.IsFalse(andCond.IsSatisfied);
            Assert.IsFalse(orCond.IsSatisfied);

            mechA.SetActivated(true);
            Assert.IsFalse(andCond.IsSatisfied);
            Assert.IsTrue(orCond.IsSatisfied);
            Assert.IsTrue(_lastOrEvent);

            mechB.SetActivated(true);
            Assert.IsTrue(andCond.IsSatisfied);
            Assert.IsTrue(_lastAndEvent);

            andCond.OnConditionChanged -= HandleAndConditionChanged;
            orCond.OnConditionChanged -= HandleOrConditionChanged;
        }

        [Test]
        public void TimedMechanismCondition_SatisfiesWhenActivatedSimultaneously()
        {
            var go = CreateTrackedObject("TimedHost");
            var mechA = go.AddComponent<MockInteractableMechanism>();
            var mechB = go.AddComponent<MockInteractableMechanism>();

            var condA = go.AddComponent<MechanismCondition>();
            condA.Configure(mechA, true);

            var condB = go.AddComponent<MechanismCondition>();
            condB.Configure(mechB, true);

            var timed = go.AddComponent<TimedMechanismCondition>();
            timed.Configure(new ConditionBase[] { condA, condB }, timeWindow: 5f);

            Assert.IsFalse(timed.IsSatisfied);

            mechA.SetActivated(true);
            Assert.IsFalse(timed.IsSatisfied);

            mechB.SetActivated(true);
            Assert.IsTrue(timed.IsSatisfied);

            mechA.SetActivated(false);
            Assert.IsFalse(timed.IsSatisfied);
        }

        [Test]
        public void TimedMechanismCondition_RemainsSatisfiedWhileHeldAfterTimeWindow()
        {
            var go = CreateTrackedObject("TimedHeldHost");
            var mechA = go.AddComponent<MockInteractableMechanism>();
            var mechB = go.AddComponent<MockInteractableMechanism>();

            var condA = go.AddComponent<MechanismCondition>();
            condA.Configure(mechA, true);

            var condB = go.AddComponent<MechanismCondition>();
            condB.Configure(mechB, true);

            var timed = go.AddComponent<TimedMechanismCondition>();
            timed.Configure(new ConditionBase[] { condA, condB }, timeWindow: 1.0f);

            mechA.SetActivated(true);
            mechB.SetActivated(true);
            Assert.IsTrue(timed.IsSatisfied);

            var activationField = typeof(TimedMechanismCondition).GetField("_activationTimes", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(activationField);

            // Both activated within 0.5s window, 5s ago -> must remain satisfied while held
            float now = Time.time;
            activationField.SetValue(timed, new[] { now - 5f, now - 4.5f });
            Assert.IsTrue(timed.IsSatisfied, "TimedMechanismCondition must stay satisfied while both subconditions remain active.");

            // Activated 3s apart (> 1.0s window) -> must fail
            activationField.SetValue(timed, new[] { now - 5f, now - 2f });
            Assert.IsFalse(timed.IsSatisfied, "Subconditions activated outside timeWindow must not satisfy TimedMechanismCondition.");
        }

        #endregion

        #region 2. ZoneTriggerCondition Multi-Collider Deduplication Tests

        [Test]
        public void ZoneTriggerCondition_MultipleChildCollidersOnSinglePlayer_CountsAsOneEntity()
        {
            var zoneGo = CreateTrackedObject("Zone");
            zoneGo.AddComponent<BoxCollider>().isTrigger = true;
            var zone = zoneGo.AddComponent<ZoneTriggerCondition>();
            zone.Configure(targetTag: string.Empty, requiredCount: 2);

            // Player 1 with Rigidbody and 2 child colliders
            var player1Root = CreateTrackedObject("Player1");
            player1Root.AddComponent<Rigidbody>();
            var p1ColA = new GameObject("FootA").AddComponent<BoxCollider>();
            p1ColA.transform.SetParent(player1Root.transform, false);
            var p1ColB = new GameObject("FootB").AddComponent<BoxCollider>();
            p1ColB.transform.SetParent(player1Root.transform, false);

            // Player 2 with Rigidbody and 1 collider
            var player2Root = CreateTrackedObject("Player2");
            player2Root.AddComponent<Rigidbody>();
            var p2Col = player2Root.AddComponent<BoxCollider>();

            var onEnter = typeof(ZoneTriggerCondition).GetMethod("OnTriggerEnter", BindingFlags.Instance | BindingFlags.NonPublic);
            var onExit = typeof(ZoneTriggerCondition).GetMethod("OnTriggerExit", BindingFlags.Instance | BindingFlags.NonPublic);

            // Both colliders of Player 1 enter the zone
            onEnter.Invoke(zone, new object[] { p1ColA });
            onEnter.Invoke(zone, new object[] { p1ColB });

            Assert.IsFalse(zone.IsSatisfied, "A single player with 2 colliders must NOT satisfy requiredCount=2.");

            // Player 2 enters the zone -> now 2 distinct entities are inside
            onEnter.Invoke(zone, new object[] { p2Col });
            Assert.IsTrue(zone.IsSatisfied, "Two distinct players inside the zone must satisfy requiredCount=2.");

            // One collider of Player 1 exits, but FootB is still inside
            onExit.Invoke(zone, new object[] { p1ColA });
            Assert.IsTrue(zone.IsSatisfied, "Player 1 still has one collider inside; zone must remain satisfied.");

            // Second collider of Player 1 exits -> Player 1 is completely out
            onExit.Invoke(zone, new object[] { p1ColB });
            Assert.IsFalse(zone.IsSatisfied, "After Player 1 completely exits, only 1 player remains.");
        }

        [Test]
        public void ZoneTriggerCondition_DuplicateEnterAndDisabledCollider_CleansUpAccurately()
        {
            var zoneGo = CreateTrackedObject("ZonePrune");
            zoneGo.AddComponent<BoxCollider>().isTrigger = true;
            var zone = zoneGo.AddComponent<ZoneTriggerCondition>();
            zone.Configure(targetTag: string.Empty, requiredCount: 2);

            var player1Root = CreateTrackedObject("Player1Prune");
            player1Root.AddComponent<Rigidbody>();
            var p1ColA = player1Root.AddComponent<BoxCollider>();

            var player2Root = CreateTrackedObject("Player2Prune");
            player2Root.AddComponent<Rigidbody>();
            var p2Col = player2Root.AddComponent<BoxCollider>();

            var onEnter = typeof(ZoneTriggerCondition).GetMethod("OnTriggerEnter", BindingFlags.Instance | BindingFlags.NonPublic);

            // Duplicate OnTriggerEnter for the same collider must be idempotent
            onEnter.Invoke(zone, new object[] { p1ColA });
            onEnter.Invoke(zone, new object[] { p1ColA });
            Assert.IsFalse(zone.IsSatisfied, "Duplicate OnTriggerEnter for the same collider must count as 1 entity.");

            onEnter.Invoke(zone, new object[] { p2Col });
            Assert.IsTrue(zone.IsSatisfied);

            // Disabling Player 1's collider without OnTriggerExit must be pruned cleanly
            p1ColA.enabled = false;
            zone.PruneInactiveColliders();
            Assert.IsFalse(zone.IsSatisfied, "Disabled collider must be pruned from active zone entities.");
        }

        #endregion

        #region 3. CheckpointSystem Priority & Role Tracking Tests

        [Test]
        public void CheckpointSystem_RespectsPriority_AndTracksIndividualAndFusedRoles()
        {
            var sysGo = CreateTrackedObject("CheckpointSystem");
            var system = sysGo.AddComponent<CheckpointSystem>();

            var cp1Go = CreateTrackedObject("CP_1");
            cp1Go.transform.position = new Vector3(10f, 0f, 0f);
            var cp1 = cp1Go.AddComponent<Checkpoint>();

            var cp2Go = CreateTrackedObject("CP_2");
            cp2Go.transform.position = new Vector3(25f, 0f, 0f);
            var cp2 = cp2Go.AddComponent<Checkpoint>();

            typeof(Checkpoint).GetField("_priority", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(cp1, 1);
            typeof(Checkpoint).GetField("_priority", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(cp2, 2);

            system.RegisterCheckpointReached(cp1, PlayerRole.Legs, isFused: false);
            Assert.AreEqual(cp1, system.ActiveLegsCheckpoint);
            Assert.IsNull(system.ActiveTorsoCheckpoint);

            // Reaching higher-priority CP2 while fused updates both Legs and Torso
            system.RegisterCheckpointReached(cp2, PlayerRole.Legs, isFused: true);
            Assert.AreEqual(cp2, system.ActiveLegsCheckpoint);
            Assert.AreEqual(cp2, system.ActiveTorsoCheckpoint);

            // Attempting to register lower-priority CP1 must be ignored
            system.RegisterCheckpointReached(cp1, PlayerRole.Legs, isFused: true);
            Assert.AreEqual(cp2, system.ActiveLegsCheckpoint);
            Assert.AreEqual(cp2, system.ActiveTorsoCheckpoint);
        }

        #endregion

        #region 4. UIInputModuleFixer EventSystem Uniqueness Tests

        [Test]
        public void UIInputModuleFixer_DeduplicateEventSystems_RemovesDuplicatesAndPreservesPrimary()
        {
            var es1Go = CreateTrackedObject("EventSystem_Primary_Test");
            var primaryEs = es1Go.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es1Go.AddComponent<Game.Gameplay.UI.UIInputModuleFixer>();

            var es2Go = CreateTrackedObject("EventSystem_Duplicate_Test");
            var dupEs = es2Go.AddComponent<UnityEngine.EventSystems.EventSystem>();

            int destroyed = Game.Gameplay.UI.UIInputModuleFixer.DeduplicateEventSystems(
                primaryEs,
                new[] { primaryEs, dupEs }
            );

            Assert.AreEqual(1, destroyed, "DeduplicateEventSystems must destroy exactly the duplicate EventSystem.");
            Assert.IsTrue(primaryEs != null && primaryEs.enabled, "Primary EventSystem must remain intact and enabled.");
            Assert.IsTrue(dupEs == null, "Duplicate EventSystem must be destroyed.");
        }

        #endregion
    }
}
