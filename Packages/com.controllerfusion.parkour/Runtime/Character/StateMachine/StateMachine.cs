namespace ControllerFusion
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public abstract class StateMachine
    {
        protected IState currentState;

        // Mono can allocate a fresh string on Type.Name. Resolve once per state type.
        private readonly Dictionary<System.Type, string> names = new Dictionary<System.Type, string>();
        public string CurrentStateName { get; private set; } = string.Empty;

        public void Stop()
        {
            currentState?.Exit();
            currentState = null;
            CurrentStateName = string.Empty;
        }

        public void ChangeState(IState state)
        {
            currentState?.Exit();

            currentState = state;
            var type = state.GetType();
            if (!names.TryGetValue(type, out var name))
                names.Add(type, name = type.Name);
            CurrentStateName = name;

            currentState.Enter();
        }

        public void HandleInput()
        {
            currentState?.HandleInput();
        }

        public void Update()
        {
            currentState?.Update();
        }

        public void PhysicsUpdate()
        {
            currentState?.PhysicsUpdate();
        }

        public void OnAnimationEnterEvent()
        {
            currentState?.OnAnimationEnterEvent();
        }
        public void OnAnimationExitEvent()
        {
            currentState?.OnAnimationExitEvent();
        }
        public void OnAnimationTransitionEvent()
        {
            currentState?.OnAnimationTransitionEvent();
        }
        public void OnTriggerEnter(Collider collider)
        {
            currentState?.OnTriggerEnter(collider);
        }
        public void OnTriggerExit(Collider collider)
        {
            currentState?.OnTriggerExit(collider);
        }
    }
}
