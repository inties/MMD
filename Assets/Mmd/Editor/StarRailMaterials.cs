// Binds the local MMD material layout to the pinned StarRail NPR Shader package.
using System.IO;
using System.Linq;
using HSR.NPRShader;
using HSR.NPRShader.Utils;
using UnityEditor;
using UnityEditor.Presets;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MmdStudio.Editor
{
    public static class StarRailMaterials
    {
        const string Package = "Packages/com.stalomeow.star-rail-npr-shader/";
        const string ShaderRoot = "Honkai Star Rail/Character/";

        public static string ShaderName(WorkBuilder.MaterialInfo info) => ShaderRoot +
            (info.name == "目影" ? "EyeShadow" : info.name == "发" ? "Hair" :
             info.texture.Contains("Face") || info.name == "表情" ? "Face" : "Body");

        // Skinning retains the imported bone matrices; only the render node needs meter-scale shader parameters.
        public static void PrepareGeometry(GameObject character, string output)
        {
            var renderer = character.GetComponentInChildren<SkinnedMeshRenderer>();
            var path = output + "/StarRailCharacterMesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = Object.Instantiate(renderer.sharedMesh);
                AssetDatabase.CreateAsset(mesh, path);
            }
            else if (mesh != renderer.sharedMesh) EditorUtility.CopySerialized(renderer.sharedMesh, mesh);
            mesh.name = "StarRailCharacterMesh";
            NormalUtility.SmoothAndStore(mesh, NormalUtility.StoreMode.ObjectSpaceTangent, false);
            renderer.sharedMesh = mesh;
            renderer.transform.localScale = Vector3.one;
            renderer.renderingLayerMask = 2;
            EditorUtility.SetDirty(mesh);
        }

        // Package presets distinguish linear data maps from the sRGB color ramps.
        static Texture2D Map(string directory, string name, string preset, string extension = ".tga")
        {
            var path = directory + "/" + name + extension;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            AssetDatabase.LoadAssetAtPath<Preset>(Package + "Presets/" + preset + ".preset").ApplyTo(importer);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Separate MMD eye and mouth meshes use atlas islands outside the face SDF.
        static Texture2D NeutralFaceMap(string directory, bool eye)
        {
            var path = directory + (eye ? "/NeutralEyeMap.asset" : "/NeutralFaceMap.asset");
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (map) return map;
            map = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = eye ? "Neutral eye mask" : "Neutral face map", wrapMode = TextureWrapMode.Clamp };
            map.SetPixel(0, 0, eye ? new Color(0.5f, 1, 0, 1) : new Color(0, 0, 0, 1));
            map.Apply();
            AssetDatabase.CreateAsset(map, path);
            return map;
        }

        public static void Configure(Material material, WorkBuilder.MaterialInfo info, GameObject character, string output)
        {
            if (info.name == "目影")
            {
                material.SetColor("_Color", new Color(0.94f, 0.92f, 0.96f, 1));
                return;
            }
            var path = info.texture.Replace("UnityProject/", "");
            string maps = Path.GetDirectoryName(Path.GetDirectoryName(path)).Replace('\\', '/') + "/Texture2D";
            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            material.SetColor("_Color", new Color(info.color[0], info.color[1], info.color[2], info.color[3]));
            if (info.name.StartsWith("肌")) material.SetColor("_Color", new Color(1, 0.98f, 0.96f));
            material.SetFloat("_Model", 1);
            material.EnableKeyword("_MODEL_MMD");
            material.DisableKeyword("_MODEL_GAME");
            material.SetFloat("_AlphaTest", 1);
            material.SetFloat("_AlphaTestThreshold", 0.4f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_EmissionIntensity", 0);
            material.SetFloat("_OutlineNormal", 0);
            material.EnableKeyword("_OUTLINENORMAL_TANGENT");
            material.DisableKeyword("_OUTLINENORMAL_NORMAL");
            material.SetFloat("_OutlineZOffset", -0.0001f);
            bool face = material.shader.name.EndsWith("/Face");
            material.SetFloat("_OutlineWidth", face ? 0.25f : 0.9f);
            material.SetFloat("_SelfShadowDepthBias", -0.002f);
            material.SetFloat("_SelfShadowNormalBias", 0);
            for (int id = 0; id < 8; id++)
            {
                if (material.HasProperty("_OutlineColor" + id)) material.SetColor("_OutlineColor" + id, new Color(0.18f, 0.12f, 0.19f));
            }
            if (face)
            {
                bool eye = new[] { "白目", "瞳", "瞳高光", "睫", "眉", "二重" }.Contains(info.name);
                material.SetTexture("_FaceMap", info.name == "面"
                    ? Map(maps, "W_160_Maid_FaceMap_00", "FaceMap", ".png")
                    : NeutralFaceMap(output, eye));
                material.SetTexture("_ExpressionMap", Texture2D.blackTexture);
                material.SetColor("_Color", Color.white);
                material.SetColor("_ShadowColor", new Color(0.93f, 0.80f, 0.85f));
                if (info.texture.Contains("Face"))
                {
                    material.SetTexture("_MainTex", Map(maps, "Avatar_Mar_7th_00_Face_Color", "ColorTexture", ".png"));
                    // This color map stores eye emission in alpha, not surface transparency.
                    material.SetFloat("_AlphaTest", 0);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.SetFloat("_EmissionIntensity", 0.3f);
                }
                material.SetFloat("_MaxEyeHairDistance", 0.025f);
                return;
            }
            string part = info.name == "发" ? "Hair" : info.texture.Contains("Body2") ? "Body2" : "Body1";
            material.SetTexture("_LightMap", Map(maps, "Avatar_Mar_7th_01_" + part + "_LightMap", "LightMap"));
            string ramp = part == "Hair" ? "Hair" : "Body";
            material.SetTexture("_RampMapCool", Map(maps, "Avatar_Mar_7th_01_" + ramp + "_Cool_Ramp", "RampTexture"));
            material.SetTexture("_RampMapWarm", Map(maps, "Avatar_Mar_7th_01_" + ramp + "_Warm_Ramp", "RampTexture"));
            if (part == "Body2") material.SetTexture("_StockingsMap", Map(maps, "Avatar_Mar_7th_01_Body2_Stockings", "StockingsRangeMap"));
            material.SetFloat("_RimIntensity", 0.15f);
            material.SetFloat("_RimIntensityAdditionalLight", 0.1f);
        }

        public static void ConfigureRenderer(UniversalRendererData data)
        {
            // URP clamps light masks to named layers; the character layer must exist before using bit 1.
            var global = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/UniversalRenderPipelineGlobalSettings.asset"));
            var layers = global.FindProperty("m_RenderingLayerNames");
            layers.arraySize = 2;
            layers.GetArrayElementAtIndex(0).stringValue = "Environment";
            layers.GetArrayElementAtIndex(1).stringValue = "Character";
            global.FindProperty("m_ValidRenderingLayers").intValue = 3;
            global.ApplyModifiedPropertiesWithoutUndo();
            data.renderingMode = RenderingMode.Forward;
            data.depthPrimingMode = DepthPrimingMode.Disabled;
            var feature = data.rendererFeatures.OfType<StarRailRendererFeature>().FirstOrDefault();
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<StarRailRendererFeature>();
                feature.name = "Honkai Star Rail";
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
            }
            var settings = new SerializedObject(feature);
            settings.FindProperty("m_EnableSelfShadow").boolValue = true;
            settings.FindProperty("m_EnableFrontHairShadow").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }

        // Choose the imported bone's local axes from its neutral orientation, independent of animation.
        public static void ConfigureController(GameObject character, Animator animator)
        {
            var controller = character.GetComponent<StarRailCharacterRenderingController>() ?? character.AddComponent<StarRailCharacterRenderingController>();
            controller.IsCastingShadow = true;
            controller.RampCoolWarmMix = 0.6f;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var axes = new[] { head.forward, -head.forward, -head.right, head.right, head.up, -head.up };
            int Axis(Vector3 direction) => Enumerable.Range(0, axes.Length).OrderByDescending(i => Vector3.Dot(axes[i], direction)).First();
            var settings = new SerializedObject(controller);
            settings.FindProperty("m_MMDHeadBone").objectReferenceValue = head;
            settings.FindProperty("m_MMDHeadBoneForward").enumValueIndex = Axis(character.transform.forward);
            settings.FindProperty("m_MMDHeadBoneUp").enumValueIndex = Axis(character.transform.up);
            settings.FindProperty("m_MMDHeadBoneRight").enumValueIndex = Axis(character.transform.right);
            settings.ApplyModifiedPropertiesWithoutUndo();
            controller.UpdateRendererList();
            Debug.Log("STARRAIL HEAD AXES: forward=" + Axis(character.transform.forward) + ", up=" + Axis(character.transform.up) + ", right=" + Axis(character.transform.right));
        }
    }
}
