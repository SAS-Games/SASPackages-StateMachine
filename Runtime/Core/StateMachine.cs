using System.Collections.Generic;
using UnityEngine;

namespace SAS.StateMachineGraph
{
    internal class StateMachine
    {
        private Dictionary<int, StateMachineParameter> _parameters = new Dictionary<int, StateMachineParameter>();
        internal List<State> states = new List<State>();
        internal List<ITransitionNode> nodes = new List<ITransitionNode>();
#if UNITY_EDITOR && STATE_MACHINE_DEBUG
        internal Dictionary<ScriptableObject, ITransitionNode> DebugNodes { get; set; }
#endif
        
        internal List<ActionOverride> actionOverrides;
        internal List<StateOverride> stateOverrides;

        public StateMachine(Actor actor, StateMachineParameter[] parameters, List<StateOverride> stateOverrides, List<ActionOverride> actionOverrides)
        {
            Actor = actor;
            this.actionOverrides = actionOverrides;
            this.stateOverrides = stateOverrides;
            foreach (StateMachineParameter parameter in parameters)
                _parameters.Add(Animator.StringToHash(parameter.name), parameter);
        }

        public Actor Actor { get; }

        internal State DefaultState { get; set; }
        internal ITransitionNode DefaultNode { get; set; }
        internal RuntimeStateGraph RootGraph { get; private set; }

        internal ITransitionNode CurrentNode => RootGraph?.CurrentNode;

        internal State CurrentState
        {
            get => RootGraph?.CurrentState;
            set
            {
                RootGraph?.SetCurrentNode(value);
            }
        }

        internal void SetRootGraph(RuntimeStateGraph graph)
        {
            RootGraph = graph;
        }

        internal void OnEarlyUpdate()
        {
            RootGraph?.OnEarlyUpdate();
        }

        internal void OnFixedUpdate()
        {
            RootGraph?.OnFixedUpdate();
        }

        internal State AnyState { get; set; }

        internal void OnUpdate()
        {
            RootGraph?.OnUpdate();
        }

        internal void OnLateUpdate()
        {
            RootGraph?.OnLateUpdate();
        }

        internal void TryTransition()
        {
            RootGraph?.TryTransition();
            AnyState?.TryTransition();
            RootGraph?.ResetTrigger();
            AnyState?.ResetTrigger();

        }

        public int GetInteger(string name)
        {
            return GetInteger(Animator.StringToHash(name));
        }

        public int GetInteger(int id)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                return parameter.IntValue;

            Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
            return 0;

        }

        public float GetFloat(string name)
        {
            return GetFloat(Animator.StringToHash(name));
        }

        public float GetFloat(int id)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                return parameter.FloatValue;

            Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
            return 0;
        }

        public bool GetBool(string name)
        {
            return GetBool(Animator.StringToHash(name));
        }

        public bool GetBool(int id)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                return parameter.BoolValue;

            Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
            return false;
        }

        public void SetInteger(string name, int value)
        {
            SetInteger(Animator.StringToHash(name), value);
        }

        public void SetInteger(int id, int value)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                parameter.IntValue = value;
            else
                Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
        }

        public void SetFloat(string name, float value)
        {
            SetFloat(Animator.StringToHash(name), value);
        }

        public void SetFloat(int id, float value)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                parameter.FloatValue = value;
            else
                Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
        }

        public void SetBool(string name, bool value)
        {
            SetBool(Animator.StringToHash(name), value);
        }

        public void SetBool(int id, bool value)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                parameter.BoolValue = value;
            else
                Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
        }

        public void SetTrigger(string name)
        {
            SetTrigger(Animator.StringToHash(name));
        }

        public void SetTrigger(int id)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                parameter.BoolValue = true;
            else
                Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
        }

        public void ResetSetTrigger(string name)
        {
            ResetSetTrigger(Animator.StringToHash(name));
        }

        public void ResetSetTrigger(int id)
        {
            if (_parameters.TryGetValue(id, out StateMachineParameter parameter))
                parameter.BoolValue = false;
            else
                Debug.LogError($"Parameter hash {id} not defined for the actor {this.Actor.name}");
        }

        internal State GetStateByName(string name)
        {
            return states.Find(x => x.Name == name);
        }

        internal State GetStateByTag(string tag)
        {
            return states.Find(x => x.Tag == tag);
        }

        internal void SetState(string stateName)
        {
            var state = GetStateByName(stateName);
            if (state != null)
            {
                RootGraph?.SetCurrentNode(state);
            }
            else
                Debug.LogError($"No State Found with name {stateName}");
        }
    }
}
