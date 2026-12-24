using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SAS.StateMachineGraph.Editor
{
    public class Connection
    {
        private const float ReciprocalConnectionOffset = 8f;

        public BaseNode StartNode { get; }
        public BaseNode EndNode { get; }

        public TransitionNodeModel SourceNodeModel { get; }
        public TransitionNodeModel TargetNodeModel { get; }

        private Vector2 _startPos;
        private Vector2 _endPos;
        private bool _hasLine;
        private bool _isInverted;
        private Vector3[] _linePoints;

        private Action<Connection> _removeConnection;

        public Connection(BaseNode start, BaseNode end, TransitionNodeModel sourceNodeModel, TransitionNodeModel targetNodeModel, Action<Connection> removeConnection)
        {
            StartNode = start;
            EndNode = end;
            SourceNodeModel = sourceNodeModel;
            TargetNodeModel = targetNodeModel;
            _removeConnection = removeConnection;
        }

        internal void Draw(bool hasReciprocal, bool hasMultipleRoutes)
        {
            _hasLine = false;
            _isInverted = false;
            _linePoints = null;
            if (StartNode == null || EndNode == null)
                return;

            if (IsSelfConnection())
            {
                DrawSelfConnection();
                return;
            }

            var sourceRect = StartNode.rect.ToRect();
            var targetRect = EndNode.rect.ToRect();
            var sourceCenter = sourceRect.center;
            var targetCenter = targetRect.center;
            var direction = targetCenter - sourceCenter;
            if (direction.sqrMagnitude <= Mathf.Epsilon)
                direction = Vector2.right;

            direction.Normalize();
            var offset = hasReciprocal ? new Vector2(-direction.y, direction.x) * ReciprocalConnectionOffset : Vector2.zero;

            var sourceOrigin = sourceCenter + offset;
            var targetOrigin = targetCenter + offset;
            _startPos = GetRectEdgePoint(sourceRect, sourceOrigin, direction);
            _endPos = GetRectEdgePoint(targetRect, targetOrigin, -direction);
            _linePoints = new[] { ToVector3(_startPos), ToVector3(_endPos) };

            DrawLinePoints();
            DrawArrow(hasMultipleRoutes);

            _hasLine = true;
        }

        private void DrawLinePoints()
        {
            Handles.color = Color.grey;
            Handles.DrawAAPolyLine(5f, _linePoints);
        }

        private void DrawSelfConnection()
        {
            var rect = StartNode.rect.ToRect();
            var centerX = rect.center.x;

            _linePoints = new[]
            {
                ToVector3(new Vector2(centerX, rect.yMax + 26f)),
                ToVector3(new Vector2(centerX, rect.yMax + 2f))
            };

            _startPos = _linePoints[0];
            _endPos = _linePoints[1];

            EditorUtilities.DrawArrow(_startPos, _endPos, false);

            _hasLine = true;
        }

        private void DrawArrow(bool hasMultipleRoutes)
        {
            if (hasMultipleRoutes || (SourceNodeModel != null &&
                TargetNodeModel != null &&
                SourceNodeModel.GetTransitionCount(TargetNodeModel) > 1))
            {
                EditorUtilities.DrawTrippleArrow(_startPos, _endPos, false);
            }
            else
            {
                EditorUtilities.DrawArrow(_startPos, _endPos, false);
            }
        }

        private bool HasReciprocalTransition()
        {
            return SourceNodeModel != null &&
                   TargetNodeModel != null &&
                   SourceNodeModel != TargetNodeModel &&
                   TargetNodeModel.GetTransitionCount(SourceNodeModel) > 0;
        }

        private bool IsSelfConnection()
        {
            return StartNode == EndNode ||
                   (SourceNodeModel != null && SourceNodeModel == TargetNodeModel);
        }

        private static Vector2 GetRectEdgePoint(Rect rect, Vector2 origin, Vector2 direction)
        {
            if (direction.sqrMagnitude <= Mathf.Epsilon)
                return rect.center;

            direction.Normalize();
            origin = ClampToRect(origin, rect);

            var xScale = float.PositiveInfinity;
            if (Mathf.Abs(direction.x) > Mathf.Epsilon)
            {
                var xEdge = direction.x > 0f ? rect.xMax : rect.xMin;
                xScale = (xEdge - origin.x) / direction.x;
            }

            var yScale = float.PositiveInfinity;
            if (Mathf.Abs(direction.y) > Mathf.Epsilon)
            {
                var yEdge = direction.y > 0f ? rect.yMax : rect.yMin;
                yScale = (yEdge - origin.y) / direction.y;
            }

            var scale = Mathf.Min(xScale, yScale);
            return float.IsInfinity(scale) ? origin : origin + direction * Mathf.Max(0f, scale);
        }

        private static Vector2 ClampToRect(Vector2 point, Rect rect)
        {
            return new Vector2(
                Mathf.Clamp(point.x, rect.xMin, rect.xMax),
                Mathf.Clamp(point.y, rect.yMin, rect.yMax));
        }

        private static Vector3 ToVector3(Vector2 value)
        {
            return new Vector3(value.x, value.y, 0f);
        }

        private static float DistanceToPolyLine(Vector3 mousePos, params Vector3[] points)
        {
            if (points == null || points.Length < 2)
                throw new ArgumentNullException(nameof(points));
            float dist = HandleUtility.DistancePointToLineSegment(mousePos, points[0], points[1]);
            for (int i = 2; i < points.Length; i++)
            {
                float d = HandleUtility.DistancePointToLineSegment(mousePos, points[i - 1], points[i]);
                if (d < dist)
                    dist = d;
            }
            return dist;
        }

        public void Draw()
        {
            Draw(HasReciprocalTransition(), false);
        }

        internal void DrawDebugOverlay(Actor actor, string graphName)
        {
            if (!_hasLine)
                return;

            StateMachineDebugOverlay.DrawConnectionOverlay(this, actor, graphName, _startPos, _endPos, _isInverted);
        }

        public void ProcessMouseEvent(Event e, bool isReadOnlyMode)
        {
            ProcessMouseEvent(e, isReadOnlyMode, null);
        }

        internal void ProcessMouseEvent(Event e, bool isReadOnlyMode, IReadOnlyList<Connection> routes)
        {
            if (!_hasLine || _linePoints == null || DistanceToPolyLine(e.mousePosition, _linePoints) >= 10)
                return;

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (routes != null && routes.Count > 1)
                    ShowRouteMenu(routes, false);
                else
                    SelectTransition();

                e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 1 && !isReadOnlyMode)
            {
                ShowRouteMenu(routes, true);
                e.Use();
            }
        }

        private void SelectTransition()
        {
            var transition = SourceNodeModel.GetTransitionStateModel(TargetNodeModel);
            if (transition == null)
                return;

            StateTransitionInspector.SelectedTransitionIndex = SourceNodeModel.GetTransitionStateIndex(TargetNodeModel);
            Selection.activeObject = transition;
            StartNode.IsFocused = false;
        }

        private void ShowRouteMenu(IReadOnlyList<Connection> routes, bool clear)
        {
            var menu = new GenericMenu { allowDuplicateNames = true };
            if (routes == null || routes.Count == 1)
            {
                menu.AddItem(new GUIContent("Clear Connection"), false, () => _removeConnection?.Invoke(this));
            }
            else
            {
                foreach (var route in routes)
                {
                    string label = $"{route.SourceNodeModel.name} → {route.TargetNodeModel.name}";
                    if (clear)
                        menu.AddItem(new GUIContent($"Clear Connection/{label}"), false, () => route._removeConnection?.Invoke(route));
                    else
                        menu.AddItem(new GUIContent(label), false, route.SelectTransition);
                }
            }

            menu.ShowAsContext();
        }
    }
}
