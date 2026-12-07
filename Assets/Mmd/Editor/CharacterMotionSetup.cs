// Retargets only the two short source cycles, then builds an isolated local controller.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MmdStudio.Editor
{
    public static class CharacterMotionSetup
    {
        public const string Folder = "Assets/LocalOnly/march7th-train/locomotion";
        public const string ControllerPath = Folder + "/Locomotion.controller";

        public static RuntimeAnimatorController PrepareLocalMotions()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var preview = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Motion retarget source");
            SceneManager.MoveGameObjectToScene(root, preview);
            Avatar avatar = null;
            try
            {
                var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/source/Fbx_Maid_Mar_7th.fbx"), root.transform);
                model.name = "Player_Maid_Mar_7th_00";
                RestoreBindPose(model);
                var transforms = root.GetComponentsInChildren<Transform>();
                var bones = transforms.ToDictionary(t => t.name);
                var mapping = new Dictionary<string, string> {
                    {"Hips", "Root_M"}, {"Spine", "Spine1_M"}, {"Chest", "Spine2_M"},
                    {"UpperChest", "Chest_M"}, {"Neck", "Neck_M"}, {"Head", "Head_M"}
                };
                foreach (string side in new[] {"Left", "Right"})
                {
                    string suffix = side == "Left" ? "_L" : "_R";
                    string[] human = {"UpperLeg", "LowerLeg", "Foot", "Toes", "Shoulder", "UpperArm", "LowerArm", "Hand"};
                    string[] source = {"Hip", "Knee", "Ankle", "Toes", "Scapula", "Shoulder", "Elbow", "Wrist"};
                    for (int i = 0; i < human.Length; i++) mapping[side + human[i]] = source[i] + suffix;
                    foreach (string finger in new[] {"Thumb", "Index", "Middle", "Ring", "Little"})
                        for (int joint = 1; joint <= 3; joint++)
                        {
                            string bone = (finger == "Little" ? "Pinky" : finger) + "Finger" + joint + suffix;
                            if (bones.ContainsKey(bone)) mapping[side + finger + new[] {"Proximal", "Intermediate", "Distal"}[joint - 1]] = bone;
                        }
                    var upper = bones[mapping[side + "UpperArm"]];
                    var lower = bones[mapping[side + "LowerArm"]];
                    var hand = bones[mapping[side + "Hand"]];
                    var outward = root.transform.right * Mathf.Sign(root.transform.InverseTransformPoint(upper.position).x);
                    upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, outward) * upper.rotation;
                    lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, outward) * lower.rotation;
                    var hip = bones[mapping[side + "UpperLeg"]];
                    var knee = bones[mapping[side + "LowerLeg"]];
                    var foot = bones[mapping[side + "Foot"]];
                    hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, -root.transform.up) * hip.rotation;
                    knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, -root.transform.up) * knee.rotation;
                }
                avatar = AvatarBuilder.BuildHumanAvatar(root, new HumanDescription {
                    human = mapping.Select(m => new HumanBone {humanName = m.Key, boneName = m.Value, limit = new HumanLimit {useDefaultValues = true}}).ToArray(),
                    skeleton = transforms.Select(t => new SkeletonBone {name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale}).ToArray(),
                    upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                    armStretch = 0, legStretch = 0, hasTranslationDoF = false
                });
                if (!avatar.isValid || !avatar.isHuman) throw new InvalidOperationException("Source skeleton did not produce a valid humanoid avatar.");
                using (var handler = new HumanPoseHandler(avatar, root.transform))
                    foreach (string name in new[] {"Walk", "Run"})
                        RetargetCycle(root, handler, name, clock);
            }
            finally
            {
                if (avatar) UnityEngine.Object.DestroyImmediate(avatar);
                EditorSceneManager.ClosePreviewScene(preview);
            }
            var sourceDance = AssetDatabase.LoadAllAssetsAtPath("Assets/LocalOnly/march7th-train/source/motion/export.fbx")
                .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            var dance = UnityEngine.Object.Instantiate(sourceDance);
            dance.name = "Source motion";
            var danceSettings = AnimationUtility.GetAnimationClipSettings(dance);
            danceSettings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(dance, danceSettings);
            SaveClip(dance, Folder + "/Dance.anim");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var stateMachine = controller.layers[0].stateMachine;
            foreach (string name in new[] {"Source motion", "Walk", "Run"})
            {
                var state = stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? stateMachine.AddState(name);
                state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/" + (name == "Source motion" ? "Dance" : name) + ".anim");
                state.iKOnFeet = false;
                state.writeDefaultValues = true;
                if (name == "Source motion") stateMachine.defaultState = state;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        static void RestoreBindPose(GameObject model)
        {
            var matrices = new Dictionary<Transform, Matrix4x4>();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var binds = skin.sharedMesh.bindposes;
                for (int i = 0; i < skin.bones.Length; i++)
                    if (skin.bones[i]) matrices[skin.bones[i]] = skin.transform.localToWorldMatrix * binds[i].inverse;
            }
            foreach (var bone in model.GetComponentsInChildren<Transform>())
                if (matrices.TryGetValue(bone, out var matrix)) bone.SetPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
        }

        static void RetargetCycle(GameObject root, HumanPoseHandler handler, string name, System.Diagnostics.Stopwatch clock)
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/source/Avatar_Maid_Adv_Ani_" + name + ".anim");
            if (!source || source.length <= 0 || source.length > 3f) throw new InvalidOperationException("Expected a short locomotion cycle: " + name);
            int intervals = Mathf.CeilToInt(source.length * 60f);
            var curves = Enumerable.Range(0, HumanTrait.MuscleCount + 7).Select(_ => new AnimationCurve()).ToArray();
            var poses = new HumanPose[intervals + 1];
            for (int frame = 0; frame <= intervals; frame++)
            {
                if (clock.Elapsed.TotalSeconds > 5) throw new OperationCanceledException("Short-cycle retarget exceeded the five-second budget.");
                source.SampleAnimation(root, source.length * frame / intervals);
                handler.GetHumanPose(ref poses[frame]);
            }
            Vector3 start = poses[0].bodyPosition, end = poses[intervals].bodyPosition;
            for (int frame = 0; frame <= intervals; frame++)
            {
                float time = source.length * frame / intervals;
                var pose = poses[frame];
                var travel = Vector3.Lerp(start, end, frame / (float)intervals);
                var position = new Vector3(pose.bodyPosition.x - travel.x, pose.bodyPosition.y, pose.bodyPosition.z - travel.z);
                for (int muscle = 0; muscle < HumanTrait.MuscleCount; muscle++) curves[muscle].AddKey(time, pose.muscles[muscle]);
                float[] body = {position.x, position.y, position.z, pose.bodyRotation.x, pose.bodyRotation.y, pose.bodyRotation.z, pose.bodyRotation.w};
                for (int i = 0; i < body.Length; i++) curves[HumanTrait.MuscleCount + i].AddKey(time, body[i]);
            }
            var clip = new AnimationClip {name = name, frameRate = 60f};
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string property = HumanTrait.MuscleName[i];
                foreach (string side in new[] {"Left", "Right"})
                    foreach (string finger in new[] {"Thumb", "Index", "Middle", "Ring", "Little"})
                        property = property.Replace(side + " " + finger + " ", side + "Hand." + finger + ".");
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property), curves[i]);
            }
            string[] bodyProperties = {"RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w"};
            for (int i = 0; i < bodyProperties.Length; i++)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), bodyProperties[i]), curves[HumanTrait.MuscleCount + i]);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.loopBlend = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            clip.EnsureQuaternionContinuity();
            SaveClip(clip, Folder + "/" + name + ".anim");
        }

        static void SaveClip(AnimationClip clip, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!existing) AssetDatabase.CreateAsset(clip, path);
            else
            {
                EditorUtility.CopySerialized(clip, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        public static CharacterMotionStateMachine Configure(Animator animator, MonoBehaviour movement = null)
        {
            var motion = animator.GetComponent<CharacterMotionStateMachine>() ?? animator.gameObject.AddComponent<CharacterMotionStateMachine>();
            motion.enabled = false;
            motion.animator = animator;
            motion.controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            motion.movement = movement;
            motion.enabled = true;
            return motion;
        }
    }
}

