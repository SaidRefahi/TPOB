using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Core.Interfaces;
using Game.Editor.LevelEditor;
using Game.Gameplay.Interactables;
using Game.Gameplay.Rooms;
using Game.Gameplay.Rooms.Conditions;
using NUnit.Framework;
using UnityEngine;

namespace Game.Editor.Tests
{
    [TestFixture]
    public sealed class PuzzleLinkerUnitTests
    {
        private readonly List<GameObject> _createdObjects = new();
        private bool _exitTriggered;

        [SetUp]
        public void SetUp()
        {
            _exitTriggered = false;
        }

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
        }

        private GameObject CreateTrackedObject(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private void HandleExitTriggered()
        {
            _exitTriggered = true;
        }

        private sealed class FakeMechanism : MonoBehaviour, IInteractableMechanism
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

        private sealed class FakeRobotCoordinator : IRobotCoordinator
        {
            private readonly bool _isFused;

            public FakeRobotCoordinator(bool isFused)
            {
                _isFused = isFused;
            }

            public bool IsFused => _isFused;
            public bool CanFuse() => !_isFused;
            public void RequestFusion() { }
            public void RequestSeparation() { }
        }

        private sealed class FakeLevelManager : ILevelManager
        {
            public int AdvanceCount { get; private set; }
            public int VictoryCount { get; private set; }
            public int LastLoadedRoomIndex { get; private set; } = -1;

            public int CurrentRoomIndex => 0;
            public string CurrentRoomName => "TestRoom";
            public int TotalRooms => 2;
            public bool IsLastRoom => false;
            public bool IsLoading => false;

            public event Action<int, string> OnRoomLoaded
            {
                add { }
                remove { }
            }

            public event Action<int, string> OnRoomUnloaded
            {
                add { }
                remove { }
            }

            public UniTask LoadRoomAsync(int roomIndex, CancellationToken ct = default)
            {
                LastLoadedRoomIndex = roomIndex;
                return UniTask.CompletedTask;
            }

            public UniTask AdvanceToNextRoomAsync(CancellationToken ct = default)
            {
                AdvanceCount++;
                return UniTask.CompletedTask;
            }

            public UniTask LoadVictorySceneAsync(CancellationToken ct = default)
            {
                VictoryCount++;
                return UniTask.CompletedTask;
            }
        }

        [Test]
        public void LinkMechanisms_AndMode_RequiresAllLeversToOpenDoor()
        {
            var root = CreateTrackedObject("LevelRoot");
            var leverA = CreateTrackedObject("LeverA");
            var mechA = leverA.AddComponent<FakeMechanism>();
            var leverB = CreateTrackedObject("LeverB");
            var mechB = leverB.AddComponent<FakeMechanism>();
            var doorGo = CreateTrackedObject("Door");
            var door = doorGo.AddComponent<SlidingDoor>();

            var result = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverA, leverB },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.And, parentContainer: root.transform));

            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual(2, result.ConditionCount);
            Assert.IsNotNull(result.LinkRoot);
            Assert.IsFalse(door.IsOpened);

            mechA.SetActivated(true);
            Assert.IsFalse(door.IsOpened);

            mechB.SetActivated(true);
            Assert.IsTrue(door.IsOpened);

            mechA.SetActivated(false);
            Assert.IsFalse(door.IsOpened);
        }

        [Test]
        public void LinkMechanisms_OrMode_OpensWithAnyLever()
        {
            var root = CreateTrackedObject("LevelRoot");
            var leverA = CreateTrackedObject("LeverA");
            var mechA = leverA.AddComponent<FakeMechanism>();
            var leverB = CreateTrackedObject("LeverB");
            var mechB = leverB.AddComponent<FakeMechanism>();
            var doorGo = CreateTrackedObject("Door");
            var door = doorGo.AddComponent<SlidingDoor>();

            var result = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverA, leverB },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.Or, parentContainer: root.transform));

            Assert.IsTrue(result.Success, result.Message);
            Assert.IsFalse(door.IsOpened);

            mechB.SetActivated(true);
            Assert.IsTrue(door.IsOpened);

            mechB.SetActivated(false);
            Assert.IsFalse(door.IsOpened);

            mechA.SetActivated(true);
            Assert.IsTrue(door.IsOpened);
        }

        [Test]
        public void LinkMechanisms_TimedSyncMode_ConfiguresTimeWindowAndOpensOnSync()
        {
            var root = CreateTrackedObject("LevelRoot");
            var leverA = CreateTrackedObject("LeverA");
            var mechA = leverA.AddComponent<FakeMechanism>();
            var leverB = CreateTrackedObject("LeverB");
            var mechB = leverB.AddComponent<FakeMechanism>();
            var doorGo = CreateTrackedObject("Door");
            var door = doorGo.AddComponent<SlidingDoor>();

            var result = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverA, leverB },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.TimedSync, timeWindow: 4.5f, expireWhileHeld: true, parentContainer: root.transform));

            Assert.IsTrue(result.Success, result.Message);
            var timed = result.LinkRoot.GetComponent<TimedMechanismCondition>();
            Assert.IsNotNull(timed);
            Assert.AreEqual(4.5f, timed.TimeWindow, 0.001f);
            Assert.IsTrue(timed.ExpireWhileHeld);

            mechA.SetActivated(true);
            Assert.IsFalse(door.IsOpened);

            mechB.SetActivated(true);
            Assert.IsTrue(door.IsOpened);
        }

        [Test]
        public void LinkMechanisms_InvertSignal_OpensWhenConditionFalse()
        {
            var root = CreateTrackedObject("LevelRoot");
            var leverA = CreateTrackedObject("LeverA");
            var mechA = leverA.AddComponent<FakeMechanism>();
            var leverB = CreateTrackedObject("LeverB");
            var mechB = leverB.AddComponent<FakeMechanism>();
            var doorGo = CreateTrackedObject("Door");
            var door = doorGo.AddComponent<SlidingDoor>();

            var result = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverA, leverB },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.And, invertSignal: true, parentContainer: root.transform));

            Assert.IsTrue(result.Success, result.Message);
            Assert.IsTrue(door.IsOpened);

            mechA.SetActivated(true);
            mechB.SetActivated(true);
            Assert.IsFalse(door.IsOpened);
        }

        [Test]
        public void LinkMechanisms_ReplaceExistingTrigger_RemovesConflictingDoorMechanismTrigger()
        {
            var root = CreateTrackedObject("LevelRoot");
            var leverA = CreateTrackedObject("LeverA");
            leverA.AddComponent<FakeMechanism>();
            var leverB = CreateTrackedObject("LeverB");
            leverB.AddComponent<FakeMechanism>();
            var doorGo = CreateTrackedObject("Door");
            var door = doorGo.AddComponent<SlidingDoor>();

            var firstResult = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverA },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.SingleDirect, parentContainer: root.transform));
            Assert.IsTrue(firstResult.Success);
            Assert.IsNotNull(doorGo.GetComponent<DoorMechanismTrigger>());

            var secondResult = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverA, leverB },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.And, replaceExistingDoorLinks: true, parentContainer: root.transform));

            Assert.IsTrue(secondResult.Success);
            Assert.AreEqual(1, secondResult.ReplacedPreviousLinks);
            Assert.IsNull(doorGo.GetComponent<DoorMechanismTrigger>());
            Assert.IsNotNull(doorGo.GetComponent<DoorMechanismConnector>());
        }

        [Test]
        public void LinkMechanisms_MixedLeverAndSocket_CreatesMechanismAndSocketConditions()
        {
            var root = CreateTrackedObject("LevelRoot");
            var leverGo = CreateTrackedObject("Lever");
            leverGo.AddComponent<FakeMechanism>();
            var socketGo = CreateTrackedObject("Socket");
            socketGo.AddComponent<BoxCollider>();
            socketGo.AddComponent<PuzzleSocket>();
            var doorGo = CreateTrackedObject("Door");
            var door = doorGo.AddComponent<SlidingDoor>();

            var result = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverGo, socketGo },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.And, parentContainer: root.transform));

            Assert.IsTrue(result.Success, result.Message);
            var andCond = result.LinkRoot.GetComponent<AndCondition>();
            Assert.IsNotNull(andCond);
            Assert.AreEqual(2, andCond.Conditions.Count);
            Assert.IsInstanceOf<MechanismCondition>(andCond.Conditions[0]);
            Assert.IsInstanceOf<SocketCondition>(andCond.Conditions[1]);
        }

        [Test]
        public void LinkMechanisms_DoesNotCreateSceneLineRenderers()
        {
            var root = CreateTrackedObject("LevelRoot");
            var leverA = CreateTrackedObject("LeverA");
            leverA.AddComponent<FakeMechanism>();
            var leverB = CreateTrackedObject("LeverB");
            leverB.AddComponent<FakeMechanism>();
            var doorGo = CreateTrackedObject("Door");
            var door = doorGo.AddComponent<SlidingDoor>();

            var result = PuzzleLinkerService.LinkMechanismsToDoor(
                new[] { leverA, leverB },
                door,
                new PuzzleLinkOptions(PuzzleLinkMode.And, parentContainer: root.transform));

            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual(0, root.GetComponentsInChildren<LineRenderer>(true).Length);
            Assert.AreEqual(0, doorGo.GetComponentsInChildren<LineRenderer>(true).Length);
        }

        [Test]
        public void RoomExitTrigger_Separated_RequiresBothLegsAndTorso_EvenInSinglePlayer()
        {
            var exitGo = CreateTrackedObject("VictoryPlatform");
            var exitTrigger = exitGo.AddComponent<RoomExitTrigger>();
            var fakeLevel = new FakeLevelManager();
            var separatedCoordinator = new FakeRobotCoordinator(isFused: false);

            exitTrigger.Construct(fakeLevel, separatedCoordinator);
            exitTrigger.OnExitTriggered += HandleExitTriggered;

            exitTrigger.EvaluatePresenceState(hasLegs: true, hasTorso: false);
            Assert.IsFalse(_exitTriggered);
            Assert.IsFalse(exitTrigger.IsTransitioning);
            Assert.AreEqual(0, fakeLevel.AdvanceCount);

            exitTrigger.EvaluatePresenceState(hasLegs: false, hasTorso: true);
            Assert.IsFalse(_exitTriggered);
            Assert.IsFalse(exitTrigger.IsTransitioning);
            Assert.AreEqual(0, fakeLevel.AdvanceCount);

            exitTrigger.EvaluatePresenceState(hasLegs: true, hasTorso: true);
            Assert.IsTrue(_exitTriggered);
            Assert.IsTrue(exitTrigger.IsTransitioning);
            Assert.AreEqual(1, fakeLevel.AdvanceCount);

            exitTrigger.OnExitTriggered -= HandleExitTriggered;
        }

        [Test]
        public void RoomExitTrigger_Fused_TriggersWithSingleBody_WithoutDoorOrRoomController()
        {
            var unrelatedDoorGo = CreateTrackedObject("UnrelatedDoor");
            unrelatedDoorGo.AddComponent<SlidingDoor>();

            var exitGo = CreateTrackedObject("VictoryPlatform");
            var exitTrigger = exitGo.AddComponent<RoomExitTrigger>();
            var fakeLevel = new FakeLevelManager();
            var fusedCoordinator = new FakeRobotCoordinator(isFused: true);

            exitTrigger.Construct(fakeLevel, fusedCoordinator);
            exitTrigger.Configure(null, ExitTransitionAction.LoadVictoryScene);
            exitTrigger.OnExitTriggered += HandleExitTriggered;

            exitTrigger.EvaluatePresenceState(hasLegs: true, hasTorso: false);

            Assert.IsTrue(_exitTriggered);
            Assert.IsTrue(exitTrigger.IsTransitioning);
            Assert.AreEqual(1, fakeLevel.VictoryCount);
            Assert.AreEqual(0, fakeLevel.AdvanceCount);

            exitTrigger.OnExitTriggered -= HandleExitTriggered;
        }
    }
}
