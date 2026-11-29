// URP materials for the placeholders. Properties are set here and URP's own ShaderGUI helper derives
// the keywords, the same as editing them in the Inspector would.
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PlaceholderMaterials
    {
        public const string Folder = "Assets/Placeholders/Materials/";

        public static Material Lit(string name, Texture2D? texture, Color color, bool clip = false, bool twoSided = false,
            Color? emission = null, float smoothness = 0.08f, bool emissionFromTexture = false, Texture2D? emissionMap = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", clip ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", twoSided ? (float)CullMode.Off : (float)CullMode.Back);
            m.SetFloat("_SpecularHighlights", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                if (emissionFromTexture || emissionMap != null) m.SetTexture("_EmissionMap", emissionMap ?? texture);
            }
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return Save(name, m);
        }

        /// <summary>Unlit, for things that should not take light: fog, shadows, cursor, label plate and icons.</summary>
        public static Material Unlit(string name, Texture2D? texture, Color color, bool transparent, bool additive = false, int queueOffset = 0)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", transparent ? 1f : 0f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_AlphaClip", transparent ? 0f : 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            // URP recomputes the queue from the surface type, so ordering goes through its offset (-50..50).
            m.SetFloat("_QueueOffset", queueOffset);
            BaseShaderGUI.SetMaterialKeywords(m);
            return Save(name, m);
        }

        /// <summary>Drawn over the world in the Overlay queue, for the parts of a tile label.</summary>
        public static Material Overlay(string name, Texture2D? texture, Color color, int queue)
        {
            var m = new Material(Shader.Find("KnowledgeEmpire/Label Overlay"));
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", color);
            m.renderQueue = queue;
            return Save(name, m);
        }

        /// <summary>A copy of a font's material with TextMeshPro's overlay shader, so label text draws over the world.</summary>
        public static Material OverlayText(string name, Material fontMaterial)
        {
            var m = new Material(fontMaterial) { shader = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay") };
            m.renderQueue = 3999;
            return Save(name, m);
        }

        /// <summary>A copy of a font's material with its strokes dilated (TextMeshPro _FaceDilate, -1 to 1).</summary>
        public static Material TextVariant(string name, Material fontMaterial, float dilate)
        {
            var m = new Material(fontMaterial);
            m.SetFloat("_FaceDilate", dilate);
            return Save(name, m);
        }

        private static Material Save(string name, Material fresh)
        {
            System.IO.Directory.CreateDirectory(Folder);
            var path = Folder + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            existing.shader = fresh.shader;
            existing.CopyPropertiesFromMaterial(fresh);
            existing.shaderKeywords = fresh.shaderKeywords;
            existing.renderQueue = fresh.renderQueue;
            existing.globalIlluminationFlags = fresh.globalIlluminationFlags;
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
