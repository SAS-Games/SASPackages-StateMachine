#if STATE_MACHINE_DEBUG
using System.Collections.Generic;
#endif
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SAS.StateMachineGraph.Editor
{
#if STATE_MACHINE_DEBUG
    internal sealed class StateMachineDebugInspector
#else
    internal static class StateMachineDebugInspector
#endif
    {
#if STATE_MACHINE_DEBUG
        private static readonly (ActionExecuteEvent Phase, string Label)[] ActionPhases =
        {
            (ActionExecuteEvent.OnStateEnter, "Enter"),
            (ActionExecuteEvent.OnFixedUpdate, "Fixed Update"),
            (ActionExecuteEvent.OnUpdate, "Update"),
            (ActionExecuteEvent.OnLateUpdate, "Late Update"),
            (ActionExecuteEvent.OnStateExit, "Exit")
        };

        private static readonly string[] InspectionTabs = { "Actions", "Conditions" };
        private readonly StateMachineDebugValueInspector _values = new();
        private readonly Dictionary<StateMachineDebugTransitionStats, bool> _expandedTransitions = new();
        private readonly HashSet<(StateMachineDebugTransitionStats Transition, int Index)> _expandedConditions = new();
        private ITransitionNode _inspectedNode;
        private (ActionExecuteEvent Phase, int Index)? _selectedAction;
        private int _selectedTab;
#endif

#if STATE_MACHINE_DEBUG
        internal void DrawForNode(TransitionNodeModel model, RuntimeStateMachineController controller)
#else
        internal static void DrawForNode(TransitionNodeModel model, RuntimeStateMachineController controller)
#endif
        {
            var session = StateMachineDebugSession.Instance;
            if (model == null)
                return;
#if !STATE_MACHINE_DEBUG
            if (!session.IsEnabled)
                return;
#endif

            var actor = ResolveActor(session);
#if STATE_MACHINE_DEBUG
            var runtimeNode = StateMachineDebugRuntime.FindNode(actor, model);
            string graphName = runtimeNode?.Graph?.Name ?? FindGraphName(controller, model);
#else
            string graphName = FindGraphName(controller, model);
#endif
            string nodeKey = StateMachineDebugNodeKey.Create(StateMachineDebugNodeKey.GetActorName(actor), graphName, model.name);
#if STATE_MACHINE_DEBUG
            if (!session.IsEnabled && string.IsNullOrEmpty(nodeKey))
                return;

            if (!ReferenceEquals(_inspectedNode, runtimeNode))
            {
                _inspectedNode = runtimeNode;
                _selectedAction = null;
                _expandedTransitions.Clear();
                _expandedConditions.Clear();
                _values.Reset();
            }
#endif

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Play Mode Debug", EditorStyles.boldLabel);
                DrawBreakpointControls(session, model, nodeKey);
#if STATE_MACHINE_DEBUG
                if (!session.IsEnabled)
                    return;

                if (runtimeNode == null)
                {
                    string guidance = !Application.isPlaying ? "Enter Play Mode to inspect runtime values." :
                        actor == null ? "Select an Actor in the Hierarchy." :
                        "This node has no runtime instance for the selected Actor.";
                    EditorGUILayout.HelpBox(guidance, MessageType.Info);
                    return;
                }

                DrawNodeStatus(session, actor, runtimeNode);
                if (runtimeNode is State state)
                {
                    _selectedTab = GUILayout.Toolbar(_selectedTab, InspectionTabs, EditorStyles.miniButton);
                    if (_selectedTab == 0)
                        DrawActions(session, state);
                    else
                        DrawConditions(session, runtimeNode);
                }
                else
                {
                    EditorGUILayout.LabelField("Conditions", EditorStyles.miniBoldLabel);
                    DrawConditions(session, runtimeNode);
                }
#endif
            }
        }

        private static void DrawBreakpointControls(StateMachineDebugSession session, TransitionNodeModel model, string nodeKey)
        {
            if (string.IsNullOrEmpty(nodeKey))
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Break On");
                DrawBreakpointToggle(session, nodeKey, StateMachineDebugEventType.NodeEnter, "Enter");
                using (new EditorGUI.DisabledScope(!StateMachineDebugSession.HasDetailedCapture || model is EntryStateModel or ExitStateModel))
                    DrawBreakpointToggle(session, nodeKey, StateMachineDebugEventType.NodeExit, "Exit");
            }
        }

        private static void DrawBreakpointToggle(StateMachineDebugSession session, string nodeKey,
            StateMachineDebugEventType eventType, string label)
        {
            bool previous = session.IsBreakpointEnabled(nodeKey, eventType);
            bool enabled = GUILayout.Toggle(previous, label, EditorStyles.miniButton);
            if (enabled == previous)
                return;

            if (session.HasBreakpoint(nodeKey, eventType))
                session.SetBreakpointEnabled(new StateMachineDebugBreakpoint(nodeKey, eventType), enabled);
            else if (enabled)
                session.AddBreakpoint(nodeKey, eventType);
        }

