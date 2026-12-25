using System;
#if UNITY_EDITOR && STATE_MACHINE_DEBUG
using System.Collections.Generic;
#endif
using System.Diagnostics;
using UnityEngine;

namespace SAS.StateMachineGraph
{
    public static class StateMachineDebugRuntime
    {
        public static event Action<StateMachineDebugEvent> EventEmitted;

#if UNITY_EDITOR && STATE_MACHINE_DEBUG
        public static bool CaptureValuesInEditor { get; set; }

        public static ITransitionNode FindNode(Actor actor, TransitionNodeModel model)
        {
            if (actor == null || model == null || actor.StateMachineController?.DebugNodes == null)
                return null;

            return actor.StateMachineController.DebugNodes.TryGetValue(model, out var node) ? node : null;
        }

        public static IReadOnlyList<IStateAction> GetActions(State state, ActionExecuteEvent phase)
        {
            var actions = phase switch
            {
                ActionExecuteEvent.OnStateEnter => state?._onEnter,
                ActionExecuteEvent.OnFixedUpdate => state?._onFixedUpdate,
                ActionExecuteEvent.OnUpdate => state?._onUpdate,
                ActionExecuteEvent.OnLateUpdate => state?._onLateUpdate,
                ActionExecuteEvent.OnStateExit => state?._onExit,
                _ => null
            };
            return actions ?? Array.Empty<IStateAction>();
        }
#endif

#if STATE_MACHINE_DEBUG
        internal static bool IsCapturingValues
        {
            get
            {
#if UNITY_EDITOR
                return CaptureValuesInEditor && EventEmitted != null;
#else
                return EventEmitted != null;
#endif
            }
        }
#endif

        internal static void NotifyNodeEnter(Actor actor, RuntimeStateGraph graph, ITransitionNode node)
        {
            if (node == null)
                return;
            Emit(StateMachineDebugEventType.NodeEnter, actor, graph, node, node as State, null, null, null, default, false, false, null);
        }

        [Conditional("STATE_MACHINE_DEBUG")]
        internal static void NotifyNodeExit(Actor actor, RuntimeStateGraph graph, ITransitionNode node)
        {
            if (node == null)
                return;

            Emit(StateMachineDebugEventType.NodeExit, actor, graph, node, node as State, null, null, null, default, false, false, null);
        }

        [Conditional("STATE_MACHINE_DEBUG")]
        internal static void NotifyBeforeAction(Actor actor, RuntimeStateGraph graph, State state, IStateAction stateAction,
            ActionExecuteEvent executeEvent, int actionIndex)
        {
#if STATE_MACHINE_DEBUG
            NotifyAction(StateMachineDebugEventType.BeforeAction, actor, graph, state, stateAction, executeEvent, actionIndex);
#endif
        }

        [Conditional("STATE_MACHINE_DEBUG")]
        internal static void NotifyAfterAction(Actor actor, RuntimeStateGraph graph, State state, IStateAction stateAction,
            ActionExecuteEvent executeEvent, int actionIndex)
        {
#if STATE_MACHINE_DEBUG
            NotifyAction(StateMachineDebugEventType.AfterAction, actor, graph, state, stateAction, executeEvent, actionIndex);
#endif
        }

        [Conditional("STATE_MACHINE_DEBUG")]
        internal static void NotifyBeforeTransitionEvaluation(Actor actor, RuntimeStateGraph graph, ITransitionNode node, TransitionState transitionState)
        {
#if STATE_MACHINE_DEBUG
            if (IsCapturingValues)
                NotifyTransitionEvaluation(StateMachineDebugEventType.BeforeTransitionEvaluation, actor, graph, node, transitionState, null, false, false);
#endif
        }

        [Conditional("STATE_MACHINE_DEBUG")]
        internal static void NotifyAfterTransitionEvaluation(Actor actor, RuntimeStateGraph graph, ITransitionNode node, TransitionState transitionState, ITransitionNode targetNode, bool result)
        {
#if STATE_MACHINE_DEBUG
            if (IsCapturingValues)
                NotifyTransitionEvaluation(StateMachineDebugEventType.AfterTransitionEvaluation, actor, graph, node, transitionState, targetNode, true, result);
#endif
        }

        [Conditional("STATE_MACHINE_DEBUG")]
        internal static void NotifyTransitionTaken(Actor actor, RuntimeStateGraph graph, ITransitionNode node, TransitionState transitionState, ITransitionNode targetNode)
        {
            if (targetNode == null)
                return;

            Emit(StateMachineDebugEventType.TransitionTaken, actor, graph, node, node as State, null, transitionState, targetNode, default, true, true, transitionState?.DebugConditionResults);
        }

#if STATE_MACHINE_DEBUG
        private static void NotifyAction(StateMachineDebugEventType eventType, Actor actor, RuntimeStateGraph graph, State state,
            IStateAction stateAction, ActionExecuteEvent executeEvent, int actionIndex)
        {
            if (stateAction == null || !IsCapturingValues)
                return;

            Emit(eventType, actor, graph, state, state, stateAction, null, null, executeEvent, false, false, null, actionIndex);
        }

        private static void NotifyTransitionEvaluation(StateMachineDebugEventType eventType, Actor actor, RuntimeStateGraph graph, ITransitionNode node, TransitionState transitionState, ITransitionNode targetNode, bool hasTransitionResult, bool transitionResult)
        {
            if (transitionState == null)
                return;

            var eventTargetNode = targetNode ?? transitionState.DebugTargetNode;
            Emit(eventType, actor, graph, node, node as State, null, transitionState, eventTargetNode, default,
                hasTransitionResult, transitionResult, transitionState.DebugConditionResults,
                waitingForExitTime: hasTransitionResult && transitionState.DebugIsWaitingForExitTime);
        }
#endif

        private static void Emit(StateMachineDebugEventType eventType, Actor actor, RuntimeStateGraph graph, ITransitionNode node,
            State state, IStateAction stateAction, TransitionState transitionState, ITransitionNode targetNode,
            ActionExecuteEvent executeEvent, bool hasTransitionResult, bool transitionResult,
            StateMachineDebugConditionResult[] conditionResults
#if STATE_MACHINE_DEBUG
            , int actionIndex = -1, bool waitingForExitTime = false
#endif
            )
        {
            var eventEmitted = EventEmitted;
            if (eventEmitted == null)
                return;

            eventEmitted.Invoke(new StateMachineDebugEvent(eventType, actor, graph, node, state, stateAction, transitionState,
                targetNode, executeEvent, Time.frameCount, Time.realtimeSinceStartup, Time.realtimeSinceStartupAsDouble,
                hasTransitionResult, transitionResult, conditionResults
#if STATE_MACHINE_DEBUG
                , actionIndex, waitingForExitTime
#endif
            ));
        }
    }
}
