// Builds a configured local MMD work: URP assets, material bindings, humanoid avatars and scene.
// Invoke MmdStudio.Editor.WorkBuilder.Build with MMD_WORK pointing to the work JSON.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MmdStudio;

namespace MmdStudio.Editor
{
    public static class WorkBuilder
    {
        [Serializable] public class Model { public string role, source, output; }
        [Serializable] public class Mapping { public string human, bone; }
        [Serializable] public class PhysicsSettings { public string cache; }
        [Serializable] public class Work
        {
            public string id, motion;
            public Model[] models;
            public Mapping[] characterBones, motionBones;
            public int width = 1920, height = 1080, fps = 30;
            public float stageScale = 1;
            public Vector3 characterPosition, cameraPosition, cameraTarget;
            public PhysicsSettings physics;
        }
        [Serializable] public class MaterialInfo { public string name, texture; public float[] color; public bool doubleSided; }
        [Serializable] public class ModelInfo { public MaterialInfo[] materials; }
        [Serializable] public class ReferenceBone { public string name; public float[] rest, initial; }
        [Serializable] public class RigReference { public ReferenceBone[] reference; }
        static string Asset(string path) => path.Replace("UnityProject/", "");

        // Open the configured generated scene without starting a build or entering play mode.
        public static void Open()
        {
            var work = JsonUtility.FromJson<Work>(File.ReadAllText(Environment.GetEnvironmentVariable("MMD_WORK")));
            EditorSceneManager.OpenScene("Assets/LocalOnly/" + work.id + "/generated/Work.unity");
        }

        // Mesh bind matrices and the FBX rest skeleton define reference poses independently of animation frame zero.
        static void RestoreBindPose(GameObject model, string path)
        {
            var transforms = model.GetComponentsInChildren<Transform>();
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var matrices = new System.Collections.Generic.Dictionary<Transform, Matrix4x4>();
            if (skin)
            {
                var binds = skin.sharedMesh.bindposes;
                for (int i = 0; i < skin.bones.Length; i++) matrices[skin.bones[i]] = skin.transform.localToWorldMatrix * binds[i].inverse;
            }
            else
            {
                var data = JsonUtility.FromJson<RigReference>(File.ReadAllText(Path.ChangeExtension(path, ".json")));
                var bones = transforms.ToDictionary(t => t.name.Replace("(Clone)", ""));
                var xx = Matrix4x4.zero;
                var yx = Matrix4x4.zero;
                foreach (var bone in data.reference.Where(b => bones.ContainsKey(b.name)))
                {
                    var x = new Vector4(bone.initial[3], bone.initial[7], bone.initial[11], 1);
                    var point = model.transform.InverseTransformPoint(bones[bone.name].position);
                    var y = new Vector4(point.x, point.y, point.z, 1);
                    for (int row = 0; row < 4; row++)
                        for (int column = 0; column < 4; column++) { xx[row, column] += x[row] * x[column]; yx[row, column] += y[row] * x[column]; }
                }
                var basis = yx * xx.inverse;
                basis.SetRow(3, new Vector4(0, 0, 0, 1));
                Matrix4x4 Matrix(float[] values)
                {
                    var matrix = new Matrix4x4();
                    for (int row = 0; row < 4; row++)
                        for (int column = 0; column < 4; column++) matrix[row, column] = values[row * 4 + column];
                    return matrix;
                }
                float error = 0;
                foreach (var bone in data.reference.Where(b => bones.ContainsKey(b.name)))
                {
                    var transform = bones[bone.name];
                    var initial = Matrix(bone.initial);
                    error = Mathf.Max(error, Vector3.Distance(basis.MultiplyPoint3x4(initial.GetColumn(3)), model.transform.InverseTransformPoint(transform.position)));
                    var delta = basis * Matrix(bone.rest) * initial.inverse * basis.inverse;
                    matrices[transform] = model.transform.localToWorldMatrix * delta * model.transform.worldToLocalMatrix * transform.localToWorldMatrix;
                }
                if (error > 0.00002f) throw new Exception("FBX rest reference coordinate mismatch: " + error + " meters");
            }
            foreach (var transform in transforms)
                if (matrices.TryGetValue(transform, out var matrix)) transform.SetPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
        }