#if STATE_MACHINE_DEBUG
        private static void DrawNodeStatus(StateMachineDebugSession session, Actor actor, ITransitionNode node)
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Actor", actor, typeof(Actor), true);
            if (ReferenceEquals(node, session.PausedNode) && actor == session.PausedActor)
            {
                string reason = session.PausedAfterStateStep ? "Next State" :
                    StateMachineDebugBreakpoint.GetEventLabel(session.PausedEventType);
                EditorGUILayout.LabelField("Paused On", reason);
            }
            else if (node.ActiveState != null && ReferenceEquals(actor.CurrentState, node.ActiveState))
            {
                EditorGUILayout.LabelField("Status", "Active");
            }

            if (session.TryGetNodeStats(node, out var stats) && stats.EnterCount > 0)
                EditorGUILayout.LabelField("Entered", $"{stats.EnterCount} times \u00b7 Last frame {stats.LastEnteredFrame}");

            EditorGUILayout.Space(4f);
        }

        private void DrawActions(StateMachineDebugSession session, State state)
        {
            bool hasActions = false;
            foreach (var (phase, label) in ActionPhases)
            {
                var actions = StateMachineDebugRuntime.GetActions(state, phase);
                if (actions.Count == 0)
                    continue;

                hasActions = true;
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
                for (int index = 0; index < actions.Count; index++)
                    DrawAction(session, state, phase, index, actions[index]);
            }

            if (!hasActions)
                EditorGUILayout.LabelField("This state has no runtime actions.", EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawAction(StateMachineDebugSession session, State state, ActionExecuteEvent phase, int index, IStateAction action)
        {
            var slot = (phase, index);
            bool expanded = _selectedAction == slot;
            session.TryGetActionStats(state, index, phase, out var stats);
            var type = action?.GetType();
            string name = type == null ? "Missing Action" : ObjectNames.NicifyVariableName(type.Name);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                bool next = EditorGUILayout.Foldout(expanded, new GUIContent($"{index + 1}. {name}", type?.FullName), true);
                if (next != expanded)
                {
                    _selectedAction = next ? slot : null;
                    _values.Reset();
                    expanded = next;
                }

                string status = stats?.IsExecuting == true ? "Executing" : stats == null || stats.ExecutionCount == 0
                    ? "Hasn't run" : $"{stats.ExecutionCount} executions \u00b7 Last frame {stats.LastExecutedFrame}";
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
                if (expanded)
                {
                    EditorGUILayout.Space(3f);
                    _values.Draw(action, "action");
                }
            }
        }

        private void DrawConditions(StateMachineDebugSession session, ITransitionNode node)
        {
            var transitions = session.GetTransitionStats(node);
            if (transitions.Count == 0)
            {
                EditorGUILayout.LabelField("No transition checks have been captured for this node.", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            for (int index = 0; index < transitions.Count; index++)
                DrawTransition(transitions[index], index);
        }

        private void DrawTransition(StateMachineDebugTransitionStats transition, int index)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string result = transition.IsWaitingForExitTime ? "Waiting for exit time" :
                    !transition.HasResult ? "Pending" : transition.LastResult ? "Passed" : "Blocked";
                bool expanded = _expandedTransitions.TryGetValue(transition, out bool saved) ? saved : index == 0;
                expanded = EditorGUILayout.Foldout(expanded, $"To {transition.TargetNodeName}  \u00b7  {result}", true);
                _expandedTransitions[transition] = expanded;
                EditorGUILayout.LabelField($"{transition.EvaluationCount} checks \u00b7 Last frame {transition.LastEvaluatedFrame}",
                    EditorStyles.wordWrappedMiniLabel);
                if (!expanded)
                    return;

                if (transition.ConditionResults.Length == 0)
                    EditorGUILayout.LabelField("No conditions on this transition.", EditorStyles.wordWrappedMiniLabel);

                foreach (var condition in transition.ConditionResults)
                    DrawCondition(transition, index, condition);
            }
        }

        private void DrawCondition(StateMachineDebugTransitionStats transition, int transitionIndex, StateMachineDebugConditionResult condition)
        {
            EditorGUILayout.Space(4f);
            string outcome = !condition.WasEvaluated ? "Skipped" : condition.Result ? "Passed" : "Failed";
            EditorGUILayout.LabelField($"{condition.Index + 1}. {condition.Name}  \u00b7  {outcome}", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField($"{condition.ParameterType}  {condition.Mode}", EditorStyles.miniLabel);
            StateMachineDebugValueInspector.DrawText("Actual", condition.WasEvaluated ? condition.ActualValue : "\u2014");
            StateMachineDebugValueInspector.DrawText("Expected", condition.ExpectedValue);
            if (!string.IsNullOrEmpty(condition.Error))
                EditorGUILayout.HelpBox(condition.Error, MessageType.Warning);
            if (condition.CustomCondition == null)
                return;

            var row = (transition, condition.Index);
            bool expanded = EditorGUILayout.Foldout(_expandedConditions.Contains(row), "Custom Condition Fields", true);
            if (expanded)
            {
                _expandedConditions.Add(row);
                using (new EditorGUI.IndentLevelScope())
                    _values.Draw(condition.CustomCondition, $"condition/{transitionIndex}/{condition.Index}");
            }
            else
                _expandedConditions.Remove(row);
        }
#endif

        private static Actor ResolveActor(StateMachineDebugSession session)
        {
            var selectedActor = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Actor>() : null;
            return selectedActor != null ? selectedActor : session.InspectedActor != null
                ? session.InspectedActor : session.CurrentActor;
        }

        private static string FindGraphName(RuntimeStateMachineController controller, TransitionNodeModel model)
        {
            if (controller == null)
                return string.Empty;

            foreach (var graph in controller.GetAllStateMachines())
            {
                if (graph == null)
                    continue;

                if ((model is StateModel state && graph.GetStates().Contains(state)) ||
                    graph.GetEntryNode() == model || graph.GetExitNode() == model ||
                    (model is StateMachineModel child && graph.GetChildStateMachines().Contains(child)))
                    return graph.name;
            }

            return model is StateMachineModel machine ? machine.GetParent()?.name ?? machine.name : string.Empty;
        }
    }
}
