// Bounded position-based secondary motion, evaluated after the humanoid Animator.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MmdStudio
{
    public enum SecondaryMotionMode { Animation, Baked, Realtime }

    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    public sealed class RealtimeSecondaryMotion : MonoBehaviour
    {
        public Animator animator;
        public BakedSecondaryMotion baked;
        [SerializeField] SecondaryMotionMode mode = SecondaryMotionMode.Realtime;
        const float Step = 1f / 120f;
        const int Iterations = 6;
        Node[] nodes;
        LocalPose[] referencePose, animationPose;
        Link[] links;
        Capsule[] capsules;
        CharacterMotionStateMachine motion;
        SecondaryMotionMode activeMode;
        bool resetPending = true, hasAnimationPose;
        bool capturing, breastOverlayAvailable;
        float accumulator;
        Vector3 previousRootPosition;
        Quaternion previousRootRotation;
        int resetCount, stepsLastFrame;

        enum Region { Hair, Skirt, Breast }
        sealed class Node
        {
            public Transform bone;
            public Region region;
            public int parent = -1;
            public Vector3 localTip, target, anchor, position, previous, direction;
            public Quaternion rotation;
            public float length;
        }
        struct LocalPose
        {
            public Transform bone;
            public Vector3 position;
            public Quaternion rotation;
            public LocalPose(Transform value) { bone = value; position = value.localPosition; rotation = value.localRotation; }
            public void Restore() => bone.SetLocalPositionAndRotation(position, rotation);
        }
        struct Link { public int a, b; public float length, strength; }
        struct Capsule
        {
            public Transform a, b;
            public Vector3 localOffset;
            public float radius;
            public bool skirt;
            public Vector3 start, end;
        }

        public SecondaryMotionMode Mode => mode;
        public int BoneCount => nodes == null ? 0 : nodes.Length;
        public bool BreastOverlayAvailable => breastOverlayAvailable;
        public int SkirtHorizontalLinkCount => links == null ? 0 : links.Count(l => nodes[l.a].region == Region.Skirt);

        void Awake()
        {
            Initialize();
            var arguments = Environment.GetCommandLineArgs();
            if (arguments.Contains("--capture")) mode = SecondaryMotionMode.Baked;
            if (arguments.Contains("--no-physics")) mode = SecondaryMotionMode.Animation;
        }

        void OnEnable()
        {
            Initialize();
            motion = GetComponent<CharacterMotionStateMachine>();
            if (motion)
            {
                motion.StateChanged += MotionChanged;
                SetMode(RequestedMode(motion.IsDancing));
            }
            SetMode(mode);
        }

        void OnDisable()
        {
            if (motion) motion.StateChanged -= MotionChanged;
            RestoreAnimationPose();
            if (baked) baked.Suspended = false;
            resetPending = true;
        }

        void MotionChanged(CharacterMotionState previous, CharacterMotionState next)
        {
            SetMode(RequestedMode(next == CharacterMotionState.Dance));
        }

        static SecondaryMotionMode RequestedMode(bool dancing)
        {
            var arguments = Environment.GetCommandLineArgs();
            if (arguments.Contains("--no-physics")) return SecondaryMotionMode.Animation;
            return dancing || arguments.Contains("--capture") ? SecondaryMotionMode.Baked : SecondaryMotionMode.Realtime;
        }

        // Capture the model pose before its first animation evaluation; never rebuild from a simulated pose.
        public void Initialize()
        {
            if (nodes != null) return;
            if (!animator) animator = GetComponent<Animator>();
            if (!baked) baked = GetComponent<BakedSecondaryMotion>();
            if (!animator) throw new InvalidOperationException("Secondary motion requires the character Animator.");
            capturing = Environment.GetCommandLineArgs().Contains("--capture");
            var hierarchy = animator.GetComponentsInChildren<Transform>(true);
            var selected = hierarchy.Where(t => IsHair(t.name) || t.name.StartsWith("skirt_", StringComparison.Ordinal) || IsBreast(t.name)).ToArray();
            nodes = selected.Select(t => new Node { bone = t, region = t.name.StartsWith("skirt_", StringComparison.Ordinal) ? Region.Skirt : IsBreast(t.name) ? Region.Breast : Region.Hair }).ToArray();
            var indices = nodes.Select((n, i) => new { n.bone, i }).ToDictionary(p => p.bone, p => p.i);
            for (int i = 0; i < nodes.Length; i++)
            {
                var n = nodes[i];
                if (indices.TryGetValue(n.bone.parent, out int parent)) n.parent = parent;
                Transform child = n.bone.childCount > 0 ? n.bone.GetChild(0) : null;
                var tip = child ? child.position : n.bone.position + (n.bone.position - n.bone.parent.position).normalized * Mathf.Min(0.04f, Vector3.Distance(n.bone.position, n.bone.parent.position));
                n.localTip = n.bone.InverseTransformPoint(tip);
            }
            var owned = new HashSet<string>(nodes.Select(n => n.bone.name));
            var cachedNames = new HashSet<string>();
            if (baked && baked.cache)
                using (var reader = new BinaryReader(new MemoryStream(baked.cache.bytes), Encoding.UTF8))
                {
                    if (reader.ReadUInt32() != 0x50444D4D || reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported PMX physics cache.");
                    reader.ReadSingle(); reader.ReadInt32();
                    int count = reader.ReadInt32();
                    for (int i = 0; i < count; i++) cachedNames.Add(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())));
                }
            owned.UnionWith(cachedNames);
            var cachedTransforms = hierarchy.Where(t => cachedNames.Contains(t.name)).ToArray();
            // A whole breast chain is eligible only if neither it nor its hierarchy belongs to the cache.
            breastOverlayAvailable = !nodes.Where(n => n.region == Region.Breast).Any(n => cachedTransforms.Any(t => n.bone == t || n.bone.IsChildOf(t) || t.IsChildOf(n.bone)));
            referencePose = hierarchy.Where(t => owned.Contains(t.name)).Select(t => new LocalPose(t)).ToArray();
            animationPose = nodes.Select(n => new LocalPose(n.bone)).ToArray();
            var constraints = new List<Link>();
            var names = nodes.Select((n, i) => new { n.bone.name, i }).ToDictionary(p => p.name, p => p.i);
            // Each of the six skirt rows is a closed 24-column hoop, including the 23 -> 0 seam.
            for (int row = 0; row < 6; row++)
                for (int column = 0; column < 24; column++)
                    AddLink(constraints, names, "skirt_" + row + "_" + column, "skirt_" + row + "_" + ((column + 1) % 24), 0.65f);
            AddLink(constraints, names, "\u5de6\u80f8\u4e0a2", "\u5de6\u80f8\u4e0b", 1f);
            AddLink(constraints, names, "\u53f3\u80f8\u4e0a2", "\u53f3\u80f8\u4e0b", 1f);
            links = constraints.ToArray();
            var body = new List<Capsule>();
            AddCapsule(body, HumanBodyBones.Neck, HumanBodyBones.Head, 0.065f, false, 0.065f);
            AddCapsule(body, HumanBodyBones.Spine, HumanBodyBones.Neck, 0.065f, false);
            AddCapsule(body, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.048f, true);
            AddCapsule(body, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.048f, true);
            capsules = body.ToArray();
            previousRootPosition = animator.transform.position;
            previousRootRotation = animator.transform.rotation;
        }

        static bool IsHair(string name) => name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0 || name.Contains("\u9aee") || name.Contains("\u9aea");
        static bool IsBreast(string name) => (name.StartsWith("\u5de6\u80f8", StringComparison.Ordinal) || name.StartsWith("\u53f3\u80f8", StringComparison.Ordinal)) && !name.Contains("\u5148");

        void AddLink(List<Link> result, Dictionary<string, int> names, string a, string b, float strength)
        {
            if (names.TryGetValue(a, out int x) && names.TryGetValue(b, out int y))
                result.Add(new Link { a = x, b = y, length = Vector3.Distance(nodes[x].bone.TransformPoint(nodes[x].localTip), nodes[y].bone.TransformPoint(nodes[y].localTip)), strength = strength });
        }

        void AddCapsule(List<Capsule> result, HumanBodyBones first, HumanBodyBones second, float radius, bool skirt, float upOffset = 0)
        {
            if (!animator.isHuman) return;
            var a = animator.GetBoneTransform(first); var b = animator.GetBoneTransform(second);
            if (a && b) result.Add(new Capsule { a = a, b = b, radius = radius, skirt = skirt, localOffset = b.InverseTransformVector(animator.transform.up * upOffset) });
        }

        // A mode change is an ownership handoff. Walk <-> Run keeps the same mode and preserves velocity.
        public void SetMode(SecondaryMotionMode value)
        {
            Initialize();
            if (value != activeMode)
            {
                foreach (var pose in referencePose) pose.Restore();
                hasAnimationPose = false;
                ResetSimulation();
            }
            mode = activeMode = value;
            EnforceOwnership();
        }

        void EnforceOwnership()
        {
            if (!baked) return;
            baked.Suspended = mode != SecondaryMotionMode.Baked;
            baked.enabled = mode == SecondaryMotionMode.Baked;
        }

        // Call after a seek, teleport or discontinuous animation replacement, before the next solve.
        public void NotifyAnimationDiscontinuity() => ResetSimulation();
        public void ResetSimulation() { resetPending = true; accumulator = 0; }

        bool IsSimulated(Node node) => mode == SecondaryMotionMode.Realtime ||
            (mode == SecondaryMotionMode.Baked && !capturing && breastOverlayAvailable && node.region == Region.Breast);

        void Update()
        {
            if (mode != activeMode) SetMode(mode);
            EnforceOwnership();
            PrepareAnimationPose();
        }

        // Manual samplers call this before Animator.Update, then StepAfterAnimation after evaluation.
        public void PrepareAnimationPose()
        {
            Initialize();
            if (mode != SecondaryMotionMode.Animation) RestoreAnimationPose();
        }

        void RestoreAnimationPose()
        {
            if (!hasAnimationPose) return;
            for (int i = 0; i < nodes.Length; i++)
                if (IsSimulated(nodes[i])) animationPose[i].Restore();
            hasAnimationPose = false;
        }

        void LateUpdate() => StepAfterAnimation(Time.deltaTime);

        public void StepAfterAnimation(float deltaTime)
        {
            Initialize();
            stepsLastFrame = 0;
            if (deltaTime <= 0 || !nodes.Any(IsSimulated)) return;
            EnforceOwnership();
            for (int i = 0; i < nodes.Length; i++)
            {
                var n = nodes[i];
                if (!IsSimulated(n)) continue;
                animationPose[i] = new LocalPose(n.bone);
                n.anchor = n.bone.position;
                n.target = n.bone.TransformPoint(n.localTip);
                n.direction = n.target - n.anchor;
                n.length = n.direction.magnitude;
                n.rotation = n.bone.rotation;
            }
            hasAnimationPose = true;
            for (int i = 0; i < capsules.Length; i++)
            {
                var capsule = capsules[i];
                capsule.start = capsule.a.position;
                capsule.end = capsule.b.TransformPoint(capsule.localOffset);
                capsules[i] = capsule;
            }
            var root = animator.transform;
            if (resetPending || deltaTime > 0.2f || Vector3.Distance(previousRootPosition, root.position) > 0.4f || Quaternion.Angle(previousRootRotation, root.rotation) > 60f)
            {
                foreach (var n in nodes)
                    if (IsSimulated(n)) n.position = n.previous = n.target;
                resetPending = false;
                accumulator = 0;
                resetCount++;
            }
            previousRootPosition = root.position;
            previousRootRotation = root.rotation;
            // Drop excessive catch-up work; a slow frame never starts an unbounded physics loop.
            accumulator = Mathf.Min(accumulator + deltaTime, Step * 6);
            while (accumulator >= Step)
            {
                Integrate();
                for (int iteration = 0; iteration < Iterations; iteration++)
                {
                    foreach (var link in links) ProjectLink(link);
                    for (int i = 0; i < nodes.Length; i++)
                        if (IsSimulated(nodes[i])) ProjectNode(i);
                }
                accumulator -= Step;
                stepsLastFrame++;
            }
            foreach (var n in nodes)
            {
                if (!IsSimulated(n)) continue;
                var direction = n.position - n.bone.position;
                if (direction.sqrMagnitude > 0.00000001f && n.direction.sqrMagnitude > 0.00000001f)
                    n.bone.rotation = Quaternion.FromToRotation(n.direction, direction) * n.rotation;
                // Keep particles consistent with the actual, unstretched skeleton written above.
                n.position = n.bone.TransformPoint(n.localTip);
            }
        }

        void Integrate()
        {
            var gravity = Physics.gravity * 0.03f;
            foreach (var n in nodes)
            {
                if (!IsSimulated(n)) continue;
                float frequency = n.region == Region.Breast ? 4f : n.region == Region.Skirt ? 2.6f : 2.2f;
                float omega = 2f * Mathf.PI * frequency;
                float damping = Mathf.Exp(-2f * 0.32f * omega * Step);
                var velocity = Vector3.ClampMagnitude(n.position - n.previous, 1.5f * Step) * damping;
                n.previous = n.position;
                n.position += velocity + ((n.target - n.position) * (omega * omega) + gravity) * (Step * Step);
            }
        }

        void ProjectLink(Link link)
        {
            var a = nodes[link.a]; var b = nodes[link.b];
            if (!IsSimulated(a) || !IsSimulated(b)) return;
            var delta = b.position - a.position;
            float length = delta.magnitude;
            if (length < 0.000001f) return;
            var correction = delta * ((length - link.length) / length * link.strength * 0.5f);
            a.position += correction;
            b.position -= correction;
        }

        void ProjectNode(int index)
        {
            var n = nodes[index];
            var origin = n.parent < 0 ? n.anchor : nodes[n.parent].position;
            float excursion = n.region == Region.Breast ? 0.012f : n.region == Region.Skirt ? 0.09f : 0.07f;
            n.position = n.target + Vector3.ClampMagnitude(n.position - n.target, excursion);
            foreach (var capsule in capsules)
                if (n.region != Region.Breast && capsule.skirt == (n.region == Region.Skirt))
                    n.position = PushOutside(n.position, capsule, n.target);
            float angle = n.region == Region.Breast ? 8f : n.region == Region.Skirt ? 45f : 55f;
            var direction = Vector3.RotateTowards(n.direction, n.position - origin, angle * Mathf.Deg2Rad, 0).normalized;
            n.position = origin + direction * n.length;
        }

        static Vector3 Closest(Vector3 point, Capsule capsule)
        {
            var a = capsule.start; var axis = capsule.end - a;
            return a + axis * Mathf.Clamp01(Vector3.Dot(point - a, axis) / Mathf.Max(axis.sqrMagnitude, 0.00000001f));
        }

        static Vector3 PushOutside(Vector3 point, Capsule capsule, Vector3 fallback)
        {
            var center = Closest(point, capsule);
            var normal = point - center;
            float radius = capsule.radius + 0.006f;
            if (normal.sqrMagnitude >= radius * radius) return point;
            if (normal.sqrMagnitude < 0.00000001f) normal = fallback - center;
            return center + normal.normalized * radius;
        }

        [Serializable]
        public struct Diagnostics
        {
            public int hairBones, skirtBones, breastBones, horizontalLinks, resets, substeps;
            public float hairOffset, skirtOffset, leftBreastOffset, rightBreastOffset, maxBodyPenetration, maxHorizontalStrain;
            public bool cacheSuspended, finite;
        }

        // On-demand diagnostics use actual written bone tips rather than unconstrained solver particles.
        public Diagnostics Inspect()
        {
            Initialize();
            var result = new Diagnostics { horizontalLinks = SkirtHorizontalLinkCount, resets = resetCount, substeps = stepsLastFrame, cacheSuspended = !baked || baked.Suspended, finite = true };
            foreach (var n in nodes)
            {
                if (!IsSimulated(n)) continue;
                var point = n.bone.TransformPoint(n.localTip);
                float offset = Vector3.Distance(point, n.target);
                result.finite &= !float.IsNaN(offset) && !float.IsInfinity(offset);
                if (n.region == Region.Hair) { result.hairBones++; result.hairOffset = Mathf.Max(result.hairOffset, offset); }
                else if (n.region == Region.Skirt) { result.skirtBones++; result.skirtOffset = Mathf.Max(result.skirtOffset, offset); }
                else
                {
                    result.breastBones++;
                    if (n.bone.name.StartsWith("\u5de6", StringComparison.Ordinal)) result.leftBreastOffset = Mathf.Max(result.leftBreastOffset, offset);
                    else result.rightBreastOffset = Mathf.Max(result.rightBreastOffset, offset);
                }
                foreach (var capsule in capsules)
                    if (n.region != Region.Breast && capsule.skirt == (n.region == Region.Skirt))
                        result.maxBodyPenetration = Mathf.Max(result.maxBodyPenetration, capsule.radius + 0.006f - Vector3.Distance(point, Closest(point, capsule)));
            }
            foreach (var link in links)
                if (IsSimulated(nodes[link.a]) && IsSimulated(nodes[link.b]) && nodes[link.a].region == Region.Skirt && link.length > 0.000001f)
                {
                    float actual = Vector3.Distance(nodes[link.a].bone.TransformPoint(nodes[link.a].localTip), nodes[link.b].bone.TransformPoint(nodes[link.b].localTip));
                    result.maxHorizontalStrain = Mathf.Max(result.maxHorizontalStrain, Mathf.Abs(actual / link.length - 1));
                }
            return result;
        }
    }
}
