using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AtanOutline.Management
{
    /// <summary>
    /// This uses a custom inspector, OutlineSettingsEditor.cs
    /// </summary>
    [CreateAssetMenu(fileName = "OutlineSettings", menuName = "AtanOutline/Outline Settings")]
    public class OutlineSettingsObj : ScriptableObject
    {
        public enum PerformanceMode
        {
            Full_Outline,
            Fast_Outline
        }
        
        public enum DrawingMode
        {
            Outline_Depth,
            Outline_Normal,
            Outline_Depth_Normal,
        }        
        
        public enum EdgeDetectionMode
        {
            SimpleGradient,
            Roberts_Cross,
            Sobel,
            Scharr,
            Kirsch,
        }

        public enum OutputMode
        {           
            RawNormal,
            RawDepth,
            Outline,
            RawOutlineBlack,
            RawOutlineWhite,
            Fade,
            RawOutlineDepthNormal
        }

        public enum FadeMode
        {
            None,
            Linear,
            Exponential
        }
        
        //[Header("Drawing")]
        
        public PerformanceMode performanceMode = PerformanceMode.Full_Outline;
        public DrawingMode drawingMode = DrawingMode.Outline_Depth_Normal;
        public EdgeDetectionMode edgeDetectionMode = EdgeDetectionMode.Sobel;
        public OutputMode outputMode = OutputMode.Outline;
        
        //[Header("Outline")]
        
        public float outlineSize = 1f;
        public Color outlineColor = new Color(0f, 0f, 0f, 1f);
        
        public float normalThreshold = 0.4f;
        public float depthThreshold = 0.04f;

        //[Header("Fade")]

        public FadeMode fadeMode = FadeMode.None;
        
        //[Space]

        public float minOutlineDistance = 0f;
        public float maxOutlineDistance = 100f;
        public float outlineDistanceExp = 3f;
        
        //[Header("Rendering")] 

        public bool outlineLayerMask = false;
        public LayerMask ignoreOutlineLayers;
        
        //[Header("Effects")] 
        
        public OutlineEffect outlineEffect = OutlineEffect.None;
            
        [Flags]
        public enum OutlineEffect
        {
            None,
            Gradient = (1 << 0),
            Dashed = (1 << 1),
            HandDrawn = (1 << 2),
        }

        //[Header("Gradient")] 

        public float gradientEffectRange = 100f;
        public Color color1 = Color.cyan;
        public Color color2 = Color.magenta;

        //[Header("Dashed")] 
        
        public float dashFrequency = 10f;        
        
        //[Header("Handdrawn")] 
        
        public float noiseFrequency = 2f;
        public float noiseAmplitude = 0.007f;
        public float noiseSpeed = 0f;
        public float noiseOutlineSizeVariation = 400f;
        
        //[Header("Advanced")] 
        
        public SteepAngleSettings steepAngleSettings;
    }
    
    [Serializable]
    public class SteepAngleSettings
    {
        public float steepAngleMultiplier = 4.8f;
    }
}