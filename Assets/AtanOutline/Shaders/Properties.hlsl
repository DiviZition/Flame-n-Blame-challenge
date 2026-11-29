#ifndef PROPERTIES_DEFINED
#define PROPERTIES_DEFINED

/*
 * This file contains the properties used in the outline shader.
 */

//All the properties that get set from the C# side
float _OutlineSize;
float _NormalThreshold;
float _DepthThreshold;
float _MinOutlineDistance;
float _MaxOutlineDistance;
float _OutlineDistanceExp;
float _SteepAngleMultiplier;
float _GradientEffectRange;
float _DashFrequency;
float _NoiseFrequency;
float _NoiseAmplitude;
float _NoiseSpeed;
float _NoiseOutlineSizeVariation;
float4 _OutlineColor;
float4 _OutlineColor1;
float4 _OutlineColor2;
int _DrawingMode;
int _FilterMode;
int _OutputMode;
int _FadeMode;
int _EffectMode;

//We define these offsets for the ease of use in the kernels
float2 uv;
float2 uvR;
float2 uvL;
float2 uvU;
float2 uvD;
float2 uvLU;
float2 uvRU;
float2 uvLD;
float2 uvRD;

//TEXTURE2D_X is a macro that is automatically handles VR Stereo rendering
//In case of VR single instance rendering, this will be a Texture2DArray internally
TEXTURE2D_X(_CameraDepthTexture);
TEXTURE2D_X(_CameraNormalsTexture);

#endif