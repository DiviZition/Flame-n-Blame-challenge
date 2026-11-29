using AtanOutline.Management;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

namespace AtanOutline.Rendering
{
    /// <summary>
    /// This is the ScriptableRenderFeature itself. It doesnt do much and just creates
    /// the OutlinePass. It also tries to find the default outline material
    /// </summary>
    public class AtanOutlineFeature : ScriptableRendererFeature
    {
        private const string MaterialName = "AtanOutlineMaterial";
        
        public CameraType displayType = CameraType.Game;
        public OutlinePassData data;
        public Material outlineMaterial;
        
        private OutlinePass outlinePass;

        /// <summary>
        /// Due to using the Opaque Texture, this pass needs to be executed before the transparent objects are rendered
        /// and after the opaque objects are rendered. The skybox apparently also needs to be rendered, else it just
        /// doesnt seem to work.
        /// </summary>
        private RenderPassEvent renderPassEvent => RenderPassEvent.BeforeRenderingTransparents;
        
        public override void Create()
        {
            if (outlineMaterial == null && !TryFindMaterial())
                return;

            CreatePass();
        }
        
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (outlinePass == null)
            {
                if (outlineMaterial != null)
                    CreatePass();
                else
                    return;
            }
            
            outlinePass.renderPassEvent = renderPassEvent;

            var inputFlag = ScriptableRenderPassInput.Normal | ScriptableRenderPassInput.Depth;
            
            //In performance mode we can avoid binding a color texture. Note that if post processing is disabled, we still need to bind the color texture.
            // if (data.settings == null 
            //     || data.settings.performanceMode == OutlineSettingsObj.PerformanceMode.Full_Outline 
            //     || !renderingData.cameraData.postProcessEnabled)
            //     inputFlag |= ScriptableRenderPassInput.Color;

            //This tells URP that we need the Opaque Texture, Depth Texture and Color Texture. We can then
            //bind those in the shader as _CameraDepthTexture, _CameraNormalsTexture and _CameraOpaqueTexture (Properties.hlsl)
            outlinePass.ConfigureInput(inputFlag);
            
            //Enqueue the pass if the camera type matches the display type
            if ((renderingData.cameraData.cameraType & displayType) != 0)
                renderer.EnqueuePass(outlinePass);
        }

        private void CreatePass()
        {
            outlinePass = new OutlinePass(outlineMaterial, data)
            {
                renderPassEvent = renderPassEvent
            };
        }

        /// <summary>
        /// Just searchs unity for a material with the name "AtanOutlineMaterial".
        /// </summary>
        /// <returns></returns>
        private bool TryFindMaterial()
        {
#if UNITY_EDITOR
            
            string[] guids = AssetDatabase.FindAssets($"{MaterialName} t:Material");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null && mat.name == MaterialName)
                {
                    outlineMaterial = mat;
                    return true;
                }
            }

            Debug.LogError($"[AtanOutline] Could not find the default Outline Material named '{MaterialName}'. Please manually assign a outline material on the renderfeature.");
            return false;
#else
            return false;
#endif
        }
    }
}