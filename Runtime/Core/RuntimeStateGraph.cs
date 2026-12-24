namespace SAS.StateMachineGraph
{
    public sealed class RuntimeStateGraph
    {
        internal RuntimeStateGraph(StateMachine stateMachine, StateMachineModel model, string name)
        {
            StateMachine = stateMachine;
            Model = model;
            Name = name;
        }

        internal StateMachine StateMachine { get; }
        internal StateMachineModel Model { get; }
        public string Name { get; }
        internal ITransitionNode EntryNode { get; set; }
        internal ITransitionNode ExitNode { get; set; }
        internal ITransitionNode DefaultNode { get; set; }
        internal RuntimeStateGraph ParentGraph { get; set; }
        internal SubStateMachine OwnerSubStateMachine { get; set; }
        internal ITransitionNode CurrentNode { get; private set; }
        internal ITransitionNode NextNode { get; set; }
        internal bool IsComplete { get; private set; }
        internal State CurrentState => CurrentNode?.ActiveState;

        internal void Enter(ITransitionNode entryOverride = null)
        {
            IsComplete = false;
            NextNode = null;
            SetCurrentNode(entryOverride != null && entryOverride.Graph == this ? entryOverride : EntryNode ?? DefaultNode);
            ResolveEntryNode();
        }

        internal void SetCurrentNode(ITransitionNode node)
        {
            CurrentNode = node;
            StateMachineDebugRuntime.NotifyNodeEnter(StateMachine.Actor, this, CurrentNode);
            CurrentNode?.OnEnter();
            IsComplete = CurrentNode == ExitNode;
        }

        internal void QueueTransition(
            ITransitionNode node,
            TransitionState transitionState = null,
            ITransitionNode sourceNode = null,
            bool notifyTransition = true)
        {
            if (node == null)
                return;

            if (node.Graph != this)
            {
                if (OwnerSubStateMachine == null || node.Graph != ParentGraph)
                    return;

                OwnerSubStateMachine.QueueParentTransition(node, transitionState);
                if (notifyTransition)
                    StateMachineDebugRuntime.NotifyTransitionTaken(StateMachine.Actor, this, sourceNode ?? CurrentNode, transitionState, node);
                return;
            }

            NextNode = node;
            if (notifyTransition)
                StateMachineDebugRuntime.NotifyTransitionTaken(StateMachine.Actor, this, sourceNode ?? CurrentNode, transitionState, node);
        }

        internal void OnEarlyUpdate()
        {
            ApplyQueuedTransition();

            // A root graph has no parent to resume after Exit. Match Unity
            // Animator's layer behavior by re-entering it through Entry.
            // Nested graphs remain complete so their parent can route onward.
            if (IsComplete && ParentGraph == null)
            {
                Enter();
                return;
            }

            CurrentNode?.OnEarlyUpdate();
            ResolveEntryNode();
        }

        internal void OnFixedUpdate()
        {
            if (!IsComplete)
                CurrentNode?.OnFixedUpdate();
        }

        internal void OnUpdate()
        {
            if (!IsComplete)
                CurrentNode?.OnUpdate();
        }

        internal void OnLateUpdate()
        {
            if (!IsComplete)
                CurrentNode?.OnLateUpdate();
        }

        internal void TryTransition()
        {
            if (!IsComplete)
                CurrentNode?.TryTransition();
        }

        internal void ResetTrigger()
        {
            CurrentNode?.ResetTrigger();
        }

        private void ApplyQueuedTransition()
        {
            if (OwnerSubStateMachine?.HasQueuedParentTransition == true)
            {
                // Retire the child before its owner hands off to the selected parent destination.
                CurrentNode = null;
                NextNode = null;
                IsComplete = true;
                return;
            }

            if (NextNode == null)
                return;

            SetCurrentNode(NextNode);
            NextNode = null;
        }

        private void ResolveEntryNode()
        {
            if (CurrentNode is not EntryNode entryNode)
                return;

            entryNode.TryTransition();
            ApplyQueuedTransition();
        }
    }
}
