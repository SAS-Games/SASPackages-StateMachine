#if STATE_MACHINE_DEBUG
namespace SAS.StateMachineGraph.Editor
{
    internal sealed class StateMachineDebugActionStats
    {
        internal int ExecutionCount { get; private set; }
        internal int LastExecutedFrame { get; private set; }
        internal float LastExecutedTime { get; private set; }
        internal bool IsExecuting { get; private set; }

        internal void RecordBeforeExecute()
        {
            IsExecuting = true;
        }

        internal void RecordAfterExecute(int frame, float time)
        {
            IsExecuting = false;
            ExecutionCount++;
            LastExecutedFrame = frame;
            LastExecutedTime = time;
        }

    }
}
#endif
