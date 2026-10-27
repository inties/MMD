// Exports the actual Unity humanoid poses for offline PMX rigid-body simulation.
// Run Export with tools/run_unity.ps1 -Method MmdStudio.Editor.PhysicsExchange.Export.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace MmdStudio.Editor
{
    public static class PhysicsExchange
    {
        [Serializable] class PoseHeader
        {
            public string[] bones;
            public int[] parents;
            public float[] rest;
            public int frames, fps;
        }

        // Matrices are relative to the character root so work placement never changes the simulation.
        public static void Export()
        {
            JointPoseValidation.Validate();
            WorkBuilder.Open();
            var player = UnityEngine.Object.FindObjectOfType<WorkPlayback>();
            var secondary = player.animator.GetComponent<BakedSecondaryMotion>();
            if (secondary) secondary.enabled = false;
            var work = JsonUtility.FromJson<WorkBuilder.Work>(File.ReadAllText(Environment.GetEnvironmentVariable("MMD_WORK")));
            var repository = Directory.GetParent(Application.dataPath).Parent.FullName;
            var directory = Path.Combine(repository, "tmp", "physics", work.id);
            Directory.CreateDirectory(directory);
            var bones = player.animator.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            var modelPath = work.models.Single(m => m.role == "character").output.Replace("UnityProject/", "");
            var reference = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            reference.GetComponent<Animator>().enabled = false;
            var referenceBones = reference.GetComponentsInChildren<Transform>().ToDictionary(t => t.name.Replace("(Clone)", ""));
            var rest = bones.SelectMany(b => Elements(reference.transform.worldToLocalMatrix * referenceBones[b.name].localToWorldMatrix)).ToArray();
            var header = new PoseHeader
            {
                bones = bones.Select(b => b.name).ToArray(),
                parents = bones.Select(b => Array.IndexOf(bones, b.parent)).ToArray(),
                rest = rest, frames = Mathf.RoundToInt(player.clip.length * player.fps) + 1, fps = player.fps
            };
            File.WriteAllText(Path.Combine(directory, "poses.json"), JsonUtility.ToJson(header));
            UnityEngine.Object.DestroyImmediate(reference);
            var animator = player.animator;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0);
            var initialPosition = animator.transform.position;
            var initialRotation = animator.transform.rotation;
            using (var writer = new BinaryWriter(File.Create(Path.Combine(directory, "poses.bin"))))
            {
                for (int frame = 0; frame < header.frames; frame++)
                {
                    animator.Play("Source motion", 0, frame / (player.fps * player.clip.length));
                    animator.Update(0);
                    animator.transform.SetPositionAndRotation(initialPosition, initialRotation);
                    foreach (var bone in bones)
                        foreach (var value in Elements(animator.transform.worldToLocalMatrix * bone.localToWorldMatrix)) writer.Write(value);
                }
            }
            Debug.Log("PHYSICS POSES EXPORTED: " + header.frames + " frames, " + bones.Length + " bones to " + directory);
        }

        static float[] Elements(Matrix4x4 matrix)
        {
            var result = new float[16];
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++) result[row * 4 + column] = matrix[row, column];
            return result;
        }

        // Compare actual skinned vertices with simulation on/off while requiring unaffected body vertices to stay fixed.
        public static void Validate()
        {
            WorkBuilder.Open();
            var player = UnityEngine.Object.FindObjectOfType<WorkPlayback>();
            var secondary = player.animator.GetComponent<BakedSecondaryMotion>();
            secondary.Load();
            if (secondary.FrameCount != Mathf.RoundToInt(player.clip.length * player.fps) + 1)
                throw new InvalidDataException("Physics cache does not cover the full source motion");
            var skin = player.animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var names = secondary.BoneNames.ToHashSet();
            int[] categories = skin.bones.Select(b =>
            {
                for (var parent = b; parent && parent != player.animator.transform; parent = parent.parent)
                    if (names.Contains(parent.name)) return Regex.IsMatch(parent.name, "Hair|髮|髪") ? 1 : 2;
                return 0;
            }).ToArray();
            var weights = skin.sharedMesh.boneWeights;
            var transforms = player.animator.GetComponentsInChildren<Transform>();
            var positions = transforms.Select(t => t.localPosition).ToArray();
            var rotations = transforms.Select(t => t.localRotation).ToArray();
            var beforeMesh = new Mesh();
            var afterMesh = new Mesh();
            var samples = new[] { 0, 80, 270, 500, 800, 1000, secondary.FrameCount - 1 };
            var results = new PoseDifference[samples.Length];
            for (int sample = 0; sample < samples.Length; sample++)
            {
                player.animator.Rebind();
                for (int i = 0; i < transforms.Length; i++) transforms[i].SetLocalPositionAndRotation(positions[i], rotations[i]);
                player.animator.Play("Source motion", 0, samples[sample] / (player.fps * player.clip.length));
                player.animator.Update(0);
                skin.BakeMesh(beforeMesh);
                var before = beforeMesh.vertices;
                secondary.Apply(samples[sample] / (float)player.fps);
                skin.BakeMesh(afterMesh);
                var after = afterMesh.vertices;
                var difference = new PoseDifference { frame = samples[sample] };
                for (int vertex = 0; vertex < before.Length; vertex++)
                {
                    var weight = weights[vertex];
                    var indices = new[] { weight.boneIndex0, weight.boneIndex1, weight.boneIndex2, weight.boneIndex3 };
                    var strengths = new[] { weight.weight0, weight.weight1, weight.weight2, weight.weight3 };
                    bool hair = false, cloth = false;
                    for (int slot = 0; slot < 4; slot++)
                        if (strengths[slot] > 0) { hair |= categories[indices[slot]] == 1; cloth |= categories[indices[slot]] == 2; }
                    float error = Vector3.Distance(before[vertex], after[vertex]);
                    if (hair) difference.hairMaxMeters = Mathf.Max(difference.hairMaxMeters, error);
                    if (cloth) difference.skirtMaxMeters = Mathf.Max(difference.skirtMaxMeters, error);
                    if (!hair && !cloth) difference.bodyMaxMeters = Mathf.Max(difference.bodyMaxMeters, error);
                }
                results[sample] = difference;
            }
            UnityEngine.Object.DestroyImmediate(beforeMesh);
            UnityEngine.Object.DestroyImmediate(afterMesh);
            var report = new PhysicsValidation { samples = results, frames = secondary.FrameCount, physicsBones = secondary.BoneCount };
            var repository = Directory.GetParent(Application.dataPath).Parent.FullName;
            File.WriteAllText(Path.Combine(repository, "tmp/physics/mesh-validation.json"), JsonUtility.ToJson(report, true));
            if (results.Max(r => r.bodyMaxMeters) > 0.00002f || results.Max(r => r.hairMaxMeters) < 0.0001f || results.Max(r => r.skirtMaxMeters) < 0.0001f)
                throw new InvalidDataException("Physics did not move both secondary regions, or moved unaffected body vertices");
            Debug.Log("PHYSICS MESH VERIFIED: " + JsonUtility.ToJson(report));
        }
        [Serializable] class PoseDifference { public int frame; public float hairMaxMeters, skirtMaxMeters, bodyMaxMeters; }
        [Serializable] class PhysicsValidation { public int frames, physicsBones; public PoseDifference[] samples; }
    }
}
