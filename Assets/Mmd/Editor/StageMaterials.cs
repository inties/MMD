// Restores the supplied train's PBR maps, window cutout and visible luminaires for URP.
using System.IO;
using System.Text.RegularExpressions;
using HSR.NPRShader.PostProcessing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MmdStudio.Editor
{
    public static class StageMaterials
    {
        static Texture2D DataMap(string path, bool normal = false)
        {
            if (!File.Exists(path)) return null;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.sRGBTexture || importer.textureType != type || (!normal && !importer.isReadable))
            {
                importer.textureType = type;
                importer.sRGBTexture = false;
                if (!normal) importer.isReadable = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // URP expects metallic in R and smoothness in A; the source stores them separately.
        static Texture2D PackedPbr(string stem, string output)
        {
            string path = output + "/" + Path.GetFileName(stem) + "-metal-gloss.asset";
            var packed = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var metal = DataMap(stem + "_Metalness.png");
            var gloss = DataMap(stem + "_Gloss.png");
            if (!metal || !gloss) return null;
            var pixels = gloss.GetPixels();
            for (int y = 0; y < gloss.height; y++)
                for (int x = 0; x < gloss.width; x++)
                {
                    int i = y * gloss.width + x;
                    pixels[i] = new Color(metal.GetPixelBilinear(x / (float)gloss.width, y / (float)gloss.height).r, 0, 0, 0.15f + pixels[i].r * 0.55f);
                }
            bool create = !packed;
            if (create) packed = new Texture2D(gloss.width, gloss.height, TextureFormat.RGBA32, true, true) { name = Path.GetFileName(stem) + " metallic/smoothness" };
            packed.SetPixels(pixels); packed.Apply();
            if (create) AssetDatabase.CreateAsset(packed, path);
            else EditorUtility.SetDirty(packed);
            return packed;
        }

        // Fit the pale blue metal panels to the game reference while preserving warm trim and glass alpha.
        static Texture2D PanelAlbedo(string source, string output, Texture2D original)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(source);
            if (!importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }
            if (!original) original = AssetDatabase.LoadAssetAtPath<Texture2D>(source);
            var pixels = original.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                var color = pixels[i];
                float blue = Mathf.InverseLerp(0.005f, 0.04f, Mathf.Min(color.b - color.g, color.g - color.r));
                float mask = Mathf.SmoothStep(0, 1, blue) * Mathf.InverseLerp(0.25f, 0.5f, color.b);
                pixels[i] = Color.Lerp(color, new Color(color.r * 0.55f, color.g * 0.65f, color.b * 0.85f, color.a), mask);
            }
            string path = output + "/" + Path.GetFileNameWithoutExtension(source) + "-panels.asset";
            var result = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create = !result;
            if (create) result = new Texture2D(original.width, original.height, TextureFormat.RGBA32, true, false) { name = Path.GetFileNameWithoutExtension(source) + " blue panels" };
            result.SetPixels(pixels); result.Apply();
            if (create) AssetDatabase.CreateAsset(result, path);
            else EditorUtility.SetDirty(result);
            return result;
        }

        // The supplied A2 mask preserves opaque window frames while opening the gray glass regions.
        static Texture2D WindowAlbedo(string source, string output)
        {
            var path = output + "/WindowAlbedo.asset";
            var result = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (result) return result;
            var importer = (TextureImporter)AssetImporter.GetAtPath(source);
            importer.isReadable = true; importer.SaveAndReimport();
            var original = AssetDatabase.LoadAssetAtPath<Texture2D>(source);
            var mask = DataMap(Path.ChangeExtension(source, null) + "_A2.png");
            var pixels = original.GetPixels();
            for (int y = 0; y < original.height; y++)
                for (int x = 0; x < original.width; x++)
                    pixels[y * original.width + x].a *= mask.GetPixelBilinear(x / (float)original.width, y / (float)original.height).r;
            result = new Texture2D(original.width, original.height, TextureFormat.RGBA32, true, false) { name = "Source window frame and glass mask" };
            result.SetPixels(pixels); result.Apply();
            AssetDatabase.CreateAsset(result, path);
            return result;
        }

        public static void Configure(Material material, string albedoPath, string output)
        {
            string stem = Path.GetDirectoryName(albedoPath).Replace('\\', '/') + "/" + Regex.Match(Path.GetFileName(albedoPath), @"Tex_\d{4}").Value;
            if (stem.EndsWith("Tex_0033"))
            {
                // Luminous panels retain their painted gradient without receiving the nearby fixture lights twice.
                material.shader = Shader.Find("Universal Render Pipeline/Unlit");
                material.shaderKeywords = new string[0];
                material.SetColor("_BaseColor", new Color(1.35f, 1.35f, 1.4f));
                material.SetFloat("_Cull", 0);
                material.SetShaderPassEnabled("ShadowCaster", false);
                return;
            }
            var normal = DataMap(stem + "_Normal.png", true);
            if (normal)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", 0.65f);
                material.EnableKeyword("_NORMALMAP");
            }
            var packed = PackedPbr(stem, output);
            if (packed)
            {
                material.SetTexture("_MetallicGlossMap", packed);
                material.SetFloat("_Smoothness", 1);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (stem.EndsWith("Tex_0014")) material.SetTexture("_BaseMap", WindowAlbedo(albedoPath, output));
            if (stem.EndsWith("Tex_0007") || stem.EndsWith("Tex_0009") || stem.EndsWith("Tex_0014") || stem.EndsWith("Tex_0015"))
                material.SetTexture("_BaseMap", PanelAlbedo(albedoPath, output, stem.EndsWith("Tex_0014") ? (Texture2D)material.GetTexture("_BaseMap") : null));
            if (stem.EndsWith("Tex_0008"))
            {
                material.SetColor("_BaseColor", new Color(1.12f, 1.06f, 0.91f));
                material.SetFloat("_Smoothness", 0.94f);
                material.SetFloat("_SpecularHighlights", 0);
                material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            if (stem.EndsWith("Tex_0032"))
            {
                // This white source material covers the glass panes, not a luminous surface.
                material.SetFloat("_Surface", 1);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetFloat("_AlphaClip", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.SetColor("_BaseColor", new Color(0.55f, 0.65f, 0.8f, 0.006f));
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.SetFloat("_Smoothness", 0.8f);
                // Large point-light highlights would obscure the starfield through the panes.
                material.SetFloat("_SpecularHighlights", 0);
                material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetShaderPassEnabled("ShadowCaster", false);
            }
            if (stem.EndsWith("Tex_0005"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", DataMap(stem + "_A.png"));
                material.SetColor("_EmissionColor", new Color(2.2f, 1.6f, 0.9f));
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (stem.EndsWith("Tex_0007") || stem.EndsWith("Tex_0009") || stem.EndsWith("Tex_0014") || stem.EndsWith("Tex_0015"))
            {
                material.SetColor("_BaseColor", new Color(0.75f, 0.78f, 0.82f));
                material.SetFloat("_Smoothness", 0.35f);
            }
        }

        // A local procedural sky is a declared substitute: the supplied asset has no starfield.
        public static void ConfigureEnvironment(string output)
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(output + "/Starfield.mat");
            if (!sky) { sky = new Material(Shader.Find("MmdStudio/Procedural Starfield")); AssetDatabase.CreateAsset(sky, output + "/Starfield.mat"); }
            RenderSettings.skybox = sky;
            var volume = new GameObject("Interior post processing").AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(output + "/InteriorVolume.asset");
            if (!profile) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, output + "/InteriorVolume.asset"); }
            if (!profile.TryGet<Bloom>(out var bloom)) { bloom = profile.Add<Bloom>(); AssetDatabase.AddObjectToAsset(bloom, profile); }
            bloom.active = false;
            if (!profile.TryGet<Tonemapping>(out var tone)) { tone = profile.Add<Tonemapping>(); AssetDatabase.AddObjectToAsset(tone, profile); }
            tone.active = false;
            // StarRail's curve and bloom run together before URP's remaining post effects.
            if (!profile.TryGet<CustomBloom>(out var hsrBloom)) { hsrBloom = profile.Add<CustomBloom>(); AssetDatabase.AddObjectToAsset(hsrBloom, profile); }
            hsrBloom.active = true;
            hsrBloom.Intensity.Override(0.5f); hsrBloom.Threshold.Override(0.9f);
            hsrBloom.CharactersOnly.Override(false);
            hsrBloom.BlurFirstRTWidth.Override(240); hsrBloom.BlurFirstRTHeight.Override(135);
            hsrBloom.KernelSize1.Override(6); hsrBloom.KernelSize2.Override(8);
            hsrBloom.KernelSize3.Override(12); hsrBloom.KernelSize4.Override(20);
            if (!profile.TryGet<CustomTonemapping>(out var hsrTone)) { hsrTone = profile.Add<CustomTonemapping>(); AssetDatabase.AddObjectToAsset(hsrTone, profile); }
            hsrTone.active = true; hsrTone.Mode.Override(CustomTonemappingMode.ACES);
            if (!profile.TryGet<ScreenSpaceReflection>(out var ssr)) { ssr = profile.Add<ScreenSpaceReflection>(); AssetDatabase.AddObjectToAsset(ssr, profile); }
            ssr.state.Override(ScreenSpaceReflection.State.Enabled);
            ssr.algorithm.Override(ScreenSpaceReflection.Algorithm.Approximation);
            ssr.minSmoothness.Override(0.85f); ssr.fadeSmoothness.Override(1.0f);
            ssr.edgeFade.Override(0.12f); ssr.thickness.Override(0.12f);
            ssr.quality.Override(ScreenSpaceReflection.Quality.Custom); ssr.maxStep.Override(128);
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(profile);
            var probe = new GameObject("Interior reflections").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 1.5f, 0);
            probe.size = new Vector3(7, 5, 20);
            probe.mode = ReflectionProbeMode.Custom;
            probe.intensity = 0.45f;
            probe.renderDynamicObjects = true;
            probe.resolution = 256;
            probe.boxProjection = true;
            probe.cullingMask = ~(1 << 8);
            foreach (var renderer in GameObject.Find("Train carriage").GetComponentsInChildren<Renderer>())
            {
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
                renderer.probeAnchor = probe.transform;
            }
        }

        // Keep a Deferred renderer only for shader variants; the active camera stays Forward.
        public static void ConfigureRenderer(UniversalRendererData data, UniversalRenderPipelineAsset pipeline, string output)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(output + "/ScreenSpaceReflection.mat");
            if (!material) { material = new Material(Shader.Find("Hidden/Lighting/ScreenSpaceReflection")); AssetDatabase.CreateAsset(material, output + "/ScreenSpaceReflection.mat"); }
            var feature = data.rendererFeatures.Find(f => f is ScreenSpaceReflectionURP) as ScreenSpaceReflectionURP;
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<ScreenSpaceReflectionURP>();
                feature.name = "Carriage floor SSR";
                AssetDatabase.AddObjectToAsset(feature, data); data.rendererFeatures.Add(feature);
            }
            feature.material = material;
            feature.resolution = ScreenSpaceReflectionURP.Resolution.Full;
            feature.mipmapsMode = ScreenSpaceReflectionURP.MipmapsMode.Trilinear;
            var deferred = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(output + "/KeepDeferredVariants.asset");
            if (!deferred) { deferred = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(deferred, output + "/KeepDeferredVariants.asset"); }
            deferred.renderingMode = RenderingMode.Deferred;
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
            var renderers = serialized.FindProperty("m_RendererDataList");
            renderers.arraySize = 2;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = data;
            renderers.GetArrayElementAtIndex(1).objectReferenceValue = deferred;
            serialized.FindProperty("m_DefaultRendererIndex").intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data); EditorUtility.SetDirty(feature); EditorUtility.SetDirty(deferred);
        }

        // The static carriage uses a fixed cubemap, avoiding hidden-player reflection update timing.
        public static void BakeReflection(string output)
        {
            var probe = Object.FindObjectOfType<ReflectionProbe>();
            var path = output + "/InteriorReflection.exr";
            if (!Lightmapping.BakeReflectionProbe(probe, path)) throw new System.InvalidOperationException("Interior reflection bake failed");
            AssetDatabase.ImportAsset(path);
            // Unity's bake resets this importer; high quality BC6H avoids colored blocks in broad floor reflections.
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.compressionQuality = 100;
            importer.SaveAndReimport();
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (!probe.customBakedTexture) throw new System.InvalidOperationException("Interior reflection cubemap was not imported");
            var stageRenderer = GameObject.Find("Train carriage").GetComponentInChildren<Renderer>();
            var selected = new System.Collections.Generic.List<ReflectionProbeBlendInfo>();
            stageRenderer.GetClosestReflectionProbes(selected);
            Debug.Log("INTERIOR PROBE: usage=" + stageRenderer.reflectionProbeUsage + ", selected=" + selected.Count + ", weight=" + (selected.Count > 0 ? selected[0].weight : 0));
        }
    }
}
