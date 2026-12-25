namespace SAS.StateMachineGraph
{
    public readonly struct StateMachineDebugEvent
    {
        internal StateMachineDebugEvent(StateMachineDebugEventType eventType, Actor actor, RuntimeStateGraph graph, ITransitionNode node,
            State state, IStateAction stateAction, TransitionState transitionState, ITransitionNode targetNode, ActionExecuteEvent actionExecuteEvent,
            int frameCount, float realtime, double timestamp, bool hasTransitionResult, bool transitionResult,
            StateMachineDebugConditionResult[] conditionResults
#if STATE_MACHINE_DEBUG
            , int actionIndex, bool waitingForExitTime
#endif
            )
        {
            EventType = eventType;
            Actor = actor;
            Graph = graph;
            Node = node;
            State = state;
            StateAction = stateAction;
            TransitionState = transitionState;
            TargetNode = targetNode;
            ActionExecuteEvent = actionExecuteEvent;
            FrameCount = frameCount;
            Realtime = realtime;
            Timestamp = timestamp;
            HasTransitionResult = hasTransitionResult;
            TransitionResult = transitionResult;
#if STATE_MACHINE_DEBUG
            ActionIndex = actionIndex;
            IsWaitingForExitTime = waitingForExitTime;
#endif
            ConditionResults = conditionResults;
            IsEntryNode = graph != null && node == graph.EntryNode;
            IsExitNode = graph != null && node == graph.ExitNode;
        }

        public StateMachineDebugEventType EventType { get; }
        public Actor Actor { get; }
        public RuntimeStateGraph Graph { get; }
        public ITransitionNode Node { get; }
        public State State { get; }
        public IStateAction StateAction { get; }
        public TransitionState TransitionState { get; }
        public ITransitionNode TargetNode { get; }
        public ActionExecuteEvent ActionExecuteEvent { get; }
        public int FrameCount { get; }
        public float Realtime { get; }
        public double Timestamp { get; }
        public bool HasTransitionResult { get; }
        public bool TransitionResult { get; }
#if STATE_MACHINE_DEBUG
        public int ActionIndex { get; }
        public bool IsWaitingForExitTime { get; }
#endif
        public StateMachineDebugConditionResult[] ConditionResults { get; }
        public bool IsEntryNode { get; }
        public bool IsExitNode { get; }
    }
}
