// Plays the source humanoid clip; --capture records deterministic frames through the normal render loop.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MmdStudio
{
    public class WorkPlayback : MonoBehaviour
    {
        public Animator animator;
        public AnimationClip clip;
        public Camera outputCamera;
        public int width = 1920, height = 1080, fps = 30;
        public string outputDirectory;
        int renderedFrames;

        void OnEnable() => RenderPipelineManager.endCameraRendering += CameraFinished;
        void OnDisable() => RenderPipelineManager.endCameraRendering -= CameraFinished;
        void CameraFinished(ScriptableRenderContext context, Camera camera)
        {
            if (camera == outputCamera) renderedFrames++;
        }

        // Sampling occurs once per rendered frame so skinning caches cannot retain a previous pose.
        IEnumerator Start()
        {
            Application.runInBackground = true;
            var arguments = Environment.GetCommandLineArgs();
            if (Array.IndexOf(arguments, "--capture") < 0) yield break;
            int count = Mathf.RoundToInt(clip.length * fps) + 1;
            int startIndex = Array.IndexOf(arguments, "--start-frame");
            int startFrame = startIndex >= 0 ? int.Parse(arguments[startIndex + 1]) : 0;
            count -= startFrame;
            int countIndex = Array.IndexOf(arguments, "--frames");
            if (countIndex >= 0) count = Mathf.Min(count, int.Parse(arguments[countIndex + 1]));
            int directoryIndex = Array.IndexOf(arguments, "--output");
            if (directoryIndex >= 0) outputDirectory = arguments[directoryIndex + 1];
            if (Directory.Exists(outputDirectory)) throw new IOException("Use a new capture output directory: " + outputDirectory);
            Directory.CreateDirectory(outputDirectory);
            animator.speed = 0;
            Time.captureFramerate = fps;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            target.Create();
            outputCamera.targetTexture = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var clock = Stopwatch.StartNew();
            var initialPosition = animator.transform.position;
            var initialRotation = animator.transform.rotation;
            var secondary = animator.GetComponent<BakedSecondaryMotion>();
            for (int frame = 0; frame < count; frame++)
            {
                animator.Play("Source motion", 0, (startFrame + frame) / (fps * clip.length));
                animator.Update(0);
                // Absolute samples avoid accumulating root deltas when seeking to a normalized time.
                animator.transform.SetPositionAndRotation(initialPosition, initialRotation);
                if (secondary && secondary.isActiveAndEnabled) secondary.Apply((startFrame + frame) / (float)fps);
                yield return new WaitForEndOfFrame();
                // Hidden Windows players may skip native cameras; an explicit SRP request guarantees a completed GPU render.
                RenderPipeline.SubmitRenderRequest(outputCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply(false);
                File.WriteAllBytes(Path.Combine(outputDirectory, frame.ToString("D6") + ".png"), image.EncodeToPNG());
                RenderTexture.active = null;
            }
            clock.Stop();
            if (renderedFrames < count) throw new InvalidOperationException("Missing completed camera callbacks");
            File.WriteAllText(Path.Combine(outputDirectory, "capture.json"), JsonUtility.ToJson(new CaptureReport
            {
                complete = true, frames = count, startFrame = startFrame, width = width, height = height, encodedFps = fps,
                sourceDuration = clip.length, elapsedSeconds = clock.Elapsed.TotalSeconds,
                recordingFramesPerSecond = count / clock.Elapsed.TotalSeconds, cameraCallbacks = renderedFrames,
                independentGpuMilliseconds = "unavailable", displayFramesPerSecond = "not measured",
                physicsEnabled = secondary && secondary.isActiveAndEnabled, physicsBones = secondary ? secondary.BoneCount : 0
            }, true));
            Application.Quit();
        }
        [Serializable] class CaptureReport
        {
            public bool complete;
            public int frames, startFrame, width, height, encodedFps, cameraCallbacks;
            public float sourceDuration;
            public double elapsedSeconds, recordingFramesPerSecond;
            public string independentGpuMilliseconds, displayFramesPerSecond;
            public bool physicsEnabled;
            public int physicsBones;
        }
    }
}
