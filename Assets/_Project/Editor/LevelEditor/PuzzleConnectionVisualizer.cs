using System.Collections.Generic;
using Game.Core.Interfaces;
using Game.Gameplay.Interactables;
using Game.Gameplay.Rooms;
using Game.Gameplay.Rooms.Conditions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor.LevelEditor
{
    public enum PuzzleVisualizerMode
    {
        Off = 0,
        SelectedOnly = 1,
        All = 2
    }

    public readonly struct ScenePuzzleLinkSummary
    {
        public readonly string Label;
        public readonly string Detail;
        public readonly Object TargetObject;
        public readonly bool HasError;

        public ScenePuzzleLinkSummary(string label, string detail, Object targetObject, bool hasError)
        {
            Label = label;
            Detail = detail;
            TargetObject = targetObject;
            HasError = hasError;
        }
    }

    [InitializeOnLoad]
    public static class PuzzleConnectionVisualizer
    {
        private const string ModePrefKey = "TPOB_PuzzleVisualizer_Mode";
        private const string LabelsPrefKey = "TPOB_PuzzleVisualizer_ShowLabels";
        private const string ToggleMenuPath = "TPOB/Puzzles/Visualizador de Conexiones (Toggle)";

        private static readonly Color ColorAnd = new Color(0.22f, 0.74f, 0.97f, 0.95f);
        private static readonly Color ColorOr = new Color(0.96f, 0.62f, 0.04f, 0.95f);
        private static readonly Color ColorTimed = new Color(0.75f, 0.52f, 0.99f, 0.95f);
        private static readonly Color ColorDirect = new Color(0.29f, 0.87f, 0.50f, 0.95f);
        private static readonly Color ColorRoom = new Color(0.98f, 0.80f, 0.08f, 0.95f);
        private static readonly Color ColorError = new Color(0.94f, 0.27f, 0.27f, 0.95f);
        private static readonly Color ColorActivePlay = new Color(0.18f, 0.96f, 0.42f, 0.98f);
        private static readonly Color ColorInactivePlay = new Color(0.95f, 0.35f, 0.25f, 0.85f);

        private static DoorMechanismTrigger[] _triggers = System.Array.Empty<DoorMechanismTrigger>();
        private static DoorMechanismConnector[] _connectors = System.Array.Empty<DoorMechanismConnector>();
        private static RoomCompletion[] _completions = System.Array.Empty<RoomCompletion>();
        private static RoomExitTrigger[] _exitTriggers = System.Array.Empty<RoomExitTrigger>();

        private static bool _cacheDirty = true;
        private static GUIStyle _badgeStyle;
        private static readonly HashSet<int> _selectedIds = new();
        private static readonly HashSet<ConditionBase> _visitedConditions = new();

        public static PuzzleVisualizerMode Mode
        {
            get => (PuzzleVisualizerMode)EditorPrefs.GetInt(ModePrefKey, (int)PuzzleVisualizerMode.All);
            set
            {
                EditorPrefs.SetInt(ModePrefKey, (int)value);
                Menu.SetChecked(ToggleMenuPath, value != PuzzleVisualizerMode.Off);
                SceneView.RepaintAll();
            }
        }

        public static bool ShowLabels
        {
            get => EditorPrefs.GetBool(LabelsPrefKey, true);
            set
            {
                EditorPrefs.SetBool(LabelsPrefKey, value);
                SceneView.RepaintAll();
            }
        }

        static PuzzleConnectionVisualizer()
        {
            SceneView.duringSceneGui -= HandleSceneGui;
            SceneView.duringSceneGui += HandleSceneGui;

            EditorApplication.hierarchyChanged -= HandleHierarchyChanged;
            EditorApplication.hierarchyChanged += HandleHierarchyChanged;

            EditorSceneManager.sceneOpened -= HandleSceneOpened;
            EditorSceneManager.sceneOpened += HandleSceneOpened;

            EditorApplication.delayCall += UpdateMenuCheckedState;
        }

        [MenuItem(ToggleMenuPath, false, 50)]
        private static void ToggleVisualizerMenu()
        {
            Mode = Mode == PuzzleVisualizerMode.Off
                ? PuzzleVisualizerMode.All
                : PuzzleVisualizerMode.Off;
        }

        [MenuItem(ToggleMenuPath, true)]
        private static bool ValidateToggleVisualizerMenu()
        {
            Menu.SetChecked(ToggleMenuPath, Mode != PuzzleVisualizerMode.Off);
            return true;
        }

        private static void UpdateMenuCheckedState()
        {
            Menu.SetChecked(ToggleMenuPath, Mode != PuzzleVisualizerMode.Off);
        }

        public static void InvalidateCache()
        {
            _cacheDirty = true;
            SceneView.RepaintAll();
        }

        public static void CollectSceneSummaries(List<ScenePuzzleLinkSummary> output)
        {
            output.Clear();
            EnsureCache();

            for (int i = 0; i < _triggers.Length; i++)
            {
                DoorMechanismTrigger trigger = _triggers[i];
                if (trigger == null) continue;
                if (trigger.Door == null && trigger.ConduitCable != null) continue;

                bool broken = trigger.Mechanism == null || trigger.Door == null;
                string mechName = trigger.Mechanism != null ? trigger.Mechanism.name : "<Sin Mecanismo>";
                string doorName = trigger.Door != null ? trigger.Door.name : "<Sin Puerta>";
                output.Add(new ScenePuzzleLinkSummary(
                    $"1-a-1: {mechName} -> {doorName}",
                    trigger.AutoCloseOnDeactivate ? "Auto-cierre" : "Mantener abierta",
                    trigger.gameObject,
                    broken));
            }

            for (int i = 0; i < _connectors.Length; i++)
            {
                DoorMechanismConnector conn = _connectors[i];
                if (conn == null) continue;

                bool broken = conn.TriggerCondition == null || conn.TargetDoor == null;
                string condTag = conn.TriggerCondition != null ? GetConditionShortName(conn.TriggerCondition) : "<Sin Condición>";
                string doorName = conn.TargetDoor != null ? conn.TargetDoor.name : "<Sin Puerta>";
                string inv = conn.InvertSignal ? " [NOT]" : string.Empty;
                output.Add(new ScenePuzzleLinkSummary(
                    $"{condTag}{inv} -> {doorName}",
                    conn.TriggerCondition != null ? conn.TriggerCondition.name : "Referencia faltante",
                    conn.TriggerCondition != null ? (Object)conn.TriggerCondition.gameObject : conn.gameObject,
                    broken));
            }

            for (int i = 0; i < _completions.Length; i++)
            {
                RoomCompletion comp = _completions[i];
                if (comp == null) continue;

                bool broken = comp.RootCondition == null;
                string condTag = comp.RootCondition != null ? GetConditionShortName(comp.RootCondition) : "<Sin Condición>";
                string doorName = comp.ExitDoor != null ? comp.ExitDoor.name : "Solo Completar Sala";
                output.Add(new ScenePuzzleLinkSummary(
                    $"RoomCompletion: {condTag} -> {doorName}",
                    comp.name,
                    comp.gameObject,
                    broken));
            }

            for (int i = 0; i < _exitTriggers.Length; i++)
            {
                RoomExitTrigger exit = _exitTriggers[i];
                if (exit == null) continue;

                output.Add(new ScenePuzzleLinkSummary(
                    $"Plataforma Victoria: {exit.name}",
                    exit.TransitionAction.ToString(),
                    exit.gameObject,
                    false));
            }
        }

        private static void HandleHierarchyChanged()
        {
            _cacheDirty = true;
        }

        private static void HandleSceneOpened(Scene scene, OpenSceneMode mode)
        {
            _cacheDirty = true;
        }

        private static void EnsureCache()
        {
            if (!_cacheDirty) return;
            _cacheDirty = false;

            _triggers = Object.FindObjectsByType<DoorMechanismTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            _connectors = Object.FindObjectsByType<DoorMechanismConnector>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            _completions = Object.FindObjectsByType<RoomCompletion>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            _exitTriggers = Object.FindObjectsByType<RoomExitTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }

        private static void HandleSceneGui(SceneView sceneView)
        {
            PuzzleVisualizerMode mode = Mode;
            if (mode == PuzzleVisualizerMode.Off) return;

            EnsureCache();
            RebuildSelectedIds();

            bool isPlaying = Application.isPlaying;
            bool showLabels = ShowLabels;

            DrawDoorTriggers(mode, isPlaying, showLabels);
            DrawDoorConnectors(mode, isPlaying, showLabels);
            DrawRoomCompletions(mode, isPlaying, showLabels);
            DrawRoomExitTriggers(mode, isPlaying, showLabels);
        }

        private static void RebuildSelectedIds()
        {
            _selectedIds.Clear();
            GameObject[] selected = Selection.gameObjects;
            if (selected == null) return;

            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i] != null)
                {
                    _selectedIds.Add(selected[i].GetInstanceID());
                }
            }
        }

        private static bool IsObjectOrAncestorSelected(GameObject go)
        {
            if (go == null || _selectedIds.Count == 0) return false;

            Transform current = go.transform;
            while (current != null)
            {
                if (_selectedIds.Contains(current.gameObject.GetInstanceID()))
                {
                    return true;
                }
                current = current.parent;
            }

            return false;
        }

        private static void DrawDoorTriggers(PuzzleVisualizerMode mode, bool isPlaying, bool showLabels)
        {
            for (int i = 0; i < _triggers.Length; i++)
            {
                DoorMechanismTrigger trigger = _triggers[i];
                if (trigger == null) continue;
                if (trigger.Door == null && trigger.ConduitCable != null) continue;

                bool highlighted = IsObjectOrAncestorSelected(trigger.gameObject)
                    || (trigger.Mechanism != null && IsObjectOrAncestorSelected(trigger.Mechanism.gameObject))
                    || (trigger.Door != null && IsObjectOrAncestorSelected(trigger.Door.gameObject));

                if (mode == PuzzleVisualizerMode.SelectedOnly && !highlighted) continue;

                if (trigger.Mechanism == null || trigger.Door == null)
                {
                    DrawErrorBadge(trigger.transform.position + Vector3.up * 1.4f, "[ROTO] DoorMechanismTrigger", trigger.gameObject, showLabels);
                    continue;
                }

                Vector3 start = trigger.Mechanism.transform.position + Vector3.up * 0.6f;
                Vector3 end = trigger.Door.transform.position + Vector3.up * 1.2f;

                Color color = ColorDirect;
                if (isPlaying)
                {
                    IInteractableMechanism mech = trigger.Mechanism as IInteractableMechanism;
                    if (mech == null) mech = trigger.Mechanism.GetComponent<IInteractableMechanism>();
                    color = mech != null && mech.IsActivated ? ColorActivePlay : ColorInactivePlay;
                }

                DrawConnectionArc(start, end, color, highlighted ? 4.5f : 2.5f);

                if (showLabels)
                {
                    Vector3 mid = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 0.6f;
                    DrawSelectableBadge(mid, "DIRECTO", color, trigger.gameObject);
                }
            }
        }

        private static void DrawDoorConnectors(PuzzleVisualizerMode mode, bool isPlaying, bool showLabels)
        {
            for (int i = 0; i < _connectors.Length; i++)
            {
                DoorMechanismConnector connector = _connectors[i];
                if (connector == null) continue;

                bool highlighted = IsObjectOrAncestorSelected(connector.gameObject)
                    || (connector.TargetDoor != null && IsObjectOrAncestorSelected(connector.TargetDoor.gameObject))
                    || IsConditionTreeSelected(connector.TriggerCondition);

                if (mode == PuzzleVisualizerMode.SelectedOnly && !highlighted) continue;

                if (connector.TriggerCondition == null || connector.TargetDoor == null)
                {
                    DrawErrorBadge(connector.transform.position + Vector3.up * 1.5f, "[ROTO] DoorMechanismConnector", connector.gameObject, showLabels);
                    continue;
                }

                _visitedConditions.Clear();
                Vector3 condPos = DrawConditionNode(connector.TriggerCondition, isPlaying, highlighted, showLabels);
                Vector3 doorPos = connector.TargetDoor.transform.position + Vector3.up * 1.2f;

                Color outColor = GetConditionColor(connector.TriggerCondition, isPlaying);
                if (isPlaying && connector.InvertSignal)
                {
                    outColor = !connector.TriggerCondition.IsSatisfied ? ColorActivePlay : ColorInactivePlay;
                }

                DrawConnectionArc(condPos, doorPos, outColor, highlighted ? 5.0f : 3.0f);

                if (showLabels && connector.InvertSignal)
                {
                    Vector3 mid = Vector3.Lerp(condPos, doorPos, 0.5f) + Vector3.up * 0.45f;
                    DrawSelectableBadge(mid, "NOT", outColor, connector.gameObject);
                }
            }
        }

        private static void DrawRoomCompletions(PuzzleVisualizerMode mode, bool isPlaying, bool showLabels)
        {
            for (int i = 0; i < _completions.Length; i++)
            {
                RoomCompletion comp = _completions[i];
                if (comp == null) continue;

                bool highlighted = IsObjectOrAncestorSelected(comp.gameObject)
                    || (comp.ExitDoor != null && IsObjectOrAncestorSelected(comp.ExitDoor.gameObject))
                    || IsConditionTreeSelected(comp.RootCondition);

                if (mode == PuzzleVisualizerMode.SelectedOnly && !highlighted) continue;

                if (comp.RootCondition == null)
                {
                    DrawErrorBadge(comp.transform.position + Vector3.up * 1.6f, "[ROTO] RoomCompletion", comp.gameObject, showLabels);
                    continue;
                }

                _visitedConditions.Clear();
                Vector3 condPos = DrawConditionNode(comp.RootCondition, isPlaying, highlighted, showLabels);
                Vector3 targetPos = comp.ExitDoor != null
                    ? comp.ExitDoor.transform.position + Vector3.up * 1.4f
                    : comp.transform.position + Vector3.up * 1.2f;

                Color lineColor = isPlaying
                    ? (comp.IsSatisfied ? ColorActivePlay : ColorInactivePlay)
                    : ColorRoom;

                DrawConnectionArc(condPos, targetPos, lineColor, highlighted ? 5.0f : 3.0f);

                if (showLabels)
                {
                    Vector3 mid = Vector3.Lerp(condPos, targetPos, 0.5f) + Vector3.up * 0.6f;
                    DrawSelectableBadge(mid, "ROOM EXIT", lineColor, comp.gameObject);
                }
            }
        }

        private static void DrawRoomExitTriggers(PuzzleVisualizerMode mode, bool isPlaying, bool showLabels)
        {
            for (int i = 0; i < _exitTriggers.Length; i++)
            {
                RoomExitTrigger exit = _exitTriggers[i];
                if (exit == null) continue;

                bool highlighted = IsObjectOrAncestorSelected(exit.gameObject);
                if (mode == PuzzleVisualizerMode.SelectedOnly && !highlighted) continue;

                Color color = isPlaying
                    ? (exit.IsTransitioning ? ColorActivePlay : ColorRoom)
                    : ColorRoom;

                BoxCollider box = exit.GetComponent<BoxCollider>();
                Vector3 center = exit.transform.position + Vector3.up * 1.2f;

                if (box != null)
                {
                    Matrix4x4 prevMatrix = Handles.matrix;
                    Color prevColor = Handles.color;
                    Handles.matrix = exit.transform.localToWorldMatrix;
                    Handles.color = color;
                    Handles.DrawWireCube(box.center, box.size);
                    Handles.matrix = prevMatrix;
                    Handles.color = prevColor;
                    center = exit.transform.TransformPoint(box.center) + Vector3.up * (box.size.y * 0.5f + 0.5f);
                }

                if (showLabels)
                {
                    string status = isPlaying
                        ? $"EXIT ({exit.TransitionAction}) | L:{(exit.HasLegs ? "OK" : "-")} T:{(exit.HasTorso ? "OK" : "-")}"
                        : $"VICTORIA / EXIT ({exit.TransitionAction})";
                    DrawSelectableBadge(center, status, color, exit.gameObject);
                }
            }
        }

        private static Vector3 DrawConditionNode(ConditionBase condition, bool isPlaying, bool highlighted, bool showLabels)
        {
            if (condition == null) return Vector3.zero;

            Vector3 fallbackPos = condition.transform.position + Vector3.up * 0.8f;
            if (!_visitedConditions.Add(condition))
            {
                return fallbackPos;
            }

            if (condition is MechanismCondition mechCond)
            {
                if (mechCond.MechanismTarget == null)
                {
                    DrawErrorBadge(fallbackPos, "[ROTO] MechanismCondition", mechCond.gameObject, showLabels);
                    return fallbackPos;
                }

                return mechCond.MechanismTarget.transform.position + Vector3.up * 0.6f;
            }

            if (condition is SocketCondition socketCond)
            {
                if (socketCond.Socket == null)
                {
                    DrawErrorBadge(fallbackPos, "[ROTO] SocketCondition", socketCond.gameObject, showLabels);
                    return fallbackPos;
                }

                return socketCond.Socket.transform.position + Vector3.up * 0.6f;
            }

            if (condition is ZoneTriggerCondition zoneCond)
            {
                return zoneCond.transform.position + Vector3.up * 0.8f;
            }

            IReadOnlyList<ConditionBase> children = GetChildConditions(condition);
            if (children == null || children.Count == 0)
            {
                DrawErrorBadge(fallbackPos, $"[VACIO] {GetConditionShortName(condition)}", condition.gameObject, showLabels);
                return fallbackPos;
            }

            Vector3 nodePos = ComputeCompositeAnchor(condition, children);
            Color nodeColor = GetConditionColor(condition, isPlaying);

            int satisfiedCount = 0;
            for (int i = 0; i < children.Count; i++)
            {
                ConditionBase child = children[i];
                if (child == null)
                {
                    DrawErrorBadge(nodePos + Vector3.up * 0.6f, "[ROTO] Sub-condición nula", condition.gameObject, showLabels);
                    continue;
                }

                if (child.IsSatisfied) satisfiedCount++;

                Vector3 childPos = DrawConditionNode(child, isPlaying, highlighted, showLabels);
                Color childColor = isPlaying
                    ? (child.IsSatisfied ? ColorActivePlay : ColorInactivePlay)
                    : nodeColor;

                DrawConnectionArc(childPos, nodePos, childColor, highlighted ? 4.2f : 2.4f);
            }

            Color prevColor = Handles.color;
            Handles.color = nodeColor;
            Handles.SphereHandleCap(0, nodePos, Quaternion.identity, highlighted ? 0.35f : 0.25f, EventType.Repaint);
            Handles.color = prevColor;

            if (showLabels)
            {
                string label = FormatCompositeBadge(condition, satisfiedCount, children.Count, isPlaying);
                DrawSelectableBadge(nodePos + Vector3.up * 0.5f, label, nodeColor, condition.gameObject);
            }

            return nodePos;
        }

        private static bool IsConditionTreeSelected(ConditionBase condition)
        {
            if (condition == null) return false;
            if (IsObjectOrAncestorSelected(condition.gameObject)) return true;

            if (condition is MechanismCondition mc && mc.MechanismTarget != null)
            {
                return IsObjectOrAncestorSelected(mc.MechanismTarget.gameObject);
            }

            if (condition is SocketCondition sc && sc.Socket != null)
            {
                return IsObjectOrAncestorSelected(sc.Socket.gameObject);
            }

            IReadOnlyList<ConditionBase> children = GetChildConditions(condition);
            if (children != null)
            {
                for (int i = 0; i < children.Count; i++)
                {
                    if (IsConditionTreeSelected(children[i])) return true;
                }
            }

            return false;
        }

        private static IReadOnlyList<ConditionBase> GetChildConditions(ConditionBase condition)
        {
            if (condition is AndCondition andCond) return andCond.Conditions;
            if (condition is OrCondition orCond) return orCond.Conditions;
            if (condition is TimedMechanismCondition timedCond) return timedCond.Conditions;
            return null;
        }

        private static Vector3 ComputeCompositeAnchor(ConditionBase composite, IReadOnlyList<ConditionBase> children)
        {
            if (composite.transform.position.sqrMagnitude > 0.01f)
            {
                return composite.transform.position;
            }

            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < children.Count; i++)
            {
                ConditionBase child = children[i];
                if (child == null) continue;
                sum += GetLeafApproximatePosition(child);
                count++;
            }

            if (count == 0) return Vector3.up * 1.5f;
            return (sum / count) + Vector3.up * 1.5f;
        }

        private static Vector3 GetLeafApproximatePosition(ConditionBase condition)
        {
            if (condition is MechanismCondition mc && mc.MechanismTarget != null)
            {
                return mc.MechanismTarget.transform.position;
            }

            if (condition is SocketCondition sc && sc.Socket != null)
            {
                return sc.Socket.transform.position;
            }

            return condition.transform.position;
        }

        private static Color GetConditionColor(ConditionBase condition, bool isPlaying)
        {
            if (isPlaying)
            {
                return condition != null && condition.IsSatisfied ? ColorActivePlay : ColorInactivePlay;
            }

            if (condition is AndCondition) return ColorAnd;
            if (condition is OrCondition) return ColorOr;
            if (condition is TimedMechanismCondition) return ColorTimed;
            return ColorDirect;
        }

        private static string GetConditionShortName(ConditionBase condition)
        {
            if (condition is AndCondition) return "AND";
            if (condition is OrCondition) return "OR";
            if (condition is TimedMechanismCondition timed) return $"SYNC {timed.TimeWindow:F1}s";
            if (condition is MechanismCondition) return "MECH";
            if (condition is SocketCondition) return "SOCKET";
            if (condition is ZoneTriggerCondition) return "ZONA";
            return condition.GetType().Name;
        }

        private static string FormatCompositeBadge(ConditionBase condition, int satisfiedCount, int totalCount, bool isPlaying)
        {
            string baseTag = GetConditionShortName(condition);
            return isPlaying
                ? $"{baseTag} ({satisfiedCount}/{totalCount})"
                : $"{baseTag} ({totalCount})";
        }

        private static void DrawConnectionArc(Vector3 start, Vector3 end, Color color, float width)
        {
            Vector3 delta = end - start;
            float sqrDist = delta.sqrMagnitude;
            if (sqrDist < 0.0001f) return;

            float arcHeight = Mathf.Clamp(Mathf.Sqrt(sqrDist) * 0.22f, 0.5f, 3.5f);
            Vector3 startTangent = start + Vector3.up * arcHeight;
            Vector3 endTangent = end + Vector3.up * arcHeight;

            Handles.DrawBezier(start, end, startTangent, endTangent, color, null, width);

            Vector3 arrowPos = EvaluateBezier(start, startTangent, endTangent, end, 0.65f);
            Vector3 aheadPos = EvaluateBezier(start, startTangent, endTangent, end, 0.72f);
            Vector3 dir = aheadPos - arrowPos;

            if (dir.sqrMagnitude > 0.0001f)
            {
                Color prevColor = Handles.color;
                Handles.color = color;
                float size = Mathf.Clamp(HandleUtility.GetHandleSize(arrowPos) * 0.14f, 0.12f, 0.45f);
                Handles.ConeHandleCap(0, arrowPos, Quaternion.LookRotation(dir.normalized), size, EventType.Repaint);
                Handles.color = prevColor;
            }
        }

        private static Vector3 EvaluateBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return (uu * u * p0) + (3f * uu * t * p1) + (3f * u * tt * p2) + (tt * t * p3);
        }

        private static void DrawSelectableBadge(Vector3 worldPos, string text, Color color, GameObject selectTarget)
        {
            EnsureBadgeStyle();

            Color prevColor = Handles.color;
            Handles.color = color;
            float handleSize = HandleUtility.GetHandleSize(worldPos) * 0.08f;
            if (Handles.Button(worldPos, Quaternion.identity, handleSize, handleSize * 1.4f, Handles.DotHandleCap))
            {
                if (selectTarget != null)
                {
                    Selection.activeGameObject = selectTarget;
                    EditorGUIUtility.PingObject(selectTarget);
                }
            }
            Handles.color = prevColor;

            Color prevGui = GUI.color;
            GUI.color = color;
            Handles.Label(worldPos + Vector3.up * 0.2f, text, _badgeStyle);
            GUI.color = prevGui;
        }

        private static void DrawErrorBadge(Vector3 worldPos, string text, GameObject selectTarget, bool showLabels)
        {
            Color prevColor = Handles.color;
            Handles.color = ColorError;
            Handles.DrawWireDisc(worldPos, Vector3.up, 0.5f);
            Handles.color = prevColor;

            if (showLabels)
            {
                DrawSelectableBadge(worldPos + Vector3.up * 0.35f, text, ColorError, selectTarget);
            }
        }

        private static void EnsureBadgeStyle()
        {
            if (_badgeStyle != null) return;

            _badgeStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11
            };
            _badgeStyle.normal.textColor = Color.white;
        }
    }
}
