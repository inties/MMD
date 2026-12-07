// Owns animation selection; the movement motor alone applies world displacement.
using System;
using UnityEngine;

namespace MmdStudio
{
    public interface ICharacterMovementMotor
    {
        Vector3 MoveWorld(Vector3 requestedDisplacement, float deltaTime);
    }

    public enum CharacterMotionState { Dance, Walk, Run }

    [DefaultExecutionOrder(-100)]
    public class CharacterMotionStateMachine : MonoBehaviour
    {
        public Animator animator;
        public RuntimeAnimatorController controller;
        public MonoBehaviour movement;
        public Vector3 localDirection = Vector3.forward;
        public float walkSpeed = 1.2f, runSpeed = 3f, blendSeconds = 0.15f;
        public bool keyboardControl = true;

        public CharacterMotionState State { get; private set; }
        public bool IsDancing => State == CharacterMotionState.Dance;
        public bool IsDrivingAnimation => ownsAnimator && isActiveAndEnabled && animator &&
            animator.runtimeAnimatorController == controller;
        public Vector3 WorldVelocity => !IsDrivingAnimation || IsDancing ? Vector3.zero :
            animator.transform.TransformDirection(Vector3.ClampMagnitude(localDirection, 1f)) *
            (State == CharacterMotionState.Walk ? walkSpeed : runSpeed);
        public Vector3 ActualVelocity { get; private set; }
        public event Action<CharacterMotionState, CharacterMotionState> StateChanged;

        RuntimeAnimatorController previousController;
        bool previousRootMotion, ownsAnimator;
        static readonly int[] StateHashes = {
            Animator.StringToHash("Base Layer.Source motion"),
            Animator.StringToHash("Base Layer.Walk"),
            Animator.StringToHash("Base Layer.Run")
        };

        void OnEnable()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--capture") >= 0) return;
            if (!animator) animator = GetComponent<Animator>();
            if (!animator || !controller) return;
            previousController = animator.runtimeAnimatorController;
            previousRootMotion = animator.applyRootMotion;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            State = CharacterMotionState.Dance;
            ownsAnimator = true;
        }

        void OnDisable()
        {
            if (!ownsAnimator) return;
            if (animator && animator.runtimeAnimatorController == controller)
            {
                animator.runtimeAnimatorController = previousController;
                animator.applyRootMotion = previousRootMotion;
            }
            ownsAnimator = false;
            ActualVelocity = Vector3.zero;
        }

        public bool SetState(CharacterMotionState next)
        {
            if (!IsDrivingAnimation || (int)next < 0 || (int)next >= StateHashes.Length ||
                !animator.HasState(0, StateHashes[(int)next])) return false;
            if (State == next) return true;
            var previous = State;
            // A cached dance has one exact time domain; only locomotion blends retain inertia.
            if (previous == CharacterMotionState.Dance || next == CharacterMotionState.Dance)
            {
                animator.Play(StateHashes[(int)next], 0, 0f);
                animator.Update(0f);
            }
            else animator.CrossFadeInFixedTime(StateHashes[(int)next], blendSeconds, 0, 0f);
            State = next;
            StateChanged?.Invoke(previous, next);
            return true;
        }

        void Update()
        {
            if (!IsDrivingAnimation) return;
            if (keyboardControl)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) SetState(CharacterMotionState.Dance);
                if (Input.GetKeyDown(KeyCode.Alpha2)) SetState(CharacterMotionState.Walk);
                if (Input.GetKeyDown(KeyCode.Alpha3)) SetState(CharacterMotionState.Run);
            }
            if (IsDancing && animator.isInitialized && !animator.IsInTransition(0))
            {
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.fullPathHash == StateHashes[0] && info.normalizedTime >= 1f)
                    animator.Play(StateHashes[0], 0, Mathf.Repeat(info.normalizedTime, 1f));
            }
            var motor = movement as ICharacterMovementMotor;
            float dt = Time.deltaTime;
            // Zero displacement still lets the motor maintain gravity and ground contact in Dance.
            ActualVelocity = motor != null && dt > 0f ? motor.MoveWorld(WorldVelocity * dt, dt) / dt : Vector3.zero;
        }
    }
}
