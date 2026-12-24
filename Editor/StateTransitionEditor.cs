using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SAS.StateMachineGraph.Editor
{
    public class StateTransitionEditor
    {
        private readonly Dictionary<(BaseNode Start, BaseNode End), List<Connection>> _transitions =
            new Dictionary<(BaseNode Start, BaseNode End), List<Connection>>();
        private Port _endPort;
        private Port _startPort;

        public TransitionNodeModel SourceNodeModel { get; private set; }
        public TransitionNodeModel TargetNodeModel { get; private set; }
        RuntimeStateMachineController _runtimeStateMachineController;
        public StateTransitionEditor(RuntimeStateMachineController runtimeStateMachineController)
        {
            _runtimeStateMachineController = runtimeStateMachineController;
        }

        public void DrawConnections()
        {
            foreach (var pair in _transitions)
            {
                var (start, end) = pair.Key;
                bool hasReciprocal = start != end && _transitions.ContainsKey((end, start));
                pair.Value[0].Draw(hasReciprocal, pair.Value.Count > 1);
            }
        }

        public void DrawDebugOverlays(Actor actor, string graphName)
        {
            foreach (var routes in _transitions.Values)
                routes[0].DrawDebugOverlay(actor, graphName);
        }

        public void ProcessConnectionEvents(Event e, bool isReadOnlyMode)
        {
            foreach (var routes in _transitions.Values)
            {
                routes[0].ProcessMouseEvent(e, isReadOnlyMode, routes);
                if (e.type == EventType.Used)
                    break;
            }
        }

        public void DrawConnectionLine(Event e)
        {
            if (_endPort != null && _startPort == null)
            {
                EditorUtilities.DrawArrowLine(_endPort.rect.center, e.mousePosition);
                GUI.changed = true;
            }

            if (_startPort != null && _endPort == null)
            {
                EditorUtilities.DrawArrowLine(_startPort.rect.center, e.mousePosition);
                GUI.changed = true;
            }
        }

        public void Start(BaseNode node, TransitionNodeModel sourceNodeModel)
        {
            if (!_runtimeStateMachineController.IsAssetBacked())
                return;

            ClearConnectionSelection();
            _startPort = node.startPort;
            SourceNodeModel = sourceNodeModel;
        }

        public void Make(BaseNode node, TransitionNodeModel targetNodeModel)
        {
            if (!_runtimeStateMachineController.IsAssetBacked())
                return;

            TargetNodeModel = targetNodeModel;
            if (_startPort != null)
            {
                _endPort = node.endPort;
                AddTransition();
            }

            ClearConnectionSelection();
        }

        public void Add(BaseNode sourceNode, BaseNode targetNode, TransitionNodeModel sourceNodeModel, TransitionNodeModel targetNodeModel)
        {
            if (sourceNode == null || targetNode == null)
                return;

            var endpoints = (sourceNode, targetNode);
            if (!_transitions.TryGetValue(endpoints, out var routes))
            {
                routes = new List<Connection>();
                _transitions.Add(endpoints, routes);
            }

            if (!routes.Exists(route => route.SourceNodeModel == sourceNodeModel && route.TargetNodeModel == targetNodeModel))
                routes.Add(new Connection(sourceNode, targetNode, sourceNodeModel, targetNodeModel, RemoveTransition));
        }

        private void AddTransition()
        {
            if (!SourceNodeModel.TryAddStateTransition(_runtimeStateMachineController, TargetNodeModel))
                return;

            Add(_startPort.node, _endPort.node, SourceNodeModel, TargetNodeModel);
        }

        private void RemoveTransition(Connection connection)
        {
            if (!_runtimeStateMachineController.IsAssetBacked())
                return;

            connection.SourceNodeModel.ClearConnection(connection.TargetNodeModel);
            var endpoints = (connection.StartNode, connection.EndNode);
            if (_transitions.TryGetValue(endpoints, out var routes))
            {
                routes.Remove(connection);
                if (routes.Count == 0)
                    _transitions.Remove(endpoints);
            }
        }

        public void ClearNodeConnection(BaseNode node)
        {
            var connectionsToRemove = new List<(BaseNode Start, BaseNode End)>();
            foreach (var endpoints in _transitions.Keys)
            {
                if (endpoints.Start == node || endpoints.End == node)
                    connectionsToRemove.Add(endpoints);
            }

            foreach (var endpoints in connectionsToRemove)
                _transitions.Remove(endpoints);
        }

        public void ClearConnectionSelection()
        {
            _endPort = null;
            _startPort = null;
            SourceNodeModel = null;
            TargetNodeModel = null;
        }

        public void Clear()
        {
            _transitions.Clear();
            ClearConnectionSelection();
        }
    }
}