        // Canonical straight limbs prevent reference flexion from becoming a fixed offset in humanoid muscle curves.
        static void ConfigureRig(string path, Mapping[] mapping)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.importBlendShapes = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            RestoreBindPose(model, path);
            var transforms = model.GetComponentsInChildren<Transform>();
            Transform Bone(string human) => transforms.Single(t => t.name == mapping.Single(m => m.human == human).bone);
            foreach (var side in new[] { "Left", "Right" })
            {
                var upper = Bone(side + "UpperArm");
                var lower = Bone(side + "LowerArm");
                var hand = Bone(side + "Hand");
                var direction = model.transform.right * Mathf.Sign(model.transform.InverseTransformPoint(upper.position).x);
                upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, direction) * upper.rotation;
                lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, direction) * lower.rotation;
                var hip = Bone(side + "UpperLeg");
                var knee = Bone(side + "LowerLeg");
                var foot = Bone(side + "Foot");
                hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, -model.transform.up) * hip.rotation;
                knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, -model.transform.up) * knee.rotation;
            }
            var description = new HumanDescription
            {
                human = mapping.Select(m => new HumanBone { humanName = m.human, boneName = m.bone, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = transforms.Select(t => new SkeletonBone { name = t.name == model.name ? model.name.Replace("(Clone)", "") : t.name,
                    position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0, legStretch = 0, feetSpacing = 0, hasTranslationDoF = false
            };
            UnityEngine.Object.DestroyImmediate(model);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = description;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().Single();
            if (!avatar.isValid || !avatar.isHuman) throw new Exception("Invalid humanoid avatar: " + path);
        }

        // Explicit PMX texture bindings avoid FBX material-name searches and lost source UVs.
        static void BindMaterials(GameObject instance, string modelPath, string directory, bool character)
        {
            var info = JsonUtility.FromJson<ModelInfo>(File.ReadAllText(Path.ChangeExtension(modelPath, ".json")));
            var materials = info.materials.ToDictionary(m => m.name, m =>
            {
                var shader = Shader.Find(character ? StarRailMaterials.ShaderName(m) : "Universal Render Pipeline/Lit");
                var material = new Material(shader) { name = m.name };
                if (character)
                {
                    StarRailMaterials.Configure(material, m, instance, directory);
                }
                else
                {
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Asset(m.texture)));
                    material.SetColor("_BaseColor", new Color(m.color[0], m.color[1], m.color[2], m.color[3]));
                    material.SetFloat("_Cutoff", 0.4f);
                    material.SetFloat("_Cull", m.doubleSided ? 0 : 2);
                    material.SetFloat("_Smoothness", 0.18f);
                    material.SetFloat("_AlphaClip", 1);
                    material.EnableKeyword("_ALPHATEST_ON");
                    StageMaterials.Configure(material, Asset(m.texture), directory);
                }
                var output = directory + "/" + (character ? "character-" : "stage-") + m.name + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(output);
                if (existing) { EditorUtility.CopySerialized(material, existing); UnityEngine.Object.DestroyImmediate(material); return existing; }
                AssetDatabase.CreateAsset(material, output);
                return material;
            });
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => materials[m.name.Replace(" (Instance)", "")]).ToArray();
                if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }
        }

        // Attach interaction without rebuilding the calibrated scene or its materials.
        public static void ConfigureInteraction(GameObject character, GameObject stage)
        {
            var animator = character.GetComponent<Animator>();
            var collision = stage.GetComponent<TrainCollisionRig>() ?? stage.AddComponent<TrainCollisionRig>();
            collision.Build();
            var movement = character.GetComponent<CharacterMovementConstraint>();
            if (!movement)
            {
                movement = character.AddComponent<CharacterMovementConstraint>();
                movement.ConfigureCapsule();
            }
            var contact = character.GetComponent<SupportFootContact>() ?? character.AddComponent<SupportFootContact>();
            contact.animator = animator;
            contact.BindHumanoid();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var motion = CharacterMotionSetup.Configure(animator, movement);
            var secondary = character.GetComponent<RealtimeSecondaryMotion>() ?? character.AddComponent<RealtimeSecondaryMotion>();
            secondary.animator = animator;
            secondary.baked = character.GetComponent<BakedSecondaryMotion>();
            var face = character.GetComponent<NaturalFaceMotion>();
            if (!face)
            {
                face = character.AddComponent<NaturalFaceMotion>();
                face.smileWeight = 18;
                face.browWeight = 8;
                face.gazeDegrees = new Vector2(8, 4);
            }
            face.animator = animator;
            face.Rebind();
            foreach (var component in new Component[] { animator, collision, movement, contact, motion, secondary, face })
                EditorUtility.SetDirty(component);
        }

        public static void Prepare()
        {
            var repository = Directory.GetParent(Application.dataPath).Parent.FullName;
            var configPath = Environment.GetEnvironmentVariable("MMD_WORK");
            var work = JsonUtility.FromJson<Work>(File.ReadAllText(configPath));
            var output = "Assets/LocalOnly/" + work.id + "/generated";
            Directory.CreateDirectory(output);
            AssetDatabase.Refresh();
            var characterPath = Asset(work.models.Single(m => m.role == "character").output);
            var stagePath = Asset(work.models.Single(m => m.role == "stage").output);
            ConfigureRig(characterPath, work.characterBones);
            ConfigureRig(Asset(work.motion), work.motionBones);
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(output + "/Renderer.asset");
            if (!rendererData) { rendererData = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(rendererData, output + "/Renderer.asset"); }
            rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(rendererData);
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(output + "/Pipeline.asset");
            if (!pipeline) { pipeline = UniversalRenderPipelineAsset.Create(rendererData); AssetDatabase.CreateAsset(pipeline, output + "/Pipeline.asset"); }
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 1;
            pipeline.supportsHDR = true;
            pipeline.supportsCameraDepthTexture = true;
            pipeline.supportsCameraOpaqueTexture = true;
            var pipelineSettings = new SerializedObject(pipeline);
            pipelineSettings.FindProperty("m_SupportsLightLayers").boolValue = true;
            pipelineSettings.FindProperty("m_SoftShadowsSupported").boolValue = true;
            pipelineSettings.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 8;
            pipelineSettings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
            pipelineSettings.ApplyModifiedPropertiesWithoutUndo();
            StageMaterials.ConfigureRenderer(rendererData, pipeline, output);
            StarRailMaterials.ConfigureRenderer(rendererData);
            pipeline.shadowDistance = 20;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            QualitySettings.vSyncCount = 0;
            QualitySettings.skinWeights = SkinWeights.Unlimited;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var stage = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(stagePath));
            stage.name = "Train carriage";
            stage.transform.localScale = Vector3.one * work.stageScale;
            BindMaterials(stage, stagePath, output, false);
            var character = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(characterPath));
            character.name = "March 7th";
            character.transform.position = work.characterPosition;
            foreach (var transform in character.GetComponentsInChildren<Transform>()) transform.gameObject.layer = 8;
            StarRailMaterials.PrepareGeometry(character, output);
            BindMaterials(character, characterPath, output, true);
            var clip = AssetDatabase.LoadAllAssetsAtPath(Asset(work.motion)).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(output + "/Motion.controller") ?? AnimatorController.CreateAnimatorControllerAtPath(output + "/Motion.controller");
            var state = controller.layers[0].stateMachine.states.Length > 0 ? controller.layers[0].stateMachine.states[0].state : controller.layers[0].stateMachine.AddState("Source motion");
            state.motion = clip;
            state.iKOnFeet = false;
            controller.layers[0].stateMachine.defaultState = state;
            var animator = character.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = true;
            StarRailMaterials.ConfigureController(character, animator);
            if (work.physics != null && !string.IsNullOrEmpty(work.physics.cache))
            {
                var secondary = character.AddComponent<BakedSecondaryMotion>();
                secondary.animator = animator;
                secondary.cache = AssetDatabase.LoadAssetAtPath<TextAsset>(Asset(work.physics.cache));
                if (!secondary.cache) throw new FileNotFoundException("Bake PMX physics before building", work.physics.cache);
            }
            if (work.id == "march7th-train") ConfigureInteraction(character, stage);
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = work.cameraPosition;
            camera.transform.LookAt(work.cameraTarget);
            camera.fieldOfView = 38;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 120;
            camera.backgroundColor = new Color(0.05f, 0.07f, 0.12f);
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowMSAA = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            camera.GetUniversalAdditionalCameraData().requiresColorTexture = true;
            StageMaterials.ConfigureEnvironment(output);
            var light = new GameObject("Key light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(25, -150, 0);
            light.intensity = 1;
            light.color = Color.white;
            light.shadows = LightShadows.Soft;
            // The roof must not put the stylized character key light into permanent shadow.
            var keyData = light.GetUniversalAdditionalLightData();
            keyData.renderingLayers = 3;
            keyData.customShadowLayers = true;
            keyData.shadowRenderingLayers = 2;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.43f, 0.43f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.30f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.15f, 0.13f);
            // A weak character fill keeps unlit areas readable without replacing the key's face shadow.
            var characterFill = new GameObject("Character fill").AddComponent<Light>();
            characterFill.type = LightType.Directional;
            characterFill.transform.rotation = Quaternion.Euler(45, 180, 0);
            characterFill.color = new Color(0.82f, 0.88f, 1);
            characterFill.intensity = 0.12f;
            characterFill.cullingMask = 1 << 8;
            characterFill.shadows = LightShadows.None;
            characterFill.GetUniversalAdditionalLightData().renderingLayers = 2;
            // Room fills stay on the environment layer; the selected ceiling light also drives the NPR key.
            foreach (float yaw in new[] { 120f, 180f })
            {
                var bounce = new GameObject("Interior bounce " + yaw).AddComponent<Light>();
                bounce.type = LightType.Directional;
                bounce.transform.rotation = Quaternion.Euler(40, yaw, 0);
                bounce.color = yaw == 120 ? new Color(0.90f, 0.94f, 1) : new Color(1, 0.95f, 0.88f);
                bounce.intensity = yaw == 120 ? 0.35f : 0.22f;
                bounce.cullingMask = ~(1 << 8);
                bounce.shadows = LightShadows.None;
            }
            foreach (float depth in new[] { 4f, 0.4f, -5f, -9f })
            {
                var interior = new GameObject("Ceiling light " + depth).AddComponent<Light>();
                interior.type = LightType.Point;
                interior.transform.position = new Vector3(0, 2.85f, depth);
                interior.color = new Color(1, 0.96f, 0.90f);
                interior.intensity = 14;
                interior.range = 6;
                interior.cullingMask = ~(1 << 8);
                interior.shadows = depth == 0.4f || depth == -5f ? LightShadows.Soft : LightShadows.None;
                interior.shadowBias = 0.05f;
                interior.shadowNormalBias = 0.2f;
                if (depth == 0.4f)
                {
                    var characterKey = light.gameObject.AddComponent<CharacterKeyLight>();
                    characterKey.source = interior;
                    characterKey.subject = animator.GetBoneTransform(HumanBodyBones.Head);
                    characterKey.ApplyLighting();
                }
            }
            var player = new GameObject("Work playback").AddComponent<WorkPlayback>();
            player.animator = animator;
            player.clip = clip;
            player.outputCamera = camera;
            player.width = work.width;
            player.height = work.height;
            player.fps = work.fps;
            player.outputDirectory = Path.Combine(repository, "build", work.id, "capture");
            EditorSceneManager.SaveScene(scene, output + "/Work.unity");
            StageMaterials.BakeReflection(output);
            EditorSceneManager.SaveScene(scene, output + "/Work.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(output + "/Work.unity", true) };
            AssetDatabase.SaveAssets();
            var report = new { work.id, clip = clip.name, clip.length, clip.frameRate,
                characterAvatar = animator.avatar.isValid, vertices = character.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => r.sharedMesh.vertexCount),
                bones = character.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => r.bones.Length),
                stageBounds = stage.GetComponentsInChildren<Renderer>().First().bounds.ToString(),
                characterBounds = character.GetComponentsInChildren<Renderer>().First().bounds.ToString() };
            File.WriteAllText(Path.Combine(repository, "tmp/setup/import-report.json"), JsonUtility.ToJson(new ImportReport { duration = clip.length, sourceFps = clip.frameRate, avatarValid = animator.avatar.isValid }, true));
            Debug.Log("WORK BUILT: " + report);
            JointPoseValidation.Validate();
            Open();
        }

        // Pose export uses Prepare first; only build a player after its secondary-motion cache has been regenerated.
        public static void Build()
        {
            Prepare();
            var repository = Directory.GetParent(Application.dataPath).Parent.FullName;
            var work = JsonUtility.FromJson<Work>(File.ReadAllText(Environment.GetEnvironmentVariable("MMD_WORK")));
            var buildPath = Path.Combine(repository, "build", work.id, "player", "MmdWork.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(buildPath));
            var result = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, buildPath, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new Exception("Player build failed");
            if (work.physics != null && !string.IsNullOrEmpty(work.physics.cache)) PhysicsExchange.Validate();
        }
        [Serializable] class ImportReport { public float duration, sourceFps; public bool avatarValid; }
    }
}
