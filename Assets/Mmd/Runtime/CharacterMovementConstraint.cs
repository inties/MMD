using UnityEngine;

namespace MmdStudio
{
    // The motion state machine supplies planar displacement; this is the only root mover.
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class CharacterMovementConstraint : MonoBehaviour, ICharacterMovementMotor
    {
        public float gravity = -20f;
        public float groundStickSpeed = 2f;
        CharacterController controller;
        float verticalSpeed;

        public Vector3 ActualVelocity { get; private set; }
        public bool IsBlocked { get; private set; }
        public bool IsGrounded { get; private set; }

        void Awake() => controller = GetComponent<CharacterController>();
        void Reset() => ConfigureCapsule();

        public void ConfigureCapsule()
        {
            controller = GetComponent<CharacterController>();
            controller.height = 1.6f;
            controller.radius = 0.22f;
            controller.center = new Vector3(0, 0.8f, 0);
            controller.skinWidth = 0.015f;
            controller.stepOffset = 0.1f;
            controller.slopeLimit = 40f;
            controller.minMoveDistance = 0;
        }

        // Call once each Update, including a zero request during Dance, to keep grounding active.
        public Vector3 MoveWorld(Vector3 requestedDisplacement, float deltaTime)
        {
            if (!controller) controller = GetComponent<CharacterController>();
            ActualVelocity = Vector3.zero;
            IsBlocked = false;
            if (!isActiveAndEnabled || !controller.enabled || deltaTime <= 0) return Vector3.zero;

            requestedDisplacement.y = 0;
            if (controller.isGrounded && verticalSpeed < 0) verticalSpeed = -groundStickSpeed;
            verticalSpeed += gravity * deltaTime;
            var before = transform.position;
            var flags = controller.Move(requestedDisplacement + Vector3.up * (verticalSpeed * deltaTime));
            var actual = transform.position - before;
            IsGrounded = (flags & CollisionFlags.Below) != 0;
            if (IsGrounded) verticalSpeed = -groundStickSpeed;
            ActualVelocity = actual / deltaTime;
            var planarActual = new Vector3(actual.x, 0, actual.z);
            IsBlocked = (planarActual - requestedDisplacement).sqrMagnitude > 0.000001f;
            return actual;
        }
    }
}
