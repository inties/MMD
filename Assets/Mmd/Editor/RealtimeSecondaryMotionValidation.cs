// A small, synchronous pose test. It uses a disposable preview scene and never saves Work.unity.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MmdStudio.Editor
{
    public static class RealtimeSecondaryMotionValidation
    {
        [Serializable]
        public sealed class BakedBreastReport
        {
            public bool complete, passed, finite = true, cachePoseUnchanged = true, cacheEnabled, modeHandoff;
            public int frames, cachedBones, realtimeHairBones, realtimeSkirtBones, realtimeBreastBones;
            public float peakLeft, peakRight, settledLeft, settledRight, settledTipStep, maxCachePositionError, maxCacheRotationError;
            public double elapsedSeconds;
        }

        // Baked hair/cloth must remain bit-for-bit owned by the cache while six uncached breast bones respond.
        public static BakedBreastReport RunBakedBreasts(Animator source, AnimationClip dance)
        {
            var clock = Stopwatch.StartNew();
            var report = new BakedBreastReport();
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject clone = null;
            AnimatorOverrideController controller = null;
            try
            {
                clone = Object.Instantiate(source.gameObject);
                SceneManager.MoveGameObjectToScene(clone, scene);
                clone.hideFlags = HideFlags.HideAndDontSave;
                foreach (var component in clone.GetComponentsInChildren<MonoBehaviour>()) component.enabled = false;
                var animator = clone.GetComponent<Animator>();
                animator.enabled = true; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var solver = clone.GetComponent<RealtimeSecondaryMotion>() ?? clone.AddComponent<RealtimeSecondaryMotion>();
                solver.animator = animator; solver.baked = clone.GetComponent<BakedSecondaryMotion>();
                solver.Initialize(); solver.SetMode(SecondaryMotionMode.Baked);
                solver.baked.Load();
                var cachedNames = new HashSet<string>(solver.baked.BoneNames);
                var cached = clone.GetComponentsInChildren<Transform>().Where(t => cachedNames.Contains(t.name)).ToArray();
                var positions = new Vector3[cached.Length]; var rotations = new Quaternion[cached.Length];
                var probes = clone.GetComponentsInChildren<Transform>().Where(t => t.name == "\u5de6\u80f8\u5148" || t.name == "\u53f3\u80f8\u5148").ToArray();
                var previous = new Vector3[probes.Length];
                controller = new AnimatorOverrideController(animator.runtimeAnimatorController);
                controller.ApplyOverrides(controller.animationClips.Select(c => new KeyValuePair<AnimationClip, AnimationClip>(c, dance)).ToList());
                animator.runtimeAnimatorController = controller;
                animator.Rebind(); animator.Update(0);
                int state = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
                var start = clone.transform.position;
                for (int frame = 0; frame < 120 && clock.Elapsed.TotalSeconds < 5; frame++)
                {
                    float time = frame / 60f, sample = Mathf.Min(time, 0.75f);
                    solver.PrepareAnimationPose();
                    animator.Play(state, 0, sample / dance.length); animator.Update(0);
                    clone.transform.position = start + Vector3.forward * (Mathf.Clamp(time - 0.25f, 0, 0.5f) * 1.2f);
                    solver.baked.Apply(sample);
                    for (int i = 0; i < cached.Length; i++) { positions[i] = cached[i].localPosition; rotations[i] = cached[i].localRotation; }
                    solver.StepAfterAnimation(1f / 60f);
                    var d = solver.Inspect();
                    report.finite &= d.finite;
                    report.realtimeHairBones = d.hairBones; report.realtimeSkirtBones = d.skirtBones; report.realtimeBreastBones = d.breastBones;
                    report.peakLeft = Mathf.Max(report.peakLeft, d.leftBreastOffset); report.peakRight = Mathf.Max(report.peakRight, d.rightBreastOffset);
                    if (time > 1.8f)
                    {
                        report.settledLeft = Mathf.Max(report.settledLeft, d.leftBreastOffset); report.settledRight = Mathf.Max(report.settledRight, d.rightBreastOffset);
                        for (int i = 0; i < probes.Length; i++) report.settledTipStep = Mathf.Max(report.settledTipStep, Vector3.Distance(previous[i], probes[i].position));
                    }
                    for (int i = 0; i < probes.Length; i++) previous[i] = probes[i].position;
                    for (int i = 0; i < cached.Length; i++)
                    {
                        report.maxCachePositionError = Mathf.Max(report.maxCachePositionError, Vector3.Distance(positions[i], cached[i].localPosition));
                        var q = cached[i].localRotation; var r = rotations[i];
                        report.maxCacheRotationError = Mathf.Max(report.maxCacheRotationError, new Vector4(q.x - r.x, q.y - r.y, q.z - r.z, q.w - r.w).magnitude);
                    }
                    report.frames++;
                }
                report.cachedBones = cached.Length;
                report.complete = report.frames == 120;
                report.cachePoseUnchanged = report.maxCachePositionError < 0.000001f && report.maxCacheRotationError < 0.000001f;
                report.cacheEnabled = solver.baked.enabled && !solver.baked.Suspended;
                solver.SetMode(SecondaryMotionMode.Realtime);
                report.modeHandoff = solver.baked.Suspended && !solver.baked.enabled;
                solver.SetMode(SecondaryMotionMode.Baked);
                report.modeHandoff &= solver.baked.enabled && !solver.baked.Suspended;
                report.passed = report.complete && report.finite && report.cachePoseUnchanged && report.cacheEnabled && report.modeHandoff
                    && solver.BreastOverlayAvailable && report.cachedBones == 223 && report.realtimeHairBones == 0 && report.realtimeSkirtBones == 0 && report.realtimeBreastBones == 6
                    && report.peakLeft > 0.0001f && report.peakRight > 0.0001f && report.settledLeft < report.peakLeft * 0.6f + 0.001f
                    && report.settledRight < report.peakRight * 0.6f + 0.001f && report.settledTipStep < 0.001f;
            }
            finally
            {
                if (clone) Object.DestroyImmediate(clone);
                if (controller) Object.DestroyImmediate(controller);
                EditorSceneManager.ClosePreviewScene(scene);
                clock.Stop(); report.elapsedSeconds = clock.Elapsed.TotalSeconds;
            }
            return report;
        }

        [Serializable]
        public sealed class Report
        {
            public bool complete, passed, finite = true, cacheGuard, animationRelease, cacheRestored, modeHandoff;
            public int frames, horizontalLinks, hairBones, skirtBones, breastBones, resets;
            public double elapsedSeconds;
            public float peakHair, peakSkirt, peakLeftBreast, peakRightBreast;
            public float settledHair, settledSkirt, settledLeftBreast, settledRightBreast;
            public float maxBodyPenetration, maxHorizontalStrain, maxTipStep;
            public string walkClip, runClip, limitation = "Bone-tip capsule collision; no full-mesh or self-collision guarantee.";
        }

        // Supply the same walk/run clips used by the runtime state machine. No bake, build or long play session.
        public static Report Run(Animator source, AnimationClip walk, AnimationClip run)
        {
            if (!source || !walk || !run) throw new ArgumentException("Source Animator and both locomotion clips are required.");
            var clock = Stopwatch.StartNew();
            var report = new Report { walkClip = walk.name, runClip = run.name };
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject clone = null;
            AnimatorOverrideController controller = null;
            try
            {
                clone = Object.Instantiate(source.gameObject);
                clone.name = "Secondary motion validation (temporary)";
                SceneManager.MoveGameObjectToScene(clone, scene);
                clone.hideFlags = HideFlags.HideAndDontSave;
                foreach (var component in clone.GetComponentsInChildren<MonoBehaviour>()) component.enabled = false;
                var animator = clone.GetComponent<Animator>();
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var solver = clone.GetComponent<RealtimeSecondaryMotion>() ?? clone.AddComponent<RealtimeSecondaryMotion>();
                solver.animator = animator;
                solver.baked = clone.GetComponent<BakedSecondaryMotion>();
                solver.Initialize();
                solver.SetMode(SecondaryMotionMode.Realtime);
                controller = new AnimatorOverrideController(animator.runtimeAnimatorController);
                var originals = controller.animationClips;
                animator.runtimeAnimatorController = controller;
                animator.Rebind();
                animator.Update(0);
                int state = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
                var initialPosition = clone.transform.position;
                var initialRotation = clone.transform.rotation;
                var probes = clone.GetComponentsInChildren<Transform>().Where(t => t.name == "bHairL_3" || t.name == "skirt_5_0" || t.name == "\u5de6\u80f8\u5148" || t.name == "\u53f3\u80f8\u5148").ToArray();
                var previous = new Vector3[probes.Length];
                AnimationClip active = null;
                const float dt = 1f / 60f;
                // 0.25s warmup, 0.75s walk, 0.75s run + turn, 1.5s held-pose rebound.
                for (int frame = 0; frame < 195; frame++)
                {
                    if (clock.Elapsed.TotalSeconds > 5) break;
                    float time = frame * dt;
                    bool running = time >= 1f;
                    var clip = running ? run : walk;
                    if (active != clip)
                    {
                        controller.ApplyOverrides(originals.Select(c => new KeyValuePair<AnimationClip, AnimationClip>(c, clip)).ToList());
                        active = clip;
                    }
                    solver.PrepareAnimationPose();
                    float sampleTime = Mathf.Min(Mathf.Max(time - 0.25f, 0), 1.5f);
                    animator.Play(state, 0, sampleTime / clip.length);
                    animator.Update(0);
                    float distance = Mathf.Clamp(time - 0.25f, 0, 0.75f) * 1.2f + Mathf.Clamp(time - 1f, 0, 0.75f) * 2.4f;
                    float yaw = Mathf.Clamp01((time - 1f) / 0.75f) * 55f;
                    clone.transform.SetPositionAndRotation(initialPosition + initialRotation * new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * 0.25f, 0, distance), initialRotation * Quaternion.Euler(0, yaw, 0));
                    solver.StepAfterAnimation(dt);
                    var d = solver.Inspect();
                    report.finite &= d.finite;
                    report.horizontalLinks = d.horizontalLinks; report.hairBones = d.hairBones; report.skirtBones = d.skirtBones; report.breastBones = d.breastBones; report.resets = d.resets;
                    report.maxBodyPenetration = Mathf.Max(report.maxBodyPenetration, d.maxBodyPenetration);
                    report.maxHorizontalStrain = Mathf.Max(report.maxHorizontalStrain, d.maxHorizontalStrain);
                    if (time >= 0.25f && time < 1.8f)
                    {
                        report.peakHair = Mathf.Max(report.peakHair, d.hairOffset); report.peakSkirt = Mathf.Max(report.peakSkirt, d.skirtOffset);
                        report.peakLeftBreast = Mathf.Max(report.peakLeftBreast, d.leftBreastOffset); report.peakRightBreast = Mathf.Max(report.peakRightBreast, d.rightBreastOffset);
                    }
                    if (time > 3f)
                    {
                        report.settledHair = Mathf.Max(report.settledHair, d.hairOffset); report.settledSkirt = Mathf.Max(report.settledSkirt, d.skirtOffset);
                        report.settledLeftBreast = Mathf.Max(report.settledLeftBreast, d.leftBreastOffset); report.settledRightBreast = Mathf.Max(report.settledRightBreast, d.rightBreastOffset);
                    }
                    if (frame > 0 && time > 1.85f)
                        for (int i = 0; i < probes.Length; i++) report.maxTipStep = Mathf.Max(report.maxTipStep, Vector3.Distance(previous[i], probes[i].position));
                    for (int i = 0; i < probes.Length; i++) previous[i] = probes[i].position;
                    report.frames++;
                }
                report.complete = report.frames == 195;
                // An explicit cache sample must not overwrite realtime's bones, even when called directly.
                var bones = clone.GetComponentsInChildren<Transform>();
                var positions = bones.Select(t => t.localPosition).ToArray(); var rotations = bones.Select(t => t.localRotation).ToArray();
                if (solver.baked) solver.baked.Apply(0.5f);
                report.cacheGuard = !solver.baked || (solver.baked.Suspended && !solver.baked.enabled && bones.Select((t, i) => Vector3.Distance(t.localPosition, positions[i]) < 0.000001f && Quaternion.Angle(t.localRotation, rotations[i]) < 0.001f).All(v => v));
                solver.SetMode(SecondaryMotionMode.Animation);
                var releasedPositions = bones.Select(t => t.localPosition).ToArray(); var releasedRotations = bones.Select(t => t.localRotation).ToArray();
                solver.StepAfterAnimation(dt);
                report.animationRelease = bones.Select((t, i) => Vector3.Distance(t.localPosition, releasedPositions[i]) < 0.000001f && Quaternion.Angle(t.localRotation, releasedRotations[i]) < 0.001f).All(v => v);
                solver.SetMode(SecondaryMotionMode.Baked);
                report.cacheRestored = solver.baked && solver.baked.enabled && !solver.baked.Suspended;
                if (solver.baked) solver.baked.Apply(0.5f);
                solver.SetMode(SecondaryMotionMode.Realtime);
                solver.NotifyAnimationDiscontinuity();
                solver.PrepareAnimationPose();
                animator.Play(state, 0, 0); animator.Update(0); solver.StepAfterAnimation(dt);
                report.modeHandoff = solver.Inspect().finite && solver.Mode == SecondaryMotionMode.Realtime && solver.baked && solver.baked.Suspended && !solver.baked.enabled;
                report.passed = report.complete && report.finite && report.cacheGuard && report.animationRelease && report.cacheRestored && report.modeHandoff
                    && report.horizontalLinks == 144 && report.hairBones > 0 && report.breastBones == 6 && report.skirtBones == 144
                    && report.peakHair > 0.0001f && report.peakSkirt > 0.0001f && report.peakLeftBreast > 0.0001f && report.peakRightBreast > 0.0001f
                    && report.settledHair < report.peakHair * 0.6f + 0.003f && report.settledSkirt < report.peakSkirt * 0.6f + 0.003f
                    && report.settledLeftBreast < report.peakLeftBreast * 0.6f + 0.001f && report.settledRightBreast < report.peakRightBreast * 0.6f + 0.001f
                    && report.maxTipStep < 0.01f && report.maxBodyPenetration < 0.015f && report.maxHorizontalStrain < 0.65f;
            }
            finally
            {
                if (clone) Object.DestroyImmediate(clone);
                if (controller) Object.DestroyImmediate(controller);
                EditorSceneManager.ClosePreviewScene(scene);
                clock.Stop();
                report.elapsedSeconds = clock.Elapsed.TotalSeconds;
            }
            return report;
        }
    }
}
