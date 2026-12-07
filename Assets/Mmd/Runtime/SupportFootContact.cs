using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MmdStudio
{
    // Runs after the animated pose, before secondary motion. It never moves the root or pelvis.
    [DefaultExecutionOrder(50), DisallowMultipleComponent]
    public sealed class SupportFootContact : MonoBehaviour
    {
        [Serializable]
        public sealed class Foot
        {
            public Transform upperLeg, lowerLeg, ankle;
            public float soleHeight = 0.105f;
            [NonSerialized] public float weight;
            [NonSerialized] public Vector3 correction;
            [NonSerialized] internal bool hasPreviousPose, supporting;
            [NonSerialized] internal float previousHeight;
        }

        public Animator animator;
        public Foot left = new Foot(), right = new Foot();
        public LayerMask groundMask = 1;
        public float probeHeight = 0.2f;
        public float maxCorrection = 0.045f;
        public float enterHeight = 0.025f, releaseHeight = 0.055f;
        public float releaseUpwardSpeed = 0.12f;
        public float blendInSpeed = 15f;
        float leftSupport = -1, rightSupport = -1;

        void Awake()
        {
            if (!animator) animator = GetComponent<Animator>();
            BindHumanoid();
        }

        public void BindHumanoid()
        {
            if (!animator || !animator.isHuman) return;
            Bind(left, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            Bind(right, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        }

        void Bind(Foot foot, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones ankle)
        {
            foot.upperLeg = animator.GetBoneTransform(upper);
            foot.lowerLeg = animator.GetBoneTransform(lower);
            foot.ankle = animator.GetBoneTransform(ankle);
        }

        // Negative values infer support from clearance and upward velocity; zero releases immediately.
        public void SetSupportWeights(float leftWeight, float rightWeight)
        {
            leftSupport = leftWeight;
            rightSupport = rightWeight;
        }

        void OnEnable() { Clear(left); Clear(right); }
        void OnDisable() { Clear(left); Clear(right); }
        void LateUpdate() => ApplyContacts(Time.deltaTime);

        public void ApplyContacts(float deltaTime)
        {
            if (deltaTime <= 0) return;
            var physicsScene = gameObject.scene.GetPhysicsScene();
            Apply(left, leftSupport, deltaTime, physicsScene);
            Apply(right, rightSupport, deltaTime, physicsScene);
        }

        void Apply(Foot foot, float requestedWeight, float deltaTime, PhysicsScene physicsScene)
        {
            foot.correction = Vector3.zero;
            if (!foot.upperLeg || !foot.lowerLeg || !foot.ankle) { Clear(foot); return; }
            var ankle = foot.ankle.position;
            float height = transform.InverseTransformPoint(ankle).y * transform.lossyScale.y;
            float upwardSpeed = foot.hasPreviousPose ? (height - foot.previousHeight) / deltaTime : 0;
            foot.previousHeight = height;
            foot.hasPreviousPose = true;
            RaycastHit hit;
            bool grounded = physicsScene.Raycast(ankle + Vector3.up * probeHeight, Vector3.down,
                out hit, probeHeight + foot.soleHeight + maxCorrection, groundMask, QueryTriggerInteraction.Ignore);
            float gap = grounded ? ankle.y - foot.soleHeight - hit.point.y : float.PositiveInfinity;
            bool released = !grounded || hit.normal.y < 0.75f || requestedWeight == 0
                || gap > releaseHeight || gap < -maxCorrection || upwardSpeed > releaseUpwardSpeed;
            if (released) { foot.supporting = false; foot.weight = 0; return; }
            if (gap <= enterHeight) foot.supporting = true;
            if (!foot.supporting) { foot.weight = 0; return; }
            float targetWeight = requestedWeight < 0 ? 1 : Mathf.Clamp01(requestedWeight);
            foot.weight = Mathf.MoveTowards(foot.weight, targetWeight, blendInSpeed * deltaTime);
            float offset = Mathf.Clamp(-gap, -maxCorrection, maxCorrection) * foot.weight;
            if (Mathf.Abs(offset) < 0.00001f) return;
            Solve(foot, ankle + Vector3.up * offset);
            foot.correction = foot.ankle.position - ankle;
        }

        static void Clear(Foot foot)
        {
            foot.weight = 0;
            foot.correction = Vector3.zero;
            foot.supporting = false;
            foot.hasPreviousPose = false;
        }

        // Two-bone solve keeps the source knee bend plane and foot rotation; horizontal dance travel stays intact.
        void Solve(Foot foot, Vector3 target)
        {
            var hip = foot.upperLeg.position;
            var knee = foot.lowerLeg.position;
            var ankle = foot.ankle.position;
            float upperLength = Vector3.Distance(hip, knee), lowerLength = Vector3.Distance(knee, ankle);
            var direction = target - hip;
            if (upperLength < 0.0001f || lowerLength < 0.0001f || direction.sqrMagnitude < 0.000001f) return;
            direction.Normalize();
            float distance = Mathf.Clamp(Vector3.Distance(hip, target),
                Mathf.Abs(upperLength - lowerLength) + 0.0001f, upperLength + lowerLength - 0.0001f);
            target = hip + direction * distance;
            var bend = Vector3.ProjectOnPlane(knee - hip, direction);
            if (bend.sqrMagnitude < 0.000001f) bend = Vector3.ProjectOnPlane(transform.forward, direction);
            if (bend.sqrMagnitude < 0.000001f) return;
            float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2 * distance);
            var wantedKnee = hip + direction * along
                + bend.normalized * Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
            var rotation = foot.ankle.rotation;
            foot.upperLeg.rotation = Quaternion.FromToRotation(knee - hip, wantedKnee - hip) * foot.upperLeg.rotation;
            foot.lowerLeg.rotation = Quaternion.FromToRotation(foot.ankle.position - foot.lowerLeg.position,
                target - foot.lowerLeg.position) * foot.lowerLeg.rotation;
            foot.ankle.rotation = rotation;
        }
    }
}
