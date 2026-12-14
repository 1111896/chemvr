using System;
using UnityEngine;

namespace ChemistryLab.Core
{
    /// <summary>Built-in Render Pipeline 下的运行时材质工厂。</summary>
    public static class ChemVRMaterialFactory
    {
        /// <summary>创建带有标准 PBR 参数的材质。</summary>
        public static Material CreateLit(
            string name,
            Color color,
            float metallic = 0f,
            float smoothness = 0.5f,
            float emission = 0f)
        {
            Shader shader = FindShader("Standard", "Diffuse", "Unlit/Color");
            if (shader == null) return null;

            Material material = new Material(shader) { name = name };
            SetColor(material, color);
            SetFloat(material, "_Metallic", metallic);
            SetFloat(material, "_Glossiness", smoothness);
            SetFloat(material, "_Smoothness", smoothness);
            if (emission > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            return material;
        }

        /// <summary>创建 ChemVR 玻璃材质。</summary>
        public static Material CreateGlass(string name, Color color)
        {
            Shader shader = FindShader("ChemVR/Glass", "Standard");
            if (shader == null) return null;

            Material material = new Material(shader) { name = name };
            SetColor(material, color);
            SetFloat(material, "_Thickness", 0.18f);
            SetFloat(material, "_Rim", 1.35f);
            SetFloat(material, "_FresnelPower", 4.5f);
            SetFloat(material, "_CubeStrength", 0f);
            material.renderQueue = 3000;
            return material;
        }

        /// <summary>创建 ChemVR 液体材质。</summary>
        public static Material CreateLiquid(string name, Color color)
        {
            Shader shader = FindShader("ChemVR/Liquid", "Standard");
            if (shader == null) return null;

            Material material = new Material(shader) { name = name };
            SetColor(material, color);
            SetFloat(material, "_Wave", 0.008f);
            SetFloat(material, "_RippleStrength", 0.35f);
            SetFloat(material, "_Density", 2.2f);
            SetFloat(material, "_SurfaceLevel", 0f);
            SetFloat(material, "_CubeStrength", 0f);
            material.renderQueue = 3001;
            return material;
        }

        /// <summary>创建不受光材质。</summary>
        public static Material CreateUnlit(string name, Color color)
        {
            Shader shader = FindShader("Unlit/Color", "Sprites/Default", "Standard");
            if (shader == null) return null;

            Material material = new Material(shader) { name = name };
            SetColor(material, color);
            material.renderQueue = 3000;
            return material;
        }

        /// <summary>判断材质是否缺失或明确不可用。</summary>
        public static bool IsLegacyOrUnsupported(Material material)
        {
            if (material == null || material.shader == null) return true;
            string shaderName = material.shader.name ?? string.Empty;
            if (!material.shader.isSupported ||
                shaderName.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return shaderName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>读取材质颜色，兼容 Standard 与自定义 Shader。</summary>
        public static Color GetColor(Material material, Color fallback)
        {
            if (material == null) return fallback;
            try
            {
                if (material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
                if (material.HasProperty("_Color")) return material.GetColor("_Color");
            }
            catch
            {
                // Broken imported materials should not stop the visual pass.
            }

            return fallback;
        }

        private static Shader FindShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader shader = Shader.Find(names[i]);
                if (shader != null && shader.isSupported) return shader;
            }

            return null;
        }

        private static void SetColor(Material material, Color color)
        {
            SetColor(material, "_Color", color);
            SetColor(material, "_BaseColor", color);
        }

        private static void SetColor(Material material, string property, Color color)
        {
            if (material != null && material.HasProperty(property))
                material.SetColor(property, color);
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material != null && material.HasProperty(property))
                material.SetFloat(property, value);
        }
    }
}
