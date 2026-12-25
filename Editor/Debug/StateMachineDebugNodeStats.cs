#if STATE_MACHINE_DEBUG
using System.Collections.Generic;

namespace SAS.StateMachineGraph.Editor
{
    internal sealed class StateMachineDebugNodeStats
    {
        private readonly Dictionary<(ActionExecuteEvent, int), StateMachineDebugActionStats> _actions = new();

        internal int EnterCount { get; private set; }
        internal int LastEnteredFrame { get; private set; }
        internal float LastEnteredTime { get; private set; }

        internal void RecordEnter(int frame, float time)
        {
            EnterCount++;
            LastEnteredFrame = frame;
            LastEnteredTime = time;
        }

        internal StateMachineDebugActionStats GetOrCreateActionStats(int actionIndex, ActionExecuteEvent executeEvent)
        {
            var actionKey = (executeEvent, actionIndex);
            if (!_actions.TryGetValue(actionKey, out var stats))
            {
                stats = new StateMachineDebugActionStats();
                _actions.Add(actionKey, stats);
            }

            return stats;
        }

        internal bool TryGetActionStats(int actionIndex, ActionExecuteEvent executeEvent, out StateMachineDebugActionStats stats)
        {
            return _actions.TryGetValue((executeEvent, actionIndex), out stats);
        }
    }
}
#endif
