using System.Collections.Generic;
using Game.Core.Interfaces;
using Game.Gameplay.Interactables;
using Game.Gameplay.Rooms.Conditions;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.LevelEditor
{
    public enum PuzzleLinkMode
    {
        And = 0,
        Or = 1,
        TimedSync = 2,
        SingleDirect = 3
    }

    public readonly struct PuzzleLinkOptions
    {
        public readonly PuzzleLinkMode Mode;
        public readonly float TimeWindow;
        public readonly bool ExpireWhileHeld;
        public readonly bool InvertSignal;
        public readonly bool ReplaceExistingDoorLinks;
        public readonly Transform ParentContainer;

        public PuzzleLinkOptions(
            PuzzleLinkMode mode,
            float timeWindow = 3f,
            bool expireWhileHeld = false,
            bool invertSignal = false,
            bool replaceExistingDoorLinks = true,
            Transform parentContainer = null)
        {
            Mode = mode;
            TimeWindow = timeWindow;
            ExpireWhileHeld = expireWhileHeld;
            InvertSignal = invertSignal;
            ReplaceExistingDoorLinks = replaceExistingDoorLinks;
            ParentContainer = parentContainer;
        }
    }

    public readonly struct PuzzleLinkResult
    {
        public readonly bool Success;
        public readonly string Message;
        public readonly GameObject LinkRoot;
        public readonly int ConditionCount;
        public readonly int ReplacedPreviousLinks;

        public PuzzleLinkResult(
            bool success,
            string message,
            GameObject linkRoot = null,
            int conditionCount = 0,
            int replacedPreviousLinks = 0)
        {
            Success = success;
            Message = message;
            LinkRoot = linkRoot;
            ConditionCount = conditionCount;
            ReplacedPreviousLinks = replacedPreviousLinks;
        }
    }

    public static class PuzzleLinkerService
    {
        public static bool IsSupportedSource(GameObject candidate)
        {
            if (candidate == null) return false;
            return ResolveSourceComponent(candidate) != null;
        }

        public static string GetSourceTypeLabel(GameObject candidate)
        {
            if (candidate == null) return "Nulo";
            if (candidate.GetComponentInChildren<LeverMechanism>(true) != null) return "Palanca";
            if (candidate.GetComponentInChildren<TargetButton>(true) != null) return "Botón";
            if (candidate.GetComponentInChildren<WeightPlatform>(true) != null) return "Plataforma Peso";
            if (candidate.GetComponentInChildren<PuzzleSocket>(true) != null) return "Socket";
            if (candidate.GetComponentInChildren<ZoneTriggerCondition>(true) != null) return "Zona Trigger";
            if (candidate.GetComponentInChildren<ConditionBase>(true) != null) return "Condición";
            if (candidate.GetComponentInChildren<IInteractableMechanism>(true) != null) return "Mecanismo";
            return "No compatible";
        }

        public static void ExtractSelection(
            GameObject[] selection,
            List<GameObject> mechanismsOut,
            out SlidingDoor doorOut)
        {
            mechanismsOut.Clear();
            doorOut = null;

            if (selection == null || selection.Length == 0) return;

            var seen = new HashSet<GameObject>();
            for (int i = 0; i < selection.Length; i++)
            {
                GameObject go = selection[i];
                if (go == null) continue;

                SlidingDoor door = go.GetComponentInChildren<SlidingDoor>(true);
                if (door != null)
                {
                    if (doorOut == null)
                    {
                        doorOut = door;
                    }
                    continue;
                }

                if (IsSupportedSource(go) && seen.Add(go))
                {
                    mechanismsOut.Add(go);
                }
            }
        }

        public static PuzzleLinkResult LinkMechanismsToDoor(
            IReadOnlyList<GameObject> sources,
            SlidingDoor targetDoor,
            PuzzleLinkOptions options)
        {
            if (targetDoor == null)
            {
                return new PuzzleLinkResult(false, "[Aviso] Asigna o selecciona una Puerta Corrediza de destino.");
            }

            List<MonoBehaviour> resolvedSources = CollectUniqueSources(sources);
            if (resolvedSources.Count == 0)
            {
                return new PuzzleLinkResult(false, "[Aviso] Agrega al menos un mecanismo compatible (Palanca, Botón, Plataforma de Peso, Socket o Condición).");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Link Puzzle ({options.Mode}) to {targetDoor.name}");

            int replacedCount = 0;
            if (options.ReplaceExistingDoorLinks)
            {
                replacedCount = RemoveExistingDoorLinks(targetDoor);
            }

            bool useSingleDirect =
                options.Mode == PuzzleLinkMode.SingleDirect &&
                resolvedSources.Count == 1 &&
                !options.InvertSignal &&
                resolvedSources[0] is IInteractableMechanism &&
                !(resolvedSources[0] is ConditionBase);

            if (useSingleDirect)
            {
                MonoBehaviour source = resolvedSources[0];
                DoorMechanismTrigger trigger = targetDoor.GetComponent<DoorMechanismTrigger>();
                if (trigger == null)
                {
                    trigger = Undo.AddComponent<DoorMechanismTrigger>(targetDoor.gameObject);
                }
                else
                {
                    Undo.RecordObject(trigger, "Configure DoorMechanismTrigger");
                }

                trigger.Configure(source, targetDoor, autoClose: true);
                EditorUtility.SetDirty(trigger);
                EditorUtility.SetDirty(targetDoor);
                Undo.CollapseUndoOperations(undoGroup);
                PuzzleConnectionVisualizer.InvalidateCache();

                return new PuzzleLinkResult(
                    true,
                    $"[Exito] Enlace directo 1-a-1: '{source.name}' -> '{targetDoor.name}'.",
                    targetDoor.gameObject,
                    1,
                    replacedCount);
            }

            Transform linksParent = EnsureLinksParent(options.ParentContainer, targetDoor.transform);
            string modeLabel = options.Mode.ToString();
            var linkRoot = new GameObject($"PuzzleLink_{targetDoor.name}_{modeLabel}");
            Undo.RegisterCreatedObjectUndo(linkRoot, "Create Puzzle Link Node");
            linkRoot.transform.SetParent(linksParent, true);
            linkRoot.transform.position = ComputeCentroid(resolvedSources, targetDoor.transform.position);

            var subConditions = new ConditionBase[resolvedSources.Count];
            for (int i = 0; i < resolvedSources.Count; i++)
            {
                subConditions[i] = CreateOrReuseCondition(linkRoot.transform, resolvedSources[i], i);
            }

            ConditionBase rootCondition;
            if (subConditions.Length == 1 && options.Mode != PuzzleLinkMode.TimedSync)
            {
                rootCondition = subConditions[0];
            }
            else
            {
                rootCondition = CreateCompositeCondition(linkRoot, subConditions, options);
            }

            DoorMechanismConnector connector = targetDoor.GetComponent<DoorMechanismConnector>();
            if (connector == null)
            {
                connector = Undo.AddComponent<DoorMechanismConnector>(targetDoor.gameObject);
            }
            else
            {
                Undo.RecordObject(connector, "Configure DoorMechanismConnector");
            }

            connector.Configure(rootCondition, targetDoor, options.InvertSignal);
            EditorUtility.SetDirty(connector);
            EditorUtility.SetDirty(targetDoor);
            EditorUtility.SetDirty(linkRoot);

            Undo.CollapseUndoOperations(undoGroup);
            PuzzleConnectionVisualizer.InvalidateCache();

            string invertTag = options.InvertSignal ? " [INVERTIDO]" : string.Empty;
            string syncTag = options.Mode == PuzzleLinkMode.TimedSync ? $" ({options.TimeWindow:F1}s)" : string.Empty;
            string replacedTag = replacedCount > 0 ? $" (reemplazó {replacedCount} enlace previo)" : string.Empty;

            return new PuzzleLinkResult(
                true,
                $"[Exito] {resolvedSources.Count} mecanismo(s) vinculados a '{targetDoor.name}' en modo {modeLabel}{syncTag}{invertTag}{replacedTag}.",
                linkRoot,
                resolvedSources.Count,
                replacedCount);
        }

        private static List<MonoBehaviour> CollectUniqueSources(IReadOnlyList<GameObject> sources)
        {
            var result = new List<MonoBehaviour>();
            if (sources == null) return result;

            var seen = new HashSet<MonoBehaviour>();
            for (int i = 0; i < sources.Count; i++)
            {
                GameObject go = sources[i];
                if (go == null) continue;

                MonoBehaviour comp = ResolveSourceComponent(go);
                if (comp != null && seen.Add(comp))
                {
                    result.Add(comp);
                }
            }

            return result;
        }

        private static MonoBehaviour ResolveSourceComponent(GameObject go)
        {
            PuzzleSocket socket = go.GetComponentInChildren<PuzzleSocket>(true);
            if (socket != null) return socket;

            ConditionBase condition = go.GetComponentInChildren<ConditionBase>(true);
            if (condition != null) return condition;

            IInteractableMechanism mechanism = go.GetComponentInChildren<IInteractableMechanism>(true);
            if (mechanism is MonoBehaviour mechMb)
            {
                return mechMb;
            }

            return null;
        }

        private static int RemoveExistingDoorLinks(SlidingDoor targetDoor)
        {
            int removed = 0;

            DoorMechanismTrigger[] existingTriggers = targetDoor.GetComponents<DoorMechanismTrigger>();
            for (int i = 0; i < existingTriggers.Length; i++)
            {
                DoorMechanismTrigger trigger = existingTriggers[i];
                if (trigger != null && (trigger.Door == targetDoor || trigger.Door != null))
                {
                    Undo.DestroyObjectImmediate(trigger);
                    removed++;
                }
            }

            DoorMechanismConnector[] existingConnectors = targetDoor.GetComponents<DoorMechanismConnector>();
            for (int i = 0; i < existingConnectors.Length; i++)
            {
                DoorMechanismConnector connector = existingConnectors[i];
                if (connector != null)
                {
                    Undo.DestroyObjectImmediate(connector);
                    removed++;
                }
            }

            return removed;
        }

        private static Transform EnsureLinksParent(Transform preferredRoot, Transform fallbackSibling)
        {
            if (preferredRoot != null)
            {
                Transform existing = preferredRoot.Find("PuzzleLinks");
                if (existing != null) return existing;

                var container = new GameObject("PuzzleLinks");
                Undo.RegisterCreatedObjectUndo(container, "Create PuzzleLinks Container");
                container.transform.SetParent(preferredRoot, false);
                return container.transform;
            }

            return fallbackSibling.parent;
        }

        private static Vector3 ComputeCentroid(List<MonoBehaviour> sources, Vector3 doorPos)
        {
            Vector3 sum = doorPos;
            for (int i = 0; i < sources.Count; i++)
            {
                sum += sources[i].transform.position;
            }

            Vector3 avg = sum / (sources.Count + 1);
            avg.y += 1.5f;
            return avg;
        }

        private static ConditionBase CreateOrReuseCondition(Transform parent, MonoBehaviour source, int index)
        {
            if (source is ConditionBase existingCondition)
            {
                return existingCondition;
            }

            if (source is PuzzleSocket socket)
            {
                var socketCondGo = new GameObject($"Cond_{index + 1}_{socket.name}");
                Undo.RegisterCreatedObjectUndo(socketCondGo, "Create SocketCondition");
                socketCondGo.transform.SetParent(parent, false);
                socketCondGo.transform.position = socket.transform.position + Vector3.up * 0.5f;

                var socketCond = socketCondGo.AddComponent<SocketCondition>();
                socketCond.Configure(socket);
                EditorUtility.SetDirty(socketCond);
                return socketCond;
            }

            var mechCondGo = new GameObject($"Cond_{index + 1}_{source.name}");
            Undo.RegisterCreatedObjectUndo(mechCondGo, "Create MechanismCondition");
            mechCondGo.transform.SetParent(parent, false);
            mechCondGo.transform.position = source.transform.position + Vector3.up * 0.5f;

            var mechCond = mechCondGo.AddComponent<MechanismCondition>();
            mechCond.Configure(source, requiredState: true);
            EditorUtility.SetDirty(mechCond);
            return mechCond;
        }

        private static ConditionBase CreateCompositeCondition(
            GameObject linkRoot,
            ConditionBase[] subConditions,
            PuzzleLinkOptions options)
        {
            switch (options.Mode)
            {
                case PuzzleLinkMode.Or:
                    var orCond = linkRoot.AddComponent<OrCondition>();
                    orCond.SetConditions(subConditions);
                    EditorUtility.SetDirty(orCond);
                    return orCond;

                case PuzzleLinkMode.TimedSync:
                    var timedCond = linkRoot.AddComponent<TimedMechanismCondition>();
                    float window = Mathf.Max(0.25f, options.TimeWindow);
                    timedCond.Configure(subConditions, window, options.ExpireWhileHeld);
                    EditorUtility.SetDirty(timedCond);
                    return timedCond;

                default:
                    var andCond = linkRoot.AddComponent<AndCondition>();
                    andCond.SetConditions(subConditions);
                    EditorUtility.SetDirty(andCond);
                    return andCond;
            }
        }
    }
}
