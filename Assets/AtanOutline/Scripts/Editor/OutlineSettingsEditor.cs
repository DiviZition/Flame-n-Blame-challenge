#if UNITY_EDITOR
using System.IO;
using AtanOutline.Management;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AtanOutline.Editor
{
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// This is the custom editor for the OutlineSettingsObj ScriptableObject. It includes warnings, fix buttons
    /// and properties that only get displayed conditionally based on the settings.
    /// </summary>
    [CustomEditor(typeof(OutlineSettingsObj))]
    public class OutlineSettingsEditor : Editor
    {
        private const string DOCUMENTATION_NAME = "AtanOutlineURP.pdf";

        SerializedProperty performanceMode;
        SerializedProperty drawingMode;
        SerializedProperty edgeDetectionMode;
        SerializedProperty outputMode;
        SerializedProperty outlineSize;
        SerializedProperty outlineColor;
        SerializedProperty normalThreshold;
        SerializedProperty depthThreshold;
        SerializedProperty outlineEffect;
        SerializedProperty color1;
        SerializedProperty color2;
        SerializedProperty fadeMode;
        SerializedProperty minOutlineDistance;
        SerializedProperty maxOutlineDistance;
        SerializedProperty outlineDistanceExp;
        SerializedProperty ignoreOutlineLayers;
        SerializedProperty steepAngleSettings;
        SerializedProperty outlineLayerMask;
        SerializedProperty gradientEffectRange;
        SerializedProperty dashFrequency;
        SerializedProperty noiseFrequency;
        SerializedProperty noiseAmplitude;
        SerializedProperty noiseOutlineSizeVariation;
        SerializedProperty noiseSpeed;
        
        void OnEnable()
        {
            performanceMode = serializedObject.FindProperty("performanceMode");
            drawingMode = serializedObject.FindProperty("drawingMode");
            edgeDetectionMode = serializedObject.FindProperty("edgeDetectionMode");
            outputMode = serializedObject.FindProperty("outputMode");
            outlineSize = serializedObject.FindProperty("outlineSize");
            outlineColor = serializedObject.FindProperty("outlineColor");
            normalThreshold = serializedObject.FindProperty("normalThreshold");
            depthThreshold = serializedObject.FindProperty("depthThreshold");
            outlineEffect = serializedObject.FindProperty("outlineEffect");
            color1 = serializedObject.FindProperty("color1");
            color2 = serializedObject.FindProperty("color2");
            fadeMode = serializedObject.FindProperty("fadeMode");
            minOutlineDistance = serializedObject.FindProperty("minOutlineDistance");
            maxOutlineDistance = serializedObject.FindProperty("maxOutlineDistance");
            outlineDistanceExp = serializedObject.FindProperty("outlineDistanceExp");
            ignoreOutlineLayers = serializedObject.FindProperty("ignoreOutlineLayers");
            steepAngleSettings = serializedObject.FindProperty("steepAngleSettings");
            outlineLayerMask = serializedObject.FindProperty("outlineLayerMask");
            gradientEffectRange = serializedObject.FindProperty("gradientEffectRange");
            dashFrequency = serializedObject.FindProperty("dashFrequency");
            noiseFrequency = serializedObject.FindProperty("noiseFrequency");
            noiseAmplitude = serializedObject.FindProperty("noiseAmplitude");
            noiseOutlineSizeVariation = serializedObject.FindProperty("noiseOutlineSizeVariation");
            noiseSpeed = serializedObject.FindProperty("noiseSpeed");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            if (GUILayout.Button("Open Documentation"))
                OpenDocumentation();
            
            DisplayAntiAliasingWarning();
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Drawing", EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(performanceMode, new GUIContent(
                "Performance Mode",
                "Controls how outlines are rendered:\n" +
                "• Full Outline: Depth-Normal outlines with all features\n" +
                "• Fast Outline: Normal only Outlines, no effect support, no transparency support\n"
            ));
            
            DisplayPerformanceModeHelpBox((OutlineSettingsObj.PerformanceMode)performanceMode.enumValueIndex);
            
            bool fullOutline = performanceMode.enumValueIndex == (int)OutlineSettingsObj.PerformanceMode.Full_Outline;

            if (fullOutline)
            {
                EditorGUILayout.PropertyField(drawingMode, new GUIContent(
                    "Drawing Mode",
                    "Determines which edges get outlined:\n" +
                    "• Depth: edges where geometry occludes (depth discontinuities)\n" +
                    "• Normals: edges where surface orientation changes\n" +
                    "• Both: combines depth and normal-based edges"
                ));
            }
            
            EditorGUILayout.PropertyField(edgeDetectionMode, new GUIContent(
                "Edge Detection Mode",
                "Select the kernel used for edge detection."
            ));
            
            DisplayEdgeDetectionHelpBox((OutlineSettingsObj.EdgeDetectionMode)edgeDetectionMode.enumValueIndex);

            if (fullOutline)
            {
                EditorGUILayout.PropertyField(outputMode, new GUIContent(
                    "Output Mode",
                    "What the pass renders into the target:\n" +
                    "• Normals: normal-map preview\n" +
                    "• Depth: depth-map preview\n" +
                    "• Outline: blend outline onto original color\n" +
                    "• Black & White: solid black on white or white on black\n" +
                    "• Fade: show distance fade factor\n" +
                    "• Mask: color-coded normal/depth masks"
                ));
            }
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("General", EditorStyles.boldLabel);
            
            EditorGUILayout.Slider(outlineSize,   0f, 10f, new GUIContent(
                "Outline Size",
                "Screen-space thickness of the outline (in pixels)."
            ));
            EditorGUILayout.PropertyField(outlineColor, new GUIContent(
                "Outline Color",
                "Base RGBA color of the outline. Alpha also controls blending strength."
            ));

            EditorGUILayout.Space();

            EditorGUILayout.Slider(normalThreshold, 0f, 3f, new GUIContent(
                "Normal Threshold",
                "Minimum change in surface normal required to detect a normal edge.\n" +
                "Lower = more sensitive (noisier), Higher = fewer edges."
            ));

            if (fullOutline)
            {
                EditorGUILayout.Slider(depthThreshold,  0f, 3f, new GUIContent(
                    "Depth Threshold",
                    "Minimum depth discontinuity (distance) required to detect an edge.\n" +
                    "Lower = more sensitive, Higher = more selective."
                ));
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Fade", EditorStyles.boldLabel);
            
            EditorGUILayout.PropertyField(fadeMode, new GUIContent(
                "Fade Mode",
                "How outlines fade with camera distance:\n" +
                "• None: constant visibility\n" +
                "• Linear: straight-line falloff between Min and Max distances\n" +
                "• Exponential: power-function falloff (steeper)"
            ));
            
            if (fadeMode.enumValueIndex != 0)
            {
                EditorGUILayout.PropertyField(minOutlineDistance, new GUIContent(
                    "Min Outline Distance",
                    "Camera distance at or below which outlines are fully visible."
                ));

                EditorGUILayout.PropertyField(maxOutlineDistance, new GUIContent(
                    "Max Outline Distance",
                    "Camera distance at or beyond which outlines are fully faded out."
                ));
                
                minOutlineDistance.floatValue = Mathf.Min(
                    minOutlineDistance.floatValue,
                    maxOutlineDistance.floatValue
                );
                maxOutlineDistance.floatValue = Mathf.Max(
                    maxOutlineDistance.floatValue,
                    minOutlineDistance.floatValue
                );
                
                if (fadeMode.enumValueIndex == 2)
                {
                    EditorGUILayout.PropertyField(outlineDistanceExp, new GUIContent("Outline Distance Exponent"));
                }
            }
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Rendering", EditorStyles.boldLabel);
            
            EditorGUILayout.PropertyField(outlineLayerMask, new GUIContent(
                "Use Outline Layer Mask",
                "Enable layer-based control over what gets outlined.\n" +
                "When on, only objects not in the ‘Ignore Outline Layers’ mask will be outlined."
            ));
            
            if (outlineLayerMask.boolValue)
            {
                EditorGUILayout.PropertyField(ignoreOutlineLayers, new GUIContent(
                    "Ignore Outline Layers",
                    "Specify which layers to exclude from the outline pass.\n" +
                    "Ensure these layers are removed from URP’s Opaque Layer Mask to avoid double-drawing."
                ));

                ShowIgnoreLayerWarning();
            }

            if (fullOutline)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Effects", EditorStyles.boldLabel);
            
                EditorGUILayout.PropertyField(outlineEffect, new GUIContent(
                    "Outline Effect",
                    "Choose between a solid or gradient outline.\n" +
                    "Gradient uses Color 1 → Color 2 over a distance range."
                ));

                if (HasFlag(outlineEffect.enumValueFlag, OutlineSettingsObj.OutlineEffect.Gradient))
                {
                    EditorGUILayout.Slider(gradientEffectRange, 0.1f, 1000f, new GUIContent(
                        "Gradient Effect Range",
                        "Distance over which to interpolate from Color 1 to Color 2\n" +
                        "when using the Gradient outline effect."
                    ));
                    EditorGUILayout.PropertyField(color1, new GUIContent(
                        "Color 1",
                        "Start color for the gradient outline effect."
                    ));
                    EditorGUILayout.PropertyField(color2, new GUIContent(
                        "Color 2",
                        "End color for the gradient outline effect."
                    ));
                }
                if (HasFlag(outlineEffect.enumValueFlag, OutlineSettingsObj.OutlineEffect.Dashed))
                {
                    EditorGUILayout.PropertyField(dashFrequency, new GUIContent(
                        "Dash Frequency",
                        "Controls the frequency of dashes in the dashed outline effect.\n" +
                        "Higher values create more frequent dashes."
                    ));
                }
                if (HasFlag(outlineEffect.enumValueFlag, OutlineSettingsObj.OutlineEffect.HandDrawn))
                {
                    EditorGUILayout.PropertyField(noiseFrequency, new GUIContent(
                        "Noise Frequency",
                        "Frequency of the noise pattern used in the hand-drawn outline effect.\n" +
                        "Higher values create more detailed noise."
                    ));
                    EditorGUILayout.PropertyField(noiseAmplitude, new GUIContent(
                        "Noise Amplitude",
                        "Amplitude of the noise applied to the outline in the hand-drawn effect.\n" +
                        "Higher values create more pronounced variations."
                    ));
                    EditorGUILayout.PropertyField(noiseSpeed, new GUIContent(
                        "Noise Speed",
                        "Speed at which the noise pattern animates in the hand-drawn outline effect. \n" +
                        "Set to zero for static handdrawn effect."
                    ));
                    EditorGUILayout.PropertyField(noiseOutlineSizeVariation, new GUIContent(
                        "Noise Outline Size Variation",
                        "Controls how much the noise affects the outline size in the hand-drawn effect.\n" +
                        "Higher values create more variation in outline thickness."
                    ));
                }
            
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Advanced", EditorStyles.boldLabel);
            
                EditorGUILayout.PropertyField(steepAngleSettings, new GUIContent(
                    "Steep Angle Settings",
                    "Advanced controls to suppress outlines on steep surfaces.\n" +
                    "Expand to adjust the angle threshold and multiplier for depth-based correction."
                ));
            }
            
            serializedObject.ApplyModifiedProperties();
        }
        
        private bool HasFlag (int enumValue, OutlineSettingsObj.OutlineEffect flag)
        {
            return (enumValue & (int)flag) != 0;
        }

        private void DisplayPerformanceModeHelpBox(OutlineSettingsObj.PerformanceMode performanceModeEnumValueIndex)
        {
            switch (performanceModeEnumValueIndex)
            {
                case OutlineSettingsObj.PerformanceMode.Full_Outline:
                    EditorGUILayout.HelpBox(
                        "Full Outline Mode:\n" +
                        "- Uses both depth and normal information for outlining.\n" +
                        "- Supports all features including effects and transparency.\n" +
                        "- Best quality, but more expensive.",
                        MessageType.Info
                    );
                    break;

                case OutlineSettingsObj.PerformanceMode.Fast_Outline:
                    EditorGUILayout.HelpBox(
                        "Fast Outline Mode:\n" +
                        "- Uses only normals for outlining, no depth.\n" +
                        "- No effects or transparency support.\n" +
                        "- Minimal implementation for better performance",
                        MessageType.Info
                    );
                    break;
            }
        }

        private void ShowIgnoreLayerWarning()
        {
            bool outlineMaskWarning = false;
            var urpAsset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            if (urpAsset != null)
            {
                var renderers = urpAsset.rendererDataList;

                if (renderers != null && renderers.Length > 0)
                {
                    var renderer = renderers[0] as UniversalRendererData;

                    if (renderer != null && (renderer.opaqueLayerMask.value & ignoreOutlineLayers.enumValueFlag) != 0)
                    {
                        EditorGUILayout.HelpBox(
                            "Warning: One or more layers in \"Ignore Outline Layers\" are also included in the URP Opaque Layer Mask and will be rendered twice. " +
                            "Please remove those layers from the URP Opaque Layer Mask to avoid double-drawing.",
                            MessageType.Warning
                        );

                        // ← Add Fix button here
                        if (GUILayout.Button("Fix"))
                            RemoveIgnoreOutlineLayersFromOpaqueMask(ignoreOutlineLayers.enumValueFlag);

                        outlineMaskWarning = true;
                    }
                }
            }

            if (!outlineMaskWarning)
            {
                EditorGUILayout.HelpBox(
                    "Info: Ensure that all layers in \"Ignore Outline Layers\" are removed from the URP Opaque Layer Mask in all URP Pipeline Assets to ensure they are not rendered twice. " +
                    "It is not recommended to change this property at runtime, as it may lead to unexpected behavior.",
                    MessageType.Info
                );
            }
        }
        
        private static void RemoveIgnoreOutlineLayersFromOpaqueMask(int ignoreMask)
        {
            var urpAsset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urpAsset == null) return;

            foreach (var data in urpAsset.rendererDataList)
            {
                if (!(data is UniversalRendererData urd))
                    continue;

                var so = new SerializedObject(urd);
                var prop = so.FindProperty("m_OpaqueLayerMask");  // this is a LayerMask
                if (prop != null)
                {
                    prop.intValue &= ~ignoreMask;
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(urd);
                }
            }

            AssetDatabase.SaveAssets();
        }
        
        private void OpenDocumentation()
        {
            string pdfName = DOCUMENTATION_NAME;

            string[] guids = AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(pdfName));
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path) == pdfName)
                {
                    string fullPath = Path.GetFullPath(path);
                    Application.OpenURL(fullPath);
                    return;
                }
            }

            Debug.LogWarning($"PDF '{pdfName}' not found in Assets.");
        }

        private void DisplayEdgeDetectionHelpBox(OutlineSettingsObj.EdgeDetectionMode edgeDetectionMode)
        {
            switch (edgeDetectionMode)
            {
                case OutlineSettingsObj.EdgeDetectionMode.SimpleGradient:
                    EditorGUILayout.HelpBox(
                        "Simple Gradient:\n" +
                        "- Kernel samples 4 neighbors only.\n" +
                        "- Very cheap (fastest), but a bit noisy.\n" +
                        "- Good if you need max performance and can tolerate some artifacts.",
                        MessageType.Info
                    );
                    break;

                case OutlineSettingsObj.EdgeDetectionMode.Roberts_Cross:
                    EditorGUILayout.HelpBox(
                        "Roberts Cross:\n" +
                        "- 2×2 diagonal kernel (only top‐left vs bottom‐right, and top‐right vs bottom‐left).\n" +
                        "- Extremely fast (fewer texture fetches), produces very thin, jagged edges.\n" +
                        "- Best for ultra‐lightweight, sketchy outlines—but can be noisy on detailed normals/depth.",
                        MessageType.Info
                    );
                    break;

                case OutlineSettingsObj.EdgeDetectionMode.Sobel:
                    EditorGUILayout.HelpBox(
                        "Sobel:\n" +
                        "- 3×3 kernel with center row/column weights of 2.\n" +
                        "- Good balance: smoothed noise (via the 2× weights) and sharp edges.\n" +
                        "- Moderate cost (8 neighborhood samples). The most common choice for clean outlines.",
                        MessageType.Info
                    );
                    break;

                case OutlineSettingsObj.EdgeDetectionMode.Scharr:
                    EditorGUILayout.HelpBox(
                        "Scharr:\n" +
                        "- 3×3 kernel with heavier diagonal weights (10 vs 3).\n" +
                        "- Best diagonal accuracy (rotation invariance) at slightly higher cost.\n" +
                        "- Still 8 samples, but marginally more expensive than Sobel. Visually very similar.",
                        MessageType.Info
                    );
                    break;

                case OutlineSettingsObj.EdgeDetectionMode.Kirsch:
                    EditorGUILayout.HelpBox(
                        "Kirsch (Compass):\n" +
                        "- 3×3 “compass” operator: tests 8 rotated masks, picks max response.\n" +
                        "- Highest cost (8 convolutions × 8 directions) among these options.\n" +
                        "- Produces strong directional edges; use only if you want a stylized, pronounced outline.",
                        MessageType.Info
                    );
                    break;
            }
        }

        private void DisplayAntiAliasingWarning()
        {
            Camera mainCam = Camera.main;
            bool noCameraFound = false;
            
            if (mainCam != null)
            {
                var additionalCamData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (additionalCamData != null)
                {
                    if (additionalCamData.antialiasing == AntialiasingMode.None)
                    {
                        EditorGUILayout.HelpBox(
                            "Warning: Post-processing antialiasing is not enabled on your main camera.\n" +
                            "Outline edges may appear jagged. To fix this, select your camera, " +
                            " and set an Antialiasing Mode " +
                            "(e.g. FXAA/SMAA/TAA).",
                            MessageType.Warning
                        );
                        
                        if (GUILayout.Button("Fix"))
                        {
                            additionalCamData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                            additionalCamData.antialiasingQuality = AntialiasingQuality.Medium;
                        }
                    }
                    else if (!additionalCamData.renderPostProcessing)
                    {
                        EditorGUILayout.HelpBox(
                            "Warning: Your main camera has post-processing disabled. Antialiasing will not be applied.",
                            MessageType.Warning
                        );
                        
                        if (GUILayout.Button("Enable Post-Processing"))
                        {
                            additionalCamData.renderPostProcessing = true;
                        }
                    }
                }
                else
                    noCameraFound = true;
            }
            else
                noCameraFound = true;

            if (noCameraFound)
            {
                EditorGUILayout.HelpBox(
                    "Info: No Main Camera found in the scene. Please manually ensure that Post-processing antialiasing is enabled.",
                    MessageType.Info
                );
            }
        }
    }
}
#endif