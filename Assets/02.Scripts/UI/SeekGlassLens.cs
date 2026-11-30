using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SHIC.UI
{
    /// <summary>Passes panel-local coordinates alongside the nine-slice sprite UVs.</summary>
    internal sealed class SeekGlassLens : BaseMeshEffect
    {
        private static readonly int WorldSource = Shader.PropertyToID("_WorldSource");
        private static readonly int WorldAvailable = Shader.PropertyToID("_SeekGlassWorldAvailable");
        private static readonly int Backdrop = Shader.PropertyToID("_BackdropTex");
        private static Material menuMaterial, worldMaterial;
        private static Shader shaderAsset;
        private static bool loadedShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetWorld() => Shader.SetGlobalFloat(WorldAvailable, 0);

        private static Shader GetShader()
        {
            if (!loadedShader)
            {
                shaderAsset = Resources.Load<Shader>("SeekUI/GlassLens");
                loadedShader = true;
            }
            return shaderAsset;
        }

        internal static bool Supported => GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset &&
            GetShader() is Shader shader && shader.isSupported;

        internal static void SetWorldAvailable(bool value) => Shader.SetGlobalFloat(WorldAvailable, value ? 1 : 0);

        internal static void Attach(Image image, bool world)
        {
            ref Material material = ref (world ? ref worldMaterial : ref menuMaterial);
            if (material == null)
            {
                var shader = GetShader();
                if (shader == null || !shader.isSupported) return;
                var backdrop = world ? null : Resources.Load<Texture2D>("SeekUI/CityBackdrop");
                if (!world && backdrop == null) return;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                material.SetFloat(WorldSource, world ? 1 : 0);
                if (backdrop != null) material.SetTexture(Backdrop, backdrop);
            }
            if (image.GetComponentInParent<Canvas>(true) is Canvas canvas)
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
            image.gameObject.AddComponent<SeekGlassLens>();
            image.material = material;
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive()) return;
            var panel = graphic.rectTransform.rect;
            var vertex = default(UIVertex);
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                vertex.uv1 = new Vector4(
                    Mathf.InverseLerp(panel.xMin, panel.xMax, vertex.position.x),
                    Mathf.InverseLerp(panel.yMin, panel.yMax, vertex.position.y), 0, 0);
                vertices.SetUIVertex(vertex, i);
            }
        }
    }
}
