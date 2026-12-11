using System.Collections.Generic;
using UnityEngine;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// The one place world objects get their material.
    ///
    /// Builds #11-#13 rendered the whole factory solid magenta
    /// (#FF00FF, Unity's error shader). Root cause, proven by build
    /// #13: the three scenes are generated at build time and contain
    /// no materials, so Unity strips the built-in "Standard" shader
    /// from the player as unreferenced. Every primitive created at
    /// runtime (CreatePrimitive) then gets the error shader, and
    /// tinting its material changes nothing. In build #11 the ground
    /// stayed brown only because the old code created its material
    /// through a different lookup; once every object used the
    /// primitive's own material, the ground went magenta too.
    ///
    /// Fix: CIAndroidBuild.PreExport creates real material assets in
    /// Assets/_Project/Resources (BCFDefault with the Standard shader,
    /// BCFParticles with Particles/Standard Unlit) and adds both
    /// shaders to GraphicsSettings' Always Included Shaders. A
    /// material under Resources is always shipped in the build, which
    /// keeps its shader alive. Runtime code clones that template and
    /// tints the clone — never Shader.Find, never the primitive's
    /// own (error-shader) material.
    /// </summary>
    public static class DefaultMaterial
    {
        private static Material _template;
        private static Material _particleTemplate;
        private static Material _textTemplate;
        private static bool _loaded;
        private static readonly Dictionary<Color, Material> SharedCache =
            new Dictionary<Color, Material>();
        private static readonly Dictionary<Color, Material> EmissiveCache =
            new Dictionary<Color, Material>();

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _template = Resources.Load<Material>("BCFDefault");
            _particleTemplate = Resources.Load<Material>("BCFParticles");
            _textTemplate = Resources.Load<Material>("BCFText");
        }

        /// <summary>A fresh Standard-shader material tinted to colour.</summary>
        public static Material Tinted(Color color)
        {
            Load();
            Material material = _template != null
                ? new Material(_template)
                : CreateFallback("Standard");
            if (material != null) material.color = color;
            return material;
        }

        /// <summary>
        /// A SHARED material for static dressing of one colour (visual
        /// upgrade batch: hundreds of primitive parts would otherwise
        /// clone hundreds of materials). Never mutate the returned
        /// material — anything that re-tints at runtime (status
        /// lights, cans) must use Tinted() instead.
        /// </summary>
        public static Material Shared(Color color)
        {
            if (SharedCache.TryGetValue(color, out Material cached) && cached != null)
                return cached;
            Material material = Tinted(color);
            if (material != null) SharedCache[color] = material;
            return material;
        }

        /// <summary>
        /// Shared emissive-look material (windows, lamp glow): the
        /// colour also drives _EmissionColor so it reads as lit even
        /// in shadow. Same never-mutate rule as Shared().
        /// </summary>
        public static Material Emissive(Color color, float intensity = 0.65f)
        {
            if (EmissiveCache.TryGetValue(color, out Material cached) && cached != null)
                return cached;
            Material material = Tinted(color);
            if (material != null)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * intensity);
                material.globalIlluminationFlags =
                    MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                EmissiveCache[color] = material;
            }
            return material;
        }

        /// <summary>Shared textured material (round-3 graphics):
        /// procedural ground/road/concrete textures on the Standard
        /// template. Cached by texture + tint + tiling.</summary>
        private static readonly Dictionary<string, Material> TexturedCache =
            new Dictionary<string, Material>();
        public static Material Textured(Texture2D texture, Color tint, float tiling)
        {
            string key = (texture != null ? texture.name : "none") +
                tint.ToString() + tiling;
            if (TexturedCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;
            Material material = Tinted(tint);
            if (material != null && texture != null)
            {
                material.mainTexture = texture;
                material.mainTextureScale = new Vector2(tiling, tiling);
            }
            if (material != null) TexturedCache[key] = material;
            return material;
        }

        /// <summary>Shared metallic material (can bodies, round 3):
        /// Standard shader metallic/smoothness so cans catch light.</summary>
        private static readonly Dictionary<Color, Material> MetallicCache =
            new Dictionary<Color, Material>();
        public static Material Metallic(Color color)
        {
            if (MetallicCache.TryGetValue(color, out Material cached) && cached != null)
                return cached;
            Material material = Tinted(color);
            if (material != null)
            {
                material.SetFloat("_Metallic", 0.85f);
                material.SetFloat("_Glossiness", 0.75f);
                MetallicCache[color] = material;
            }
            return material;
        }

        /// <summary>A fresh particle material tinted to colour, or null
        /// when no particle shader survived into the build (the caller
        /// then hides the particles instead of showing magenta).</summary>
        public static Material Particles(Color color)
        {
            Load();
            Material material = _particleTemplate != null
                ? new Material(_particleTemplate)
                : CreateFallback("Particles/Standard Unlit");
            if (material == null || material.shader == null
                || material.shader.name == "Hidden/InternalErrorShader")
                return null;
            material.color = color;
            return material;
        }

        /// <summary>
        /// Material for 3D sign TextMeshes (Batch A fix). The built-in
        /// font material uses "GUI/Text Shader", whose depth test is
        /// Always — sign text rendered ON TOP of walls and objects
        /// (user complaint: texts float over everything, not fixed in
        /// place). This clones the pinned Unlit/Transparent template
        /// (BCFText, created by CIAndroidBuild like BCFDefault) which
        /// depth-tests normally, so signs are occluded like real
        /// mounted boards. Falls back to a cloned font material with
        /// the render queue forced into the transparent range.
        /// </summary>
        public static Material Text(Font font, Color color)
        {
            Load();
            Material material = _textTemplate != null
                ? new Material(_textTemplate)
                : CreateFallback("Unlit/Transparent");
            if (material == null && font != null && font.material != null)
                material = new Material(font.material);
            if (material == null) return null;
            if (font != null && font.material != null)
                material.mainTexture = font.material.mainTexture;
            material.color = color;
            material.renderQueue = 3000;
            return material;
        }

        /// <summary>
        /// Translucent glass (Batch B Billion Monument). Built from
        /// the pinned Standard template switched to transparent
        /// blending: the Unlit/Transparent clone rendered opaque
        /// white in the sim (tint and alpha ignored), hiding the
        /// progress cubes inside the tower.
        /// </summary>
        public static Material Glass(Color color)
        {
            Load();
            Material material = _template != null
                ? new Material(_template)
                : CreateFallback("Standard");
            if (material == null) return null;
            material.color = color;
            material.SetFloat("_Mode", 3f); // Transparent
            material.SetInt("_SrcBlend",
                (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend",
                (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetFloat("_Glossiness", 0.9f);
            material.SetFloat("_Metallic", 0f);
            material.renderQueue = 3000;
            return material;
        }

        private static Material CreateFallback(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            return shader != null ? new Material(shader) : null;
        }
    }
}
