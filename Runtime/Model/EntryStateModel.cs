using System.Collections.Generic;
using UnityEngine;

namespace SAS.StateMachineGraph
{
    public sealed class EntryStateModel : TransitionNodeModel
    {
#if UNITY_EDITOR
        [SerializeField] private Vector3Int m_Position;
#endif
        [SerializeField] private StateTransitionModel[] m_Transitions = null;

        internal override ITransitionNode GetNode(
            StateMachine stateMachine,
            RuntimeStateGraph graph,
            Dictionary<ScriptableObject, ITransitionNode> cachedNodes,
            Dictionary<StateActionModel, object[]> cachedActions,
            Dictionary<string, ICustomCondition> cachedConditions)
        {
            if (cachedNodes.TryGetValue(this, out var node))
                return node;

            node = new EntryNode(stateMachine, graph, name);
            cachedNodes.Add(this, node);
            return node;
        }

        internal override void InitializeTransitions(
            StateMachine stateMachine,
            Dictionary<ScriptableObject, ITransitionNode> cachedNodes,
            Dictionary<StateActionModel, object[]> cachedActions,
            Dictionary<string, ICustomCondition> cachedConditions)
        {
            if (!cachedNodes.TryGetValue(this, out var node))
                return;

            node.TransitionStates = GetTransitions(node.Graph, stateMachine, cachedNodes, cachedActions, cachedConditions);
        }

        private TransitionState[] GetTransitions(
            RuntimeStateGraph graph,
            StateMachine stateMachine,
            Dictionary<ScriptableObject, ITransitionNode> cachedNodes,
            Dictionary<StateActionModel, object[]> cachedActions,
            Dictionary<string, ICustomCondition> cachedConditions)
        {
            if (m_Transitions == null)
                return new TransitionState[0];

            var transitions = new TransitionState[m_Transitions.Length];
            for (int i = 0; i < m_Transitions.Length; ++i)
            {
                var transition = m_Transitions[i];
                if (transition == null)
                    continue;

                var target = transition.TargetNodeModel;
                if (target is EntryStateModel || (target is StateMachineModel machine && machine == graph.ParentGraph?.Model))
                {
                    Debug.LogError($"State machine '{graph.Name}' has an invalid transition '{transition.name}'. Entry cannot target another Entry node. Remove or retarget the transition in the StateMachine graph.", transition);
                    continue;
                }

                transitions[i] = transition.GetTransition(stateMachine, cachedNodes, cachedActions, cachedConditions);
            }

            return transitions;
        }
    }
}
