// Plays the source humanoid clip; --capture records deterministic frames through the normal render loop.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HSR.NPRShader;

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
            bool ssrEnabled = Array.IndexOf(arguments, "--ssr-off") < 0;
            foreach (var volume in FindObjectsOfType<Volume>())
                if (volume.sharedProfile.TryGet<ScreenSpaceReflection>(out var ssr)) ssr.state.Override(ssrEnabled ? ScreenSpaceReflection.State.Enabled : ScreenSpaceReflection.State.Disabled);
            // Capture overrides keep comparison images on the same scene and animation sample.
            int widthIndex = Array.IndexOf(arguments, "--width");
            if (widthIndex >= 0) width = int.Parse(arguments[widthIndex + 1]);
            int heightIndex = Array.IndexOf(arguments, "--height");
            if (heightIndex >= 0) height = int.Parse(arguments[heightIndex + 1]);
            var stage = GameObject.Find("Train carriage").transform;
            int scaleIndex = Array.IndexOf(arguments, "--stage-scale");
            if (scaleIndex >= 0) stage.localScale = Vector3.one * float.Parse(arguments[scaleIndex + 1], System.Globalization.CultureInfo.InvariantCulture);
            if (Array.IndexOf(arguments, "--face-camera") >= 0)
            {
                outputCamera.transform.position = new Vector3(0.28f, 1.49f, 0.45f);
                outputCamera.transform.LookAt(new Vector3(0.28f, 1.49f, 0));
            }
            if (Array.IndexOf(arguments, "--scene-camera") >= 0)
            {
                outputCamera.transform.position = new Vector3(0, 1.25f, -3.3f);
                outputCamera.transform.LookAt(new Vector3(0, 2, 2.5f));
            }
            if (Array.IndexOf(arguments, "--ssr-camera") >= 0)
            {
                outputCamera.transform.position = new Vector3(0, 1.5f, 6);
                outputCamera.transform.rotation = Quaternion.Euler(15, 180, 0);
                outputCamera.fieldOfView = 80;
            }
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
            // SingleCameraRequest bypasses URP's normal per-frame Volume update in hidden players.
            VolumeManager.instance.Update(outputCamera.transform, outputCamera.GetUniversalAdditionalCameraData().volumeLayerMask);
            animator.speed = 0;
            Time.captureFramerate = fps;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 4 };
            target.Create();
            var readback = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            readback.Create();
            outputCamera.targetTexture = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var clock = Stopwatch.StartNew();
            var initialPosition = animator.transform.position;
            var initialRotation = animator.transform.rotation;
            var secondary = animator.GetComponent<BakedSecondaryMotion>();
            var characterRendering = animator.GetComponent<StarRailCharacterRenderingController>();
            for (int frame = 0; frame < count; frame++)
            {
                animator.Play("Source motion", 0, (startFrame + frame) / (fps * clip.length));
                animator.Update(0);
                // Absolute samples avoid accumulating root deltas when seeking to a normalized time.
                animator.transform.SetPositionAndRotation(initialPosition, initialRotation);
                if (secondary && secondary.isActiveAndEnabled) secondary.Apply((startFrame + frame) / (float)fps);
                // Explicit samples run after Update; refresh head axes before the single-frame render.
                if (characterRendering) characterRendering.UpdateRendererList();
                yield return new WaitForEndOfFrame();
                // Two fixed-pose requests initialize first-frame depth/GBuffer resources before readback.
                if (frame == 0)
                    for (int warmup = 0; warmup < 2; warmup++)
                    {
                        RenderPipeline.SubmitRenderRequest(outputCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                        yield return new WaitForEndOfFrame();
                    }
                // Hidden Windows players may skip native cameras; an explicit SRP request guarantees a completed GPU render.
                RenderPipeline.SubmitRenderRequest(outputCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                // Keep HDR through Bloom/tonemapping, then encode linear output into the PNG's sRGB bytes.
                bool previousSrgbWrite = GL.sRGBWrite;
                GL.sRGBWrite = true;
                Graphics.Blit(target, readback);
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.active = readback;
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
                physicsEnabled = secondary && secondary.isActiveAndEnabled, physicsBones = secondary ? secondary.BoneCount : 0,
                ssrEnabled = VolumeManager.instance.stack.GetComponent<ScreenSpaceReflection>().IsActive(),
                bloomIntensity = VolumeManager.instance.stack.GetComponent<Bloom>().intensity.value,
                toneMapping = VolumeManager.instance.stack.GetComponent<Tonemapping>().mode.value.ToString(),
                renderTargetGraphicsFormat = target.graphicsFormat.ToString(), pngReadbackSrgb = readback.sRGB,
                warmupRenderRequests = 2,
                stageScale = stage.localScale.x, cameraPosition = outputCamera.transform.position,
                cameraEulerAngles = outputCamera.transform.eulerAngles, cameraFieldOfView = outputCamera.fieldOfView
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
            public bool ssrEnabled;
            public float bloomIntensity;
            public string toneMapping, renderTargetGraphicsFormat;
            public bool pngReadbackSrgb;
            public int warmupRenderRequests;
            public int physicsBones;
            public float stageScale, cameraFieldOfView;
            public Vector3 cameraPosition, cameraEulerAngles;
        }
    }
}
