using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SAS.StateMachineGraph.Editor
{
    internal partial class StateMachineEditorWindow
    {
        private const float SidebarTabsHeight = 22f;
        private static readonly string[] SidebarTabs = { "Parameters", "Breakpoints" };

        [SerializeField] private Actor _debugActor;
        [SerializeField] private bool _showDebugger;
        [SerializeField] private bool _followActiveState = true;
        private Vector2 _debugViewOffset;
        private Vector2 _breakpointScroll;
        private UnityEngine.Object _debugLocatedNode;
        private string _breakpointSearch = string.Empty;
        private int _observedPauseVersion;

        private void SetDebuggerActor(Actor actor)
        {
            _debugActor = actor;
            StateMachineDebugSession.Instance.InspectedActor = actor;
        }

        private void OnDebugSessionChanged()
        {
            var session = StateMachineDebugSession.Instance;
            if (session.PauseVersion != _observedPauseVersion)
            {
                _observedPauseVersion = session.PauseVersion;
                if (session.PausedNode != null)
                    _showDebugger = true;
            }
            Repaint();
        }

        private void DrawDebugToolBar(Rect rect)
        {
            var session = StateMachineDebugSession.Instance;
            float buttonWidth = Mathf.Min(rect.width, 123f);
            var panelButton = new Rect(rect.xMax - buttonWidth, rect.y, buttonWidth, rect.height);
            bool selected = GUI.Toggle(panelButton, _showDebugger,
                new GUIContent(rect.width < 98f ? "Debug" : $"Breakpoints ({session.BreakpointCount})",
                    "Switch the sidebar to breakpoints and stepping"), EditorStyles.toolbarButton);
            SelectDebuggerTab(selected);

            if (rect.width >= 195f)
            {
                var pauseButton = new Rect(panelButton.x - 70f, rect.y, 70f, rect.height);
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                    DrawPauseButton(pauseButton, session);
            }
        }

        private static void DrawPauseButton(Rect rect, StateMachineDebugSession session)
        {
            if (!GUI.Button(rect, EditorApplication.isPaused ? "Resume" : "Pause", EditorStyles.toolbarButton))
                return;

            if (EditorApplication.isPaused)
                session.Resume();
            else
                session.Pause();
        }

        private static Rect GetSidebarRect(Vector2 windowSize)
        {
            float width = Mathf.Min(Mathf.Max(200f, windowSize.x / 5f), Mathf.Max(0f, windowSize.x - 100f));
            return new Rect(0f, ToolbarHeight, width, Mathf.Max(0f, windowSize.y - ToolbarHeight));
        }

        private void SelectDebuggerTab(bool showDebugger)
        {
            if (_showDebugger == showDebugger)
                return;

            _showDebugger = showDebugger;
            GUI.FocusControl(null);
            Repaint();
            GUIUtility.ExitGUI();
        }

        private void DrawSidebar(Rect sidebar)
        {
            if (sidebar.width < 24f || sidebar.height <= SidebarTabsHeight)
                return;

            var background = EditorGUIUtility.isProSkin
                ? new Color(0.135f, 0.165f, 0.205f)
                : new Color(0.91f, 0.94f, 0.97f);
            var edge = EditorGUIUtility.isProSkin
                ? new Color(0.30f, 0.37f, 0.45f)
                : new Color(0.62f, 0.68f, 0.75f);
            EditorGUI.DrawRect(sidebar, background);
            EditorGUI.DrawRect(new Rect(sidebar.xMax - 1f, sidebar.y, 1f, sidebar.height), edge);

            var tabs = new Rect(sidebar.x + 3f, sidebar.y + 2f, sidebar.width - 6f, SidebarTabsHeight - 3f);
            int tab = GUI.Toolbar(tabs, _showDebugger ? 1 : 0, SidebarTabs, EditorStyles.toolbarButton);
            SelectDebuggerTab(tab == 1);

            var body = new Rect(sidebar.x, sidebar.y + SidebarTabsHeight, sidebar.width - 1f,
                sidebar.height - SidebarTabsHeight);
            GUI.BeginGroup(body);
            try
            {
                var area = new Rect(0f, 0f, body.width, body.height);
                if (_showDebugger)
                    DrawDebuggerSidebar(area);
                else
                    DrawParameterSidebar(area);
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        private void DrawDebuggerSidebar(Rect area)
        {
            var session = StateMachineDebugSession.Instance;

            var content = new Rect(6f, 4f, Mathf.Max(0f, area.width - 12f), Mathf.Max(0f, area.height - 8f));
            using (new GUILayout.AreaScope(content))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool capture = GUILayout.Toggle(session.IsEnabled, "Capture", EditorStyles.miniButton);
                    if (capture != session.IsEnabled)
                    {
                        if (capture)
                            session.Enable();
                        else
                            session.Disable();
                        GUIUtility.ExitGUI();
                    }

                    _followActiveState = GUILayout.Toggle(_followActiveState,
                        new GUIContent("Follow", "Follow the active state's subgraph while playing"), EditorStyles.miniButton);
                }

                DrawDebuggerStatus(session);
#if !STATE_MACHINE_DEBUG
                EditorGUILayout.LabelField("Define STATE_MACHINE_DEBUG for Exit breakpoints and runtime values.",
                    EditorStyles.wordWrappedMiniLabel);
#endif
                DrawStepControls(session, content.width);
                EditorGUILayout.Space(4);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _breakpointSearch = EditorGUILayout.TextField(_breakpointSearch, EditorStyles.toolbarSearchField);
                    using (new EditorGUI.DisabledScope(session.BreakpointCount == 0))
                    {
                        if (GUILayout.Button("Clear All", EditorStyles.miniButton, GUILayout.Width(62f)) &&
                            EditorUtility.DisplayDialog("Clear Breakpoints", "Remove all saved state machine breakpoints?", "Clear", "Cancel"))
                        {
                            session.ClearBreakpoints();
                            GUIUtility.ExitGUI();
                        }
                    }
                }

                using (var scroll = new EditorGUILayout.ScrollViewScope(_breakpointScroll))
                {
                    _breakpointScroll = scroll.scrollPosition;
                    DrawBreakpointList(session);
                }
            }
        }

        private void DrawDebuggerStatus(StateMachineDebugSession session)
        {
            if (!session.IsEnabled)
                EditorGUILayout.HelpBox("Capture is off. Breakpoints are saved but will not pause play.", MessageType.Info);
            else if (session.PausedNode != null)
            {
                string reason = session.PausedAfterStateStep ? "Next state" :
                    StateMachineDebugBreakpoint.GetEventLabel(session.PausedEventType);
                string actorName = StateMachineDebugNodeKey.GetActorName(session.PausedActor);
                EditorGUILayout.LabelField($"{reason} \u00b7 Frame {session.PausedFrame}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"{actorName} / {session.PausedNode.Graph?.Name} / {session.PausedNode.Name}",
                    EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button("Show Paused Node", EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    ShowPausedNode(session);
            }
            else if (session.StepActor != null)
                EditorGUILayout.LabelField($"Waiting for {session.StepActor.name} to enter its next state", EditorStyles.wordWrappedMiniLabel);
            else
            {
                var actor = Actor;
                string status = actor != null && !string.IsNullOrEmpty(actor.CurrentStateName)
                    ? $"{actor.name} \u00b7 {actor.CurrentStateName}"
                    : actor != null ? actor.name : "Select an Actor to debug its states";
                EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawStepControls(StateMachineDebugSession session, float width)
        {
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (width < 182f)
                    DrawResumeControl(session);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (width >= 182f)
                        DrawResumeControl(session);

                    using (new EditorGUI.DisabledScope(!EditorApplication.isPaused))
                    {
                        if (GUILayout.Button("Step Frame", EditorStyles.miniButton))
                            session.StepFrame();

                        var actor = session.PausedActor != null ? session.PausedActor : Actor;
                        using (new EditorGUI.DisabledScope(!session.IsEnabled || actor == null))
                        {
                            if (GUILayout.Button(new GUIContent("Next State", "Resume until the selected Actor enters another state"),
                                    EditorStyles.miniButton))
                                session.StepToNextState(actor);
                        }
                    }
                }
            }
        }

        private static void DrawResumeControl(StateMachineDebugSession session)
        {
            if (!GUILayout.Button(EditorApplication.isPaused ? "Resume" : "Pause", EditorStyles.miniButton))
                return;

            if (EditorApplication.isPaused)
                session.Resume();
            else
                session.Pause();
        }

        private void DrawBreakpointList(StateMachineDebugSession session)
        {
            var rows = session.Breakpoints
                .Where(breakpoint => string.IsNullOrWhiteSpace(_breakpointSearch) ||
                                     breakpoint.ToString().IndexOf(_breakpointSearch, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(breakpoint => breakpoint.NodeKey)
                .ThenBy(breakpoint => breakpoint.EventType)
                .ToArray();
            if (rows.Length == 0)
            {
                EditorGUILayout.LabelField(session.BreakpointCount == 0
                    ? "Right-click a state to add a breakpoint."
                    : "No matching breakpoints.", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            foreach (var breakpoint in rows)
            {
                string label = breakpoint.ToString();
                string[] path = breakpoint.NodeKey.Split(new[] { '/' }, 3);
                string node = path.Length == 3 ? path[2] : breakpoint.NodeKey;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool enabled = session.IsBreakpointEnabled(breakpoint);
                        bool newEnabled = GUILayout.Toggle(enabled, new GUIContent("", "Enable this breakpoint"), GUILayout.Width(18f));
                        if (newEnabled != enabled)
                            session.SetBreakpointEnabled(breakpoint, newEnabled);

                        GUILayout.Label(new GUIContent(node, label), EditorStyles.miniBoldLabel,
                            GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
                        if (GUILayout.Button(new GUIContent("\u00d7", "Remove this breakpoint"), EditorStyles.miniButton, GUILayout.Width(20f)))
                        {
                            session.RemoveBreakpoint(breakpoint.NodeKey, breakpoint.EventType);
                            GUIUtility.ExitGUI();
                        }
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(StateMachineDebugBreakpoint.GetEventLabel(breakpoint.EventType), EditorStyles.miniLabel,
                            GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
                        using (new EditorGUI.DisabledScope(!TryResolveBreakpoint(breakpoint, out var machine, out var nodeName)))
                        {
                            if (GUILayout.Button("Locate", EditorStyles.miniButton, GUILayout.Width(47f)))
                                LocateDebugNode(machine, nodeName);
                        }
                    }

                    if (path.Length == 3)
                        EditorGUILayout.LabelField($"{path[0]} / {path[1]}", EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        private bool TryResolveBreakpoint(StateMachineDebugBreakpoint breakpoint, out StateMachineModel machine, out string nodeName)
        {
            machine = null;
            nodeName = null;
            if (_runtimeStateMachineController == null)
                return false;

            string[] parts = breakpoint.NodeKey.Split(new[] { '/' }, 3);
            if (parts.Length != 3 || (Actor != null && Actor.name != parts[0]))
                return false;

            machine = _runtimeStateMachineController.GetStateMachineModel(parts[1]);
            nodeName = parts[2];
            if (machine == null)
                return false;

            string name = nodeName;
            return machine.GetStates().Any(state => state != null && state.name == name) ||
                   machine.GetChildStateMachines().Any(child => child != null && child.name == name) ||
                   _runtimeStateMachineController.GetAssetBackedEntryNode(machine)?.name == name ||
                   _runtimeStateMachineController.GetAssetBackedExitNode(machine)?.name == name;
        }

        private void ShowPausedNode(StateMachineDebugSession session)
        {
            var actor = session.PausedActor;
            var paused = session.PausedNode;
            if (paused == null)
                return;

            var controller = actor != null ? actor.runtimeStateMachineController.ResolveAssetBackedController() : _runtimeStateMachineController;
            if (controller == null)
                return;

            if (controller != _runtimeStateMachineController)
            {
                _runtimeStateMachineController = controller;
                SelectedStateMachineOverrideController = null;
                Initialize(false);
            }
            if (actor != null)
                SetDebuggerActor(actor);

            var machine = controller.GetStateMachineModel(paused.Graph?.Name);
            LocateDebugNode(machine, paused.Name);
        }

        private void LocateDebugNode(StateMachineModel machine, string nodeName)
        {
            if (machine == null || !TryShowStateMachine(machine))
                return;

            var node = _nodes.FirstOrDefault(candidate => candidate is not ParentStateMachineNode &&
                                                          candidate.TargetObject != null && candidate.TargetObject.name == nodeName);
            if (node == null)
                return;

            _followActiveState = false;
            _debugLocatedNode = node.TargetObject;
            float canvasCenter = (GetSidebarRect(position.size).width + position.width) * 0.5f;
            _debugViewOffset = new Vector2(canvasCenter / Zoom, position.height * 0.55f / Zoom) - node.rect.ToRect().center;
            Selection.activeObject = node.TargetObject;
            Repaint();
        }
    }
}
