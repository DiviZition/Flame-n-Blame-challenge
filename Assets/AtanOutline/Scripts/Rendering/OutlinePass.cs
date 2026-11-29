using AtanOutline.Management;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal.Internal;

namespace AtanOutline.Rendering
{
    /// <summary>
    /// This it the heart of the render pass. RecordRenderGraph is called everyframe to apply
    /// the effect.
    /// </summary>
    public class OutlinePass : ScriptableRenderPass
    {
        //We convert the Shader property names to IDs for better performance.
        private static readonly int outlineSizeId = Shader.PropertyToID("_OutlineSize");
        private static readonly int outlineNormalThresholdId = Shader.PropertyToID("_NormalThreshold");
        private static readonly int outlineDepthThresholdId = Shader.PropertyToID("_DepthThreshold");
        private static readonly int drawingModeId = Shader.PropertyToID("_DrawingMode");
        private static readonly int filterModeId = Shader.PropertyToID("_FilterMode");
        private static readonly int outputModeId = Shader.PropertyToID("_OutputMode");
        private static readonly int minOutlineDistanceId = Shader.PropertyToID("_MinOutlineDistance");
        private static readonly int maxOutlineDistanceId = Shader.PropertyToID("_MaxOutlineDistance");
        private static readonly int outlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int outlineColor1Id = Shader.PropertyToID("_OutlineColor1");
        private static readonly int outlineColor2Id = Shader.PropertyToID("_OutlineColor2");
        private static readonly int fadeModeId = Shader.PropertyToID("_FadeMode");
        private static readonly int outlineDistanceExpId = Shader.PropertyToID("_OutlineDistanceExp");
        private static readonly int steepAngleMultiplierId = Shader.PropertyToID("_SteepAngleMultiplier");
        private static readonly int effectModeId = Shader.PropertyToID("_EffectMode");
        private static readonly int gradientEffectRangeId = Shader.PropertyToID("_GradientEffectRange");
        private static readonly int dashFrequencyId = Shader.PropertyToID("_DashFrequency");
        private static readonly int noiseFrequencyId = Shader.PropertyToID("_NoiseFrequency");
        private static readonly int noiseAmplitudeId = Shader.PropertyToID("_NoiseAmplitude");
        private static readonly int noiseSpeedId = Shader.PropertyToID("_NoiseSpeed");
        private static readonly int noiseOutlineSizeVariation = Shader.PropertyToID("_NoiseOutlineSizeVariation");

        //Name of the pass, used for debugging and profiling
        private const string OUTLINE_PASS_NAME = "OutlinePass";
        
        /// <summary>
        /// This is the data used by our RasterRenderPass. It contains everything we need
        /// to execute the pass. We only need the RendererListHandle (used for not outline object drawing) as all the textures are
        /// already set by ConfigureInput in the AtanOutlineFeature.
        /// </summary>
        class OutlinePassData
        {
            internal RendererListHandle rendererList;
            internal int kernelIndex;
            internal Material blitMaterial;
            internal bool useRendererList;
        }
        
        private readonly Management.OutlinePassData settings;
        private Material material;
        
        public OutlinePass(Material outlineMaterial, Management.OutlinePassData settings)
        {
            this.settings = settings;
            this.material = outlineMaterial;
        }

        /// <summary>
        /// Update all the shader properties based on the current settings.
        /// </summary>
        private void UpdateOutlineSettings()
        {
            material.SetFloat(outlineSizeId, settings.settings.outlineSize);
            material.SetFloat(outlineNormalThresholdId, settings.settings.normalThreshold);
            material.SetFloat(outlineDepthThresholdId, settings.settings.depthThreshold);
            material.SetFloat(steepAngleMultiplierId, settings.settings.steepAngleSettings.steepAngleMultiplier);
            material.SetFloat(minOutlineDistanceId, settings.settings.minOutlineDistance);
            material.SetFloat(maxOutlineDistanceId, settings.settings.maxOutlineDistance);
            material.SetColor(outlineColorId, settings.settings.outlineColor);
            material.SetColor(outlineColor1Id, settings.settings.color1);
            material.SetColor(outlineColor2Id, settings.settings.color2);
            material.SetFloat(outlineDistanceExpId, settings.settings.outlineDistanceExp);
            material.SetFloat(gradientEffectRangeId, settings.settings.gradientEffectRange);
            material.SetFloat(noiseFrequencyId, settings.settings.noiseFrequency);
            material.SetFloat(noiseAmplitudeId, settings.settings.noiseAmplitude);
            material.SetFloat(noiseSpeedId, settings.settings.noiseSpeed);
            material.SetFloat(noiseOutlineSizeVariation, settings.settings.noiseOutlineSizeVariation);
            material.SetInt(fadeModeId, (int)settings.settings.fadeMode);
            material.SetInt(drawingModeId, (int)settings.settings.drawingMode);
            material.SetInt(filterModeId, (int)settings.settings.edgeDetectionMode);
            material.SetInt(outputModeId, (int)settings.settings.outputMode);
            material.SetInt(effectModeId, (int)settings.settings.outlineEffect);
            material.SetInt(dashFrequencyId, (int)settings.settings.dashFrequency);
        }
        
