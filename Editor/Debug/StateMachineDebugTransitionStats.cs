#if STATE_MACHINE_DEBUG
using System;

namespace SAS.StateMachineGraph.Editor
{
    internal sealed class StateMachineDebugTransitionStats
    {
        internal string TargetNodeName { get; private set; }
        internal int EvaluationCount { get; private set; }
        internal int LastEvaluatedFrame { get; private set; }
        internal float LastEvaluatedTime { get; private set; }
        internal bool HasResult { get; private set; }
        internal bool LastResult { get; private set; }
        internal bool IsWaitingForExitTime { get; private set; }
        internal StateMachineDebugConditionResult[] ConditionResults { get; private set; } =
            Array.Empty<StateMachineDebugConditionResult>();

        internal void RecordEvaluation(
            string targetNodeName,
            int frame,
            float time,
            bool hasResult,
            bool result,
            bool waitingForExitTime,
            StateMachineDebugConditionResult[] conditionResults)
        {
            TargetNodeName = string.IsNullOrEmpty(targetNodeName) ? "<Unknown>" : targetNodeName;
            EvaluationCount++;
            LastEvaluatedFrame = frame;
            LastEvaluatedTime = time;
            HasResult = hasResult;
            LastResult = result;
            IsWaitingForExitTime = waitingForExitTime;
            if (conditionResults == null || conditionResults.Length == 0)
            {
                ConditionResults = Array.Empty<StateMachineDebugConditionResult>();
                return;
            }

            if (ConditionResults.Length != conditionResults.Length)
                ConditionResults = new StateMachineDebugConditionResult[conditionResults.Length];
            Array.Copy(conditionResults, ConditionResults, conditionResults.Length);
        }
    }
}
#endif
