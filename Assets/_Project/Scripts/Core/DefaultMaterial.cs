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
        private static bool _loaded;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _template = Resources.Load<Material>("BCFDefault");
            _particleTemplate = Resources.Load<Material>("BCFParticles");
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

        private static Material CreateFallback(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            return shader != null ? new Material(shader) : null;
        }
    }
}
