namespace SAS.StateMachineGraph
{
    internal sealed class SubStateMachine : ITransitionNode
    {
        private readonly StateMachine _stateMachine;
        private ITransitionNode _nextNode;
        private ITransitionNode _entryOverride;
        private ITransitionNode _parentTransitionTarget;
        private TransitionState _parentTransitionState;
        private TransitionState _transitionState;

        internal SubStateMachine(StateMachine stateMachine, RuntimeStateGraph graph, RuntimeStateGraph childGraph, string name)
        {
            _stateMachine = stateMachine;
            Graph = graph;
            ChildGraph = childGraph;
            ChildGraph.ParentGraph = graph;
            ChildGraph.OwnerSubStateMachine = this;
            Name = name;
        }

        public string Name { get; }
        public RuntimeStateGraph Graph { get; }
        internal RuntimeStateGraph ChildGraph { get; }
        internal bool HasQueuedParentTransition => _parentTransitionTarget != null;
        public State ActiveState => ChildGraph.CurrentState;
        public TransitionState[] TransitionStates { get; set; }

        internal void SetEntryOverride(ITransitionNode entryOverride)
        {
            _entryOverride = entryOverride;
        }

        internal void QueueParentTransition(ITransitionNode target, TransitionState transitionState)
        {
            _parentTransitionTarget = target;
            _parentTransitionState = transitionState;
        }

        public void OnEnter()
        {
            _nextNode = null;
            _parentTransitionTarget = null;
            _parentTransitionState = null;
            _transitionState = null;
            var entryOverride = _entryOverride;
            _entryOverride = null;
            ChildGraph.Enter(entryOverride);
        }

        public bool OnExit()
        {
            if (!ChildGraph.IsComplete)
                ChildGraph.CurrentNode?.OnExit();

            StateMachineDebugRuntime.NotifyNodeExit(_stateMachine.Actor, Graph, this);
            return true;
        }

        public void OnEarlyUpdate()
        {
            ChildGraph.OnEarlyUpdate();
        }

        public void OnFixedUpdate()
        {
            ChildGraph.OnFixedUpdate();
        }

        public void OnUpdate()
        {
            ChildGraph.OnUpdate();
        }

        public void OnLateUpdate()
        {
            ChildGraph.OnLateUpdate();
        }

        public void TryTransition()
        {
            if (!ChildGraph.IsComplete)
            {
                ChildGraph.TryTransition();
                return;
            }

            if (HasQueuedParentTransition)
            {
                var target = _parentTransitionTarget;
                var transitionState = _parentTransitionState;
                _parentTransitionTarget = null;
                _parentTransitionState = null;

                OnExit();
                Graph.QueueTransition(target, transitionState, this, false);
                return;
            }

            if (_nextNode == null || _nextNode == this)
                TransitionNodeUtility.TryGetNextNode(_stateMachine, this, TransitionStates, out _nextNode, out _transitionState);

            if (_nextNode == null)
            {
                // Unity Animator does not leave a completed child state machine
                // selected when none of its outgoing state-machine transitions is
                // valid. It falls back through the containing graph's Entry node,
                // which resolves to that graph's configured default state.
                OnExit();
                Graph.QueueTransition(Graph.EntryNode ?? Graph.DefaultNode, null, this, false);
                return;
            }

            OnExit();
            Graph.QueueTransition(_nextNode, _transitionState, this);
            _nextNode = null;
            _transitionState = null;
        }

        public void ResetTrigger()
        {
            if (ChildGraph.IsComplete)
                TransitionNodeUtility.ResetTriggers(TransitionStates, _stateMachine);
            else
                ChildGraph.ResetTrigger();
        }
    }
}