        /// <summary>
        /// This will get called every frame
        /// </summary>
        /// <param name="renderGraph"></param>
        /// <param name="frameData"></param>
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            //Get the data we need
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            
            //This should never happen as we are rendering after the opaque objects
            if (resourceData.isActiveTargetBackBuffer)
                 return;
            
            //We only need camera color and depth, since that is what we modify
            var cameraTexHandle = resourceData.activeColorTexture;
            var depthTexHandle = resourceData.activeDepthTexture;
            
            if (settings == null || settings.settings == null || material == null)
                return;
            
            UpdateOutlineSettings();
            
            if (!cameraTexHandle.IsValid() || !depthTexHandle.IsValid())
            {
                 Debug.LogWarning("OutlinePass: Invalid source or destination texture.");
                 return;
            }
            
            //Adds the RasterRenderPass. We use a RasterRenderPass because it is more optimized than an UnsafePass and does
            //everything we need to do
            using (var builder = renderGraph.AddRasterRenderPass<OutlinePassData>(OUTLINE_PASS_NAME, out var passData))
            {
                //This basically tells URP that we output to the camera color
                builder.SetRenderAttachment(cameraTexHandle, 0);

                passData.blitMaterial = material;
                
                passData.useRendererList = settings.settings.outlineLayerMask &&
                                       settings.settings.ignoreOutlineLayers != 0 &&
                                       (settings.settings.ignoreOutlineLayers & cameraData.camera.cullingMask) != 0;
                
                //We enter this if there are layers we want to ignore
                if (passData.useRendererList)
                {
                    //We draw objects that dont receive an outline later, so we also need to write them to the depth buffer
                    //If we just create outlines we dont need to write to the depth buffer, thats why this is in here
                    //As a note, it is DrawRendererList that writes to depth, our shader never does that
                    builder.SetRenderAttachmentDepth(depthTexHandle);
                    
                    //We only want to render ignore outline objects that are culled by the current camera
                    LayerMask targetRendingLayer =
                        settings.settings.ignoreOutlineLayers & cameraData.camera.cullingMask;
                    
                    //We create the settings here to tell URP what we want to render, which in this case is everything in ignoreOutlineLayer
                    //that is opaque.
                    var filteringSettings = new FilteringSettings(RenderQueueRange.opaque, targetRendingLayer);
                    
                    var shaderTags = new[]
                    {
                        new ShaderTagId("UniversalForward"),
                        new ShaderTagId("SRPDefaultUnlit"),
                        new ShaderTagId("UniversalForwardOnly")
                    };
                    
                    var drawingSettings = new DrawingSettings(shaderTags[0], new SortingSettings(cameraData.camera)
                    {
                        criteria = SortingCriteria.CommonOpaque
                    });
                    
                    for (var i = 0; i < shaderTags.Length; i++)
                        drawingSettings.SetShaderPassName(i, shaderTags[i]);
                    
                    passData.rendererList =
                        renderGraph.CreateRendererList(
                            new RendererListParams(
                                renderingData.cullResults,
                                drawingSettings,
                                filteringSettings
                            )
                        );

                    builder.UseRendererList(passData.rendererList);
                }
                
                //We dont want unity to cull this pass, it should always be executed
                builder.AllowPassCulling(false);

                //We have different kernels for different performance modes
                passData.kernelIndex = settings.settings.performanceMode switch
                {
                    OutlineSettingsObj.PerformanceMode.Full_Outline => 0,
                    OutlineSettingsObj.PerformanceMode.Fast_Outline => 1,
                    _ => 0
                };
                
                //This sets the function that will be called to execute the pass
                builder.SetRenderFunc((OutlinePassData data, RasterGraphContext ctx) => ExecutePass(data, ctx));
            }
        }

        /// <summary>
        /// Here we execute the pass using a fullscreen blit
        /// </summary>
        /// <param name="data"></param>
        /// <param name="ctx"></param>
        static void ExecutePass(OutlinePassData data, RasterGraphContext ctx)
        {
            //This executes our OutlineShader.shader, go there to see how it works
            Blitter.BlitTexture(ctx.cmd,
                new Vector4(1, 1, 0, 0),
                data.blitMaterial,
                data.kernelIndex
            );
                    
            //This draws our non outline objects in case we have that enabled
            if (data.useRendererList)
                ctx.cmd.DrawRendererList(data.rendererList);
        }
    }
}