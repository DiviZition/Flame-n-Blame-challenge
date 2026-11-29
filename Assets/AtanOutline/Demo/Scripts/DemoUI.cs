using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AtanOutline.Management;
using AtanOutline.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AtanOutline.Demo
{
    public class DemoUI : MonoBehaviour
    {
        public AtanOutlineFeature outlineFeature;

        public GameObject stylePresets;
        public GameObject drawingMode;
        public GameObject edgeDetectionMode;
        public GameObject outputMode;
        public GameObject fadeMode;
        public GameObject effectMode;

        public Button quitButton;

        public StylePresets currentPreset;
        
        public enum StylePresets
        {
            Off,
            Outline1,
            Outline2,
            Outline3_HighPerformance,
        }

        [Header("Presets")]
        
        public OutlineSettingsObj[] presets;
        
        private void Start()
        {
            if (outlineFeature == null)
            {
                var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (urpAsset == null)
                {
                    Debug.LogError("UniversalRenderPipeline.asset is null; make sure URP is your active pipeline.", this);
                    enabled = false;
                    return;
                }

                var renderers = urpAsset.rendererDataList.ToArray();
                var rendererData = renderers.Length > 0 ? renderers[0] : null;
                if (rendererData == null || rendererData is not UniversalRendererData urd)
                {
                    Debug.LogError("Failed to load default URP renderer data; cannot find outline feature.", this);
                    enabled = false;
                    return;
                }
                
                outlineFeature = urd.rendererFeatures
                    .OfType<AtanOutlineFeature>()
                    .FirstOrDefault();

                if (outlineFeature == null)
                {
                    Debug.LogWarning($"{nameof(AtanOutlineFeature)} was not present; please add it to your URP renderer.", this);
                    enabled = false;
                    return;
                }
            }
            
            outlineFeature.data.settings = presets[0];
            
            SetModeDropdown(drawingMode, "Drawing Mode", outlineFeature.data.settings.drawingMode, OnDrawingModeChanged);
            SetModeDropdown(edgeDetectionMode, "Edge Detection Mode", outlineFeature.data.settings.edgeDetectionMode, OnEdgeDetectionModeChanged);
            SetModeDropdown(outputMode, "Output Mode", outlineFeature.data.settings.outputMode, OnOutputModeChanged);
            SetModeDropdown(fadeMode, "Fade Mode", outlineFeature.data.settings.fadeMode, OnFadeModeChanged);
            SetModeDropdown(effectMode, "Effect Mode", outlineFeature.data.settings.outlineEffect, OnEffectModeChanged);
            
            SetModeDropdown(stylePresets, "Outline", currentPreset, OnStylePresetChanged);

            stylePresets.GetComponentInChildren<Dropdown>().value = 1;
            
            quitButton.onClick.AddListener(() => Application.Quit());
        }

        private void OnStylePresetChanged(Enum obj)
        {
            currentPreset = (StylePresets)obj;
            
            if (outlineFeature.data.settings == null)
            {
                if ((int)this.currentPreset == 0)
                {
                    outlineFeature.data.settings = null;
                    return;
                }
                
                outlineFeature.data.settings = presets[(int)this.currentPreset - 1];
                return;
            }
            
            var effectMode = outlineFeature.data.settings.outlineEffect;
            var fadeMode = outlineFeature.data.settings.fadeMode;
            var drawingMode = outlineFeature.data.settings.drawingMode;
            var edgeDetectionMode = outlineFeature.data.settings.edgeDetectionMode;
            var outputMode = outlineFeature.data.settings.outputMode;

            if ((int)this.currentPreset == 0)
            {
                outlineFeature.data.settings = null;
                return;
            }
            
            outlineFeature.data.settings = presets[(int)this.currentPreset - 1];
            outlineFeature.data.settings.outlineEffect = effectMode;
            outlineFeature.data.settings.fadeMode = fadeMode;
            outlineFeature.data.settings.drawingMode = drawingMode;
            outlineFeature.data.settings.edgeDetectionMode = edgeDetectionMode;
            outlineFeature.data.settings.outputMode = outputMode;
        }

        private void OnEffectModeChanged(Enum obj)
        {
            outlineFeature.data.settings.outlineEffect = (OutlineSettingsObj.OutlineEffect)obj;
        }

        private void OnFadeModeChanged(Enum obj)
        {
            outlineFeature.data.settings.fadeMode = (OutlineSettingsObj.FadeMode)obj;
        }

        private void OnOutputModeChanged(Enum obj)
        {
            outlineFeature.data.settings.outputMode = (OutlineSettingsObj.OutputMode)obj;
        }

        private void OnEdgeDetectionModeChanged(Enum obj)
        {
            outlineFeature.data.settings.edgeDetectionMode = (OutlineSettingsObj.EdgeDetectionMode)obj;
        }

        private void OnDrawingModeChanged(Enum obj)
        {
            outlineFeature.data.settings.drawingMode = (OutlineSettingsObj.DrawingMode)obj;
        }

        private void SetModeDropdown(GameObject obj, string name, Enum options, Action<Enum> onPress)
        {
            Text text = obj.transform.GetChild(0).GetComponent<Text>();
            text.text = name;
            
            Dropdown dropdown = obj.GetComponentInChildren<Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(Enum.GetNames(options.GetType()).ToList());
            dropdown.value = (int)Enum.Parse(options.GetType(), options.ToString());
            dropdown.RefreshShownValue();
            
            dropdown.onValueChanged.AddListener((index) =>
            {
                Enum selected = (Enum)Enum.GetValues(options.GetType()).GetValue(index);
                onPress(selected);
            });
        }
    }
}