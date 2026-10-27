// Regresses humanoid retargeting against the original FBX joint angles at every source frame.
// Invoke Validate with the same MMD_WORK configuration used by WorkBuilder.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MmdStudio.Editor
{
    public static class JointPoseValidation
    {
        [Serializable] public class JointSample
        {
            public int frame;
            public float leftKnee, rightKnee, leftElbow, rightElbow;
        }
        [Serializable] public class MotionData { public JointSample[] jointSamples; }
        [Serializable] class Report
        {
            public int frames;
            public float maxKneeErrorDegrees, maxElbowErrorDegrees, minimumShoeHeight;
            public JointSample frame300;
            public float frame300ShoeHeight;
        }

        // The manual clip playable excludes foot IK so a reference-pose error cannot be masked by it.
        public static void Validate()
        {
            WorkBuilder.Open();
            var player = UnityEngine.Object.FindObjectOfType<WorkPlayback>();
            var work = JsonUtility.FromJson<WorkBuilder.Work>(File.ReadAllText(Environment.GetEnvironmentVariable("MMD_WORK")));
            var source = JsonUtility.FromJson<MotionData>(File.ReadAllText(Path.ChangeExtension(work.motion.Replace("UnityProject/", ""), ".json")));
            var secondary = player.animator.GetComponent<BakedSecondaryMotion>();
            if (secondary) secondary.enabled = false;
            var animator = player.animator;
            animator.runtimeAnimatorController = null;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var graph = PlayableGraph.Create("Source joint regression");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var playable = AnimationClipPlayable.Create(graph, player.clip);
            playable.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playable);
            graph.Play();
            var initialPosition = animator.transform.position;
            var initialRotation = animator.transform.rotation;
            var report = new Report { frames = source.jointSamples.Length, minimumShoeHeight = float.PositiveInfinity };
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var footBones = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightFoot, HumanBodyBones.RightToes }.Select(animator.GetBoneTransform).ToArray();
            var boneIndices = footBones.Select(b => Array.IndexOf(skin.bones, b)).ToHashSet();
            var weights = skin.sharedMesh.boneWeights;
            var vertices = skin.sharedMesh.vertices;
            var binds = skin.sharedMesh.bindposes;
            var shoeVertices = weights.Select((w, i) => new { w, i }).Where(v =>
                (boneIndices.Contains(v.w.boneIndex0) ? v.w.weight0 : 0) + (boneIndices.Contains(v.w.boneIndex1) ? v.w.weight1 : 0) +
                (boneIndices.Contains(v.w.boneIndex2) ? v.w.weight2 : 0) + (boneIndices.Contains(v.w.boneIndex3) ? v.w.weight3 : 0) > 0.5f).Select(v => v.i).ToArray();
            try
            {
                foreach (var expected in source.jointSamples)
                {
                    playable.SetTime(expected.frame / (double)player.fps);
                    graph.Evaluate(0);
                    animator.transform.SetPositionAndRotation(initialPosition, initialRotation);
                    float Angle(HumanBodyBones a, HumanBodyBones b, HumanBodyBones c) => Vector3.Angle(animator.GetBoneTransform(a).position - animator.GetBoneTransform(b).position, animator.GetBoneTransform(c).position - animator.GetBoneTransform(b).position);
                    var actual = new JointSample
                    {
                        frame = expected.frame,
                        leftKnee = Angle(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                        rightKnee = Angle(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
                        leftElbow = Angle(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
                        rightElbow = Angle(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand)
                    };
                    report.maxKneeErrorDegrees = Mathf.Max(report.maxKneeErrorDegrees, Mathf.Abs(actual.leftKnee - expected.leftKnee), Mathf.Abs(actual.rightKnee - expected.rightKnee));
                    report.maxElbowErrorDegrees = Mathf.Max(report.maxElbowErrorDegrees, Mathf.Abs(actual.leftElbow - expected.leftElbow), Mathf.Abs(actual.rightElbow - expected.rightElbow));
                    if (expected.frame == 300) report.frame300 = actual;
                    // Evaluate the GPU skinning equation in world space; BakeMesh applies imported scale differently.
                    var matrices = skin.bones.Select((bone, i) => bone.localToWorldMatrix * binds[i]).ToArray();
                    Vector3 SkinPoint(int i)
                    {
                        var w = weights[i];
                        var v = vertices[i];
                        return matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1 +
                            matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                    }
                    float shoeHeight = shoeVertices.Min(i => SkinPoint(i).y);
                    report.minimumShoeHeight = Mathf.Min(report.minimumShoeHeight, shoeHeight);
                    if (expected.frame == 300)
                    {
                        report.frame300ShoeHeight = shoeHeight;
                    }
                }
            }
            finally { graph.Destroy(); }
            var repository = Directory.GetParent(Application.dataPath).Parent.FullName;
            File.WriteAllText(Path.Combine(repository, "tmp/joint-fix/joint-validation.json"), JsonUtility.ToJson(report, true));
            Debug.Log("JOINT VALIDATION: " + JsonUtility.ToJson(report));
            if (report.maxKneeErrorDegrees > 5 || report.maxElbowErrorDegrees > 5) throw new InvalidDataException("Retargeted knee or elbow differs from original FBX by over five degrees");
            if (report.minimumShoeHeight < -0.001f) throw new InvalidDataException("Retargeted shoe vertices penetrate the floor");
        }
    }
}
