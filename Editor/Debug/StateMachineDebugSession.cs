using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SAS.StateMachineGraph.Editor
{
    [InitializeOnLoad]
    internal sealed class StateMachineDebugSession
    {
        private const string BreakpointsPreference = "SAS.StateMachineDebugger.Breakpoints";
        private const string EnabledPreference = "SAS.StateMachineDebugger.Enabled";
#if STATE_MACHINE_DEBUG
        internal const bool HasDetailedCapture = true;
        private static readonly StateMachineDebugTransitionStats[] EmptyTransitionStats =
            Array.Empty<StateMachineDebugTransitionStats>();
#else
        internal const bool HasDetailedCapture = false;
#endif

        internal static StateMachineDebugSession Instance { get; } = new StateMachineDebugSession();

        private readonly Dictionary<StateMachineDebugBreakpoint, bool> _breakpoints =
            new Dictionary<StateMachineDebugBreakpoint, bool>();
#if STATE_MACHINE_DEBUG
        private readonly Dictionary<ITransitionNode, StateMachineDebugNodeStats> _nodeStats = new();
        private readonly Dictionary<(ITransitionNode, TransitionState), StateMachineDebugTransitionStats> _transitionStats = new();
        private readonly Dictionary<ITransitionNode, List<StateMachineDebugTransitionStats>> _transitionStatsByNode = new();
#endif
        private bool _changedNotificationQueued;
        private Actor _stepActor;

        static StateMachineDebugSession()
        {
            Instance.RestoreBreakpoints();
            if (SessionState.GetBool(EnabledPreference, false))
                Instance.Enable();

            EditorApplication.playModeStateChanged += Instance.OnPlayModeStateChanged;
        }

        private StateMachineDebugSession()
        {
            Timeline = new StateMachineDebugTimelineBuffer();
            CurrentActorName = string.Empty;
            CurrentGraphName = string.Empty;
            CurrentNodeKey = string.Empty;
            LastTransitionSourceKey = string.Empty;
            LastTransitionTargetKey = string.Empty;
            PausedNodeKey = string.Empty;
            LastBreakpointHitKey = string.Empty;
            LastBreakpointHitEventType = StateMachineDebugEventType.NodeEnter;
        }

        internal event System.Action Changed;

        internal bool IsEnabled { get; private set; }
        internal StateMachineDebugTimelineBuffer Timeline { get; }
        internal Actor CurrentActor { get; private set; }
        internal Actor InspectedActor { get; set; }
        internal string CurrentActorName { get; private set; }
        internal RuntimeStateGraph CurrentGraph { get; private set; }
        internal string CurrentGraphName { get; private set; }
        internal ITransitionNode CurrentNode { get; private set; }
        internal string CurrentNodeKey { get; private set; }
        internal State CurrentState { get; private set; }
        internal TransitionState LastTransition { get; private set; }
        internal Actor LastTransitionActor { get; private set; }
        internal ITransitionNode LastTransitionSource { get; private set; }
        internal ITransitionNode LastTransitionTarget { get; private set; }
        internal string LastTransitionSourceKey { get; private set; }
        internal string LastTransitionTargetKey { get; private set; }
        internal int LastTransitionFrame { get; private set; }
        internal float LastTransitionTime { get; private set; }
        internal ITransitionNode PausedNode { get; private set; }
        internal Actor PausedActor { get; private set; }
        internal bool PausedAfterStateStep { get; private set; }
        internal StateMachineDebugEventType PausedEventType { get; private set; }
        internal int PausedFrame { get; private set; }
        internal int PauseVersion { get; private set; }
        internal Actor StepActor => _stepActor;
        internal string PausedNodeKey { get; private set; }
        internal string LastBreakpointHitKey { get; private set; }
        internal StateMachineDebugEventType LastBreakpointHitEventType { get; private set; }
        internal int LastBreakpointHitFrame { get; private set; }
        internal IEnumerable<StateMachineDebugBreakpoint> Breakpoints => _breakpoints.Keys;
        internal int BreakpointCount => _breakpoints.Count;

        internal void Enable()
        {
            if (IsEnabled)
                return;

            StateMachineDebugRuntime.EventEmitted += OnDebugEvent;
#if STATE_MACHINE_DEBUG
            StateMachineDebugRuntime.CaptureValuesInEditor = true;
#endif
            EditorApplication.pauseStateChanged += OnEditorPauseStateChanged;
            IsEnabled = true;
            SessionState.SetBool(EnabledPreference, true);
            NotifyChanged();
        }

        internal void Disable()
        {
            if (!IsEnabled)
                return;

            StateMachineDebugRuntime.EventEmitted -= OnDebugEvent;
#if STATE_MACHINE_DEBUG
            StateMachineDebugRuntime.CaptureValuesInEditor = false;
#endif
            EditorApplication.pauseStateChanged -= OnEditorPauseStateChanged;
            IsEnabled = false;
            _stepActor = null;
            ClearPauseState();
            SessionState.SetBool(EnabledPreference, false);
            NotifyChanged();
        }

        internal void Pause()
        {
            if (!EditorApplication.isPlaying)
                return;

            _stepActor = null;
            EditorApplication.isPaused = true;
            NotifyChanged();
        }

        internal void Resume()
        {
            if (!EditorApplication.isPlaying)
                return;

            _stepActor = null;
            ClearPauseState();
            EditorApplication.isPaused = false;
            NotifyChanged();
        }

        internal void StepFrame()
        {
            if (!EditorApplication.isPlaying)
                return;

            _stepActor = null;
            ClearPauseState();
            if (!EditorApplication.isPaused)
                EditorApplication.isPaused = true;

            EditorApplication.Step();
            NotifyChanged();
        }

        internal bool StepToNextState(Actor actor)
        {
            if (!IsEnabled || !EditorApplication.isPlaying || !EditorApplication.isPaused || actor == null)
                return false;

            ClearPauseState();
            _stepActor = actor;
            EditorApplication.isPaused = false;
            NotifyChanged();
            return true;
        }

        internal void Clear(bool resetPause = true)
        {
            Timeline.Clear();
#if STATE_MACHINE_DEBUG
            _nodeStats.Clear();
            _transitionStats.Clear();
            _transitionStatsByNode.Clear();
#endif
            CurrentActor = null;
            CurrentActorName = string.Empty;
            CurrentGraph = null;
            CurrentGraphName = string.Empty;
            CurrentNode = null;
            CurrentNodeKey = string.Empty;
            CurrentState = null;
            LastTransition = null;
            LastTransitionActor = null;
            LastTransitionSource = null;
            LastTransitionTarget = null;
            LastTransitionSourceKey = string.Empty;
            LastTransitionTargetKey = string.Empty;
            LastTransitionFrame = 0;
            LastTransitionTime = 0f;
            if (resetPause || PausedNode == null)
            {
                ClearPauseState();
                LastBreakpointHitKey = string.Empty;
                LastBreakpointHitEventType = StateMachineDebugEventType.NodeEnter;
                LastBreakpointHitFrame = 0;
            }
            NotifyChanged();
        }

        internal void AddBreakpoint(string nodeKey)
        {
            AddBreakpoint(nodeKey, StateMachineDebugEventType.NodeEnter);
        }

        internal void AddBreakpoint(string nodeKey, StateMachineDebugEventType eventType)
        {
            if (string.IsNullOrEmpty(nodeKey))
                return;

            if (!IsBreakpointEvent(eventType))
                return;

            if (_breakpoints.TryAdd(new StateMachineDebugBreakpoint(nodeKey, eventType), true))
            {
                Enable();
                SaveBreakpoints();
            }
        }

        internal void RemoveBreakpoint(string nodeKey)
        {
            if (string.IsNullOrEmpty(nodeKey))
                return;

            var removed = _breakpoints.Remove(new StateMachineDebugBreakpoint(nodeKey, StateMachineDebugEventType.NodeEnter));
            removed |= _breakpoints.Remove(new StateMachineDebugBreakpoint(nodeKey, StateMachineDebugEventType.NodeExit));
            if (removed)
                SaveBreakpoints();
        }

        internal void RemoveBreakpoint(string nodeKey, StateMachineDebugEventType eventType)
        {
            if (string.IsNullOrEmpty(nodeKey))
                return;

            if (!IsBreakpointEvent(eventType))
                return;

            if (_breakpoints.Remove(new StateMachineDebugBreakpoint(nodeKey, eventType)))
                SaveBreakpoints();
        }

        internal void ToggleBreakpoint(string nodeKey)
        {
            ToggleBreakpoint(nodeKey, StateMachineDebugEventType.NodeEnter);
        }

        internal void ToggleBreakpoint(string nodeKey, StateMachineDebugEventType eventType)
        {
            if (string.IsNullOrEmpty(nodeKey))
                return;

            if (!IsBreakpointEvent(eventType))
                return;

            if (HasBreakpoint(nodeKey, eventType))
                RemoveBreakpoint(nodeKey, eventType);
            else
                AddBreakpoint(nodeKey, eventType);
        }

        internal bool HasBreakpoint(string nodeKey)
        {
            return HasBreakpoint(nodeKey, StateMachineDebugEventType.NodeEnter) ||
                   HasBreakpoint(nodeKey, StateMachineDebugEventType.NodeExit);
        }

        internal bool HasBreakpoint(string nodeKey, StateMachineDebugEventType eventType)
        {
            return !string.IsNullOrEmpty(nodeKey) &&
                   IsBreakpointEvent(eventType) &&
                   _breakpoints.ContainsKey(new StateMachineDebugBreakpoint(nodeKey, eventType));
        }

        internal bool IsBreakpointEnabled(string nodeKey, StateMachineDebugEventType eventType) =>
            IsBreakpointEnabled(new StateMachineDebugBreakpoint(nodeKey, eventType));

        internal bool IsBreakpointEnabled(StateMachineDebugBreakpoint breakpoint) =>
            _breakpoints.TryGetValue(breakpoint, out bool enabled) && enabled;

        internal void SetBreakpointEnabled(StateMachineDebugBreakpoint breakpoint, bool enabled)
        {
            if (!_breakpoints.TryGetValue(breakpoint, out bool previous) || previous == enabled)
                return;

            _breakpoints[breakpoint] = enabled;
            SaveBreakpoints();
        }

        internal void ClearBreakpoints()
        {
            if (_breakpoints.Count == 0)
                return;

            _breakpoints.Clear();
            SaveBreakpoints();
        }

        [Serializable]
        private sealed class SavedBreakpoints
        {
            public SavedBreakpoint[] entries;
        }

        [Serializable]
        private struct SavedBreakpoint
        {
            public string nodeKey;
            public StateMachineDebugEventType eventType;
            public bool enabled;
        }

        private void SaveBreakpoints()
        {
            var saved = new SavedBreakpoints { entries = new SavedBreakpoint[_breakpoints.Count] };
            int index = 0;
            foreach (var pair in _breakpoints)
            {
                saved.entries[index++] = new SavedBreakpoint
                {
                    nodeKey = pair.Key.NodeKey,
                    eventType = pair.Key.EventType,
                    enabled = pair.Value
                };
            }
            SessionState.SetString(BreakpointsPreference, JsonUtility.ToJson(saved));
            NotifyChanged();
        }

        private void RestoreBreakpoints()
        {
            string json = SessionState.GetString(BreakpointsPreference, string.Empty);
            if (string.IsNullOrEmpty(json))
                return;

            var saved = JsonUtility.FromJson<SavedBreakpoints>(json);
            if (saved?.entries == null)
                return;

            foreach (var entry in saved.entries)
            {
                if (!string.IsNullOrEmpty(entry.nodeKey) && IsBreakpointEvent(entry.eventType))
                    _breakpoints[new StateMachineDebugBreakpoint(entry.nodeKey, entry.eventType)] = entry.enabled;
            }
        }

#if STATE_MACHINE_DEBUG
        internal bool TryGetNodeStats(ITransitionNode node, out StateMachineDebugNodeStats stats)
        {
            if (node == null)
            {
                stats = null;
                return false;
            }

            return _nodeStats.TryGetValue(node, out stats);
        }

        internal bool TryGetActionStats(State state, int actionIndex, ActionExecuteEvent executeEvent, out StateMachineDebugActionStats stats)
        {
            stats = null;
            return TryGetNodeStats(state, out var nodeStats) &&
                   nodeStats.TryGetActionStats(actionIndex, executeEvent, out stats);
        }

        internal IReadOnlyList<StateMachineDebugTransitionStats> GetTransitionStats(ITransitionNode node)
        {
            if (node == null || !_transitionStatsByNode.TryGetValue(node, out var stats))
            {
                return EmptyTransitionStats;
            }

            return stats;
        }
#endif

        private void OnDebugEvent(StateMachineDebugEvent debugEvent)
        {
            UpdateCurrentState(debugEvent);
#if STATE_MACHINE_DEBUG
            UpdateStats(debugEvent);
#endif
            Timeline.Add(CreateTimelineEntry(debugEvent));
            TryHandleBreakpoint(debugEvent);
            NotifyChanged();
        }

        private void UpdateCurrentState(StateMachineDebugEvent debugEvent)
        {
            CurrentActor = debugEvent.Actor;
            CurrentActorName = StateMachineDebugNodeKey.GetActorName(debugEvent.Actor);
            CurrentGraph = debugEvent.Graph;
            CurrentGraphName = debugEvent.Graph?.Name ?? string.Empty;
            CurrentNode = debugEvent.Node;
            CurrentNodeKey = StateMachineDebugNodeKey.Create(CurrentActorName, CurrentGraphName, StateMachineDebugNodeKey.GetNodeName(CurrentNode));
            CurrentState = debugEvent.State ?? debugEvent.Node?.ActiveState;

            if (debugEvent.EventType == StateMachineDebugEventType.TransitionTaken)
            {
                LastTransition = debugEvent.TransitionState;
                LastTransitionActor = debugEvent.Actor;
                LastTransitionSource = debugEvent.Node;
                LastTransitionTarget = debugEvent.TargetNode;
                LastTransitionSourceKey = CurrentNodeKey;
                LastTransitionTargetKey = StateMachineDebugNodeKey.Create(
                    CurrentActorName,
                    CurrentGraphName,
                    StateMachineDebugNodeKey.GetNodeName(debugEvent.TargetNode));
                LastTransitionFrame = debugEvent.FrameCount;
                LastTransitionTime = debugEvent.Realtime;
            }
        }

#if STATE_MACHINE_DEBUG
        private void UpdateStats(StateMachineDebugEvent debugEvent)
        {
            if (debugEvent.Node == null)
                return;

            if (debugEvent.EventType == StateMachineDebugEventType.NodeEnter)
            {
                GetOrCreateNodeStats(debugEvent.Node).RecordEnter(debugEvent.FrameCount, debugEvent.Realtime);
                return;
            }

            if (debugEvent.EventType == StateMachineDebugEventType.AfterTransitionEvaluation)
            {
                RecordTransitionEvaluation(debugEvent);
                return;
            }

            if (!IsActionEvent(debugEvent.EventType) || debugEvent.State == null ||
                debugEvent.StateAction == null || debugEvent.ActionIndex < 0)
                return;

            var actionStats = GetOrCreateNodeStats(debugEvent.State)
                .GetOrCreateActionStats(debugEvent.ActionIndex, debugEvent.ActionExecuteEvent);
            if (debugEvent.EventType == StateMachineDebugEventType.BeforeAction)
                actionStats.RecordBeforeExecute();
            else
                actionStats.RecordAfterExecute(debugEvent.FrameCount, debugEvent.Realtime);
        }

        private void RecordTransitionEvaluation(StateMachineDebugEvent debugEvent)
        {
            if (debugEvent.TransitionState == null)
                return;

            var transitionKey = (debugEvent.Node, debugEvent.TransitionState);
            if (!_transitionStats.TryGetValue(transitionKey, out var stats))
            {
                stats = new StateMachineDebugTransitionStats();
                _transitionStats.Add(transitionKey, stats);

                if (!_transitionStatsByNode.TryGetValue(debugEvent.Node, out var nodeTransitions))
                {
                    nodeTransitions = new List<StateMachineDebugTransitionStats>();
                    _transitionStatsByNode.Add(debugEvent.Node, nodeTransitions);
                }

                nodeTransitions.Add(stats);
            }

            var targetName = StateMachineDebugNodeKey.GetNodeName(debugEvent.TargetNode);
            stats.RecordEvaluation(
                targetName,
                debugEvent.FrameCount,
                debugEvent.Realtime,
                debugEvent.HasTransitionResult,
                debugEvent.TransitionResult,
                debugEvent.IsWaitingForExitTime,
                debugEvent.ConditionResults);
        }

        private StateMachineDebugNodeStats GetOrCreateNodeStats(ITransitionNode node)
        {
            if (!_nodeStats.TryGetValue(node, out var stats))
            {
                stats = new StateMachineDebugNodeStats();
                _nodeStats.Add(node, stats);
            }

            return stats;
        }
#endif

        private void TryHandleBreakpoint(StateMachineDebugEvent debugEvent)
        {
            if (!EditorApplication.isPlaying || PausedNode != null)
                return;

            bool hit = IsBreakpointEnabled(CurrentNodeKey, debugEvent.EventType);
            bool stepped = _stepActor != null && debugEvent.Actor == _stepActor &&
                           debugEvent.EventType == StateMachineDebugEventType.NodeEnter && debugEvent.State != null;
            if (!hit && !stepped)
                return;

            _stepActor = null;
            PausedActor = debugEvent.Actor;
            PausedNode = CurrentNode;
            PausedNodeKey = CurrentNodeKey;
            PausedAfterStateStep = stepped && !hit;
            PausedEventType = debugEvent.EventType;
            PausedFrame = debugEvent.FrameCount;
            PauseVersion++;
            if (hit)
            {
                LastBreakpointHitKey = CurrentNodeKey;
                LastBreakpointHitEventType = debugEvent.EventType;
                LastBreakpointHitFrame = debugEvent.FrameCount;
            }
            EditorApplication.isPaused = true;
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.ExitingPlayMode)
            {
                _stepActor = null;
                Clear();
            }
        }

        private void OnEditorPauseStateChanged(PauseState pauseState)
        {
            if (pauseState == PauseState.Unpaused)
            {
                if (ClearPauseState())
                    NotifyChanged();
            }
            else if (PausedNode == null && _stepActor != null)
            {
                _stepActor = null;
                NotifyChanged();
            }
        }

        private bool ClearPauseState()
        {
            if (PausedNode == null && string.IsNullOrEmpty(PausedNodeKey))
                return false;

            PausedNode = null;
            PausedNodeKey = string.Empty;
            PausedActor = null;
            PausedAfterStateStep = false;
            return true;
        }

        private StateMachineDebugTimelineEntry CreateTimelineEntry(StateMachineDebugEvent debugEvent)
        {
            var hasExecuteEvent = IsActionEvent(debugEvent.EventType);
            return new StateMachineDebugTimelineEntry(
                debugEvent.FrameCount,
                debugEvent.Realtime,
                debugEvent.EventType,
                CurrentActorName,
                CurrentGraphName,
                StateMachineDebugNodeKey.GetNodeName(debugEvent.Node),
                GetStateName(debugEvent.State ?? debugEvent.Node?.ActiveState),
                GetActionTypeName(debugEvent.StateAction),
                StateMachineDebugNodeKey.GetNodeName(debugEvent.TargetNode),
                hasExecuteEvent,
                hasExecuteEvent ? debugEvent.ActionExecuteEvent : default);
        }

        private static bool IsActionEvent(StateMachineDebugEventType eventType)
        {
            return eventType == StateMachineDebugEventType.BeforeAction ||
                   eventType == StateMachineDebugEventType.AfterAction;
        }

        private static bool IsBreakpointEvent(StateMachineDebugEventType eventType)
        {
            return eventType == StateMachineDebugEventType.NodeEnter ||
                   eventType == StateMachineDebugEventType.NodeExit;
        }

        private static string GetStateName(State state)
        {
            return state != null ? state.Name : string.Empty;
        }

        private static string GetActionTypeName(IStateAction action)
        {
            return action != null ? action.GetType().Name : string.Empty;
        }

        private void NotifyChanged()
        {
            if (_changedNotificationQueued)
                return;

            _changedNotificationQueued = true;
            EditorApplication.delayCall += NotifyChangedDelayed;
        }

        private void NotifyChangedDelayed()
        {
            _changedNotificationQueued = false;
            Changed?.Invoke();
        }
    }

    internal struct StateMachineDebugBreakpoint : IEquatable<StateMachineDebugBreakpoint>
    {
        internal StateMachineDebugBreakpoint(string nodeKey, StateMachineDebugEventType eventType)
        {
            NodeKey = nodeKey;
            EventType = eventType;
        }

        internal string NodeKey { get; }
        internal StateMachineDebugEventType EventType { get; }

        public bool Equals(StateMachineDebugBreakpoint other)
        {
            return string.Equals(NodeKey, other.NodeKey, StringComparison.Ordinal) &&
                   EventType == other.EventType;
        }

        public override bool Equals(object obj)
        {
            return obj is StateMachineDebugBreakpoint breakpoint && Equals(breakpoint);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((NodeKey != null ? NodeKey.GetHashCode() : 0) * 397) ^ (int)EventType;
            }
        }

        public override string ToString()
        {
            return $"{NodeKey} ({GetEventLabel(EventType)})";
        }

        internal static string GetEventLabel(StateMachineDebugEventType eventType)
        {
            switch (eventType)
            {
                case StateMachineDebugEventType.NodeEnter:
                    return "State Enter";
                case StateMachineDebugEventType.NodeExit:
                    return "State Exit";
                default:
                    return eventType.ToString();
            }
        }
    }
}
