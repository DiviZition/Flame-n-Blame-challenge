/*
 * This is the main outline shader
 */

#include "EdgeDetection.hlsl"
#include "Properties.hlsl"
#include "Utils.hlsl"
#include "SimplexNoise3D.hlsl"

//The OutlinePrePass runs in the first stage and outputs to the outlineTexture
float4 OutlinePass (Varyings input) : SV_Target
{
    //Vr stuff macro
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    
    float outlineSize = _OutlineSize;
    
    //Sample the current color, depth and normal from the framebuffer and textures
    float currentDepthRaw = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, input.texcoord).r;
    float3 currentNormal = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, input.texcoord).xyz;

    //Calculate worldPosDepth
    #if !defined(UNITY_REVERSED_Z)
    // Remap 0..1 to -1..1 for OpenGL platforms (WebGL)
    float worldPosDepth = currentDepthRaw * 2.0 - 1.0;
    #else
    float worldPosDepth = currentDepthRaw;
    #endif
    
    //Convert the raw depth (0-1) into linear eye-space distance
    float persDepth = LinearEyeDepth(currentDepthRaw, _ZBufferParams);
    //For Orthographic cameras, we dont use LinearEyeDepth, but instead lerp between the clipping planes
    #if UNITY_REVERSED_Z
    //We only manually revert here after LinearEyeDepth, since LinearEyeDepth already does this internally
    currentDepthRaw = 1 - currentDepthRaw;
    #endif
    float orthoDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, currentDepthRaw) * 0.005;
    //Based on the cameratype we use the right depth
    float currentDepth = lerp(persDepth, orthoDepth, unity_OrthoParams.w);
    
    float3 worldPos = ComputeWorldSpacePosition(input.texcoord, worldPosDepth, UNITY_MATRIX_I_VP);
    float safeDepth = max(currentDepth, 1.0); 
    
    if (_EffectMode & (1 << 2)) //Handdrawn effect: Use noise to change outlineSize
    {
        float3 timedWorldPos = worldPos * _NoiseFrequency + (float3)_Time.y * _NoiseSpeed;
        float noise = SimplexNoise(timedWorldPos);
    
        float scaledAmplitude = _NoiseAmplitude / safeDepth;
    
        outlineSize += noise * scaledAmplitude * _NoiseOutlineSizeVariation;
    }

    //This loads the offsets (uvR, uvL, ...) based on the OutlineSize and the input texcoord (uv)
    CalculateUVOffsets(input.texcoord, outlineSize);

    if (_EffectMode & (1 << 2)) //Handdrawn effect: Use noise to change UV offsets as well
    {
        float3 timedWorldPos = worldPos * _NoiseFrequency + (float3)_Time.y * _NoiseSpeed;
        float noise = SimplexNoise(timedWorldPos);
    
        float safeDepth = max(currentDepth, 1.0); 
        float scaledAmplitude = _NoiseAmplitude / safeDepth;
    
        OffsetUV(noise * scaledAmplitude);
    }
    
    //Calculate the outline normal and depth value
    float outlineNormal = 0;
    float outlineDepth = 0;
    
    if (_FilterMode == 0)
    {
        outlineNormal = FilterSimpleGradientNormal();
        outlineDepth = FilterSimpleGradientDepth();
    }
    else if (_FilterMode == 1)
    {
        outlineNormal = FilterRobertsNormal();
        outlineDepth = FilterRobertsDepth();
    }
    else if (_FilterMode == 2)
    {
        outlineNormal = FilterSobelNormal();
        outlineDepth = FilterSobelDepth();
    }
    else if (_FilterMode == 3)
    {
        outlineNormal = FilterScharrNormal();
        outlineDepth = FilterScharrDepth();
    }
    else if (_FilterMode == 4)
    {
        outlineNormal = FilterKirschNormal();
        outlineDepth = FilterKirschDepth();
    }
    
    float3 viewDir = normalize(worldPos - _WorldSpaceCameraPos);
    
    //Depth correction is used to minimize depth outlines on steep angles, to avoid black surfaces
    float depthCorrection = NormalBasedDepthCorrection(currentNormal, viewDir);
    depthCorrection *= _SteepAngleMultiplier;
    depthCorrection += 1;

    float2 invScreen = 1.0 / _ScreenParams.xy;
    float  pixelScale  = max(invScreen.x, invScreen.y);
    
    depthCorrection *= pixelScale * 1000;
    
    float depthThreshold = pow(_DepthThreshold * (currentDepth + 1) * depthCorrection, 2);
    float normalThreshold = _NormalThreshold * _NormalThreshold;

    outlineNormal = step(normalThreshold, outlineNormal);
    outlineDepth = step(depthThreshold, outlineDepth);
    
    float outline = 0;

    if (_DrawingMode == 0)
        outline = outlineDepth;
    else if (_DrawingMode == 1)
        outline = outlineNormal;
    else if (_DrawingMode == 2)
        outline = max(outlineDepth, outlineNormal);

    outline = saturate(outline);
    
    //Calculate the fade based on the current depth
    float fade = 1;

    if (_FadeMode == 1) //Linear
        fade = saturate(1 - (currentDepth - _MinOutlineDistance) / (_MaxOutlineDistance - _MinOutlineDistance));
    if (_FadeMode == 2) //Exponential
        fade = saturate(pow(saturate(1 - (currentDepth - _MinOutlineDistance) / (_MaxOutlineDistance - _MinOutlineDistance)), _OutlineDistanceExp));

    outline *= fade;
    
    float4 outlineColor = _OutlineColor;
    
    //Outline effects
    if (_EffectMode & (1 << 0)) //Gradient Effect
    {
        outlineColor = lerp(_OutlineColor1, _OutlineColor2, currentDepth / _GradientEffectRange);
    }
    
    if (_EffectMode & (1 << 1)) //Dash Effect
    {
        float3 wf = worldPos * _DashFrequency;
        int3 cell = int3(floor(wf + 0.5)); 
    
        bool white = (((cell.x & 1) ^ (cell.y & 1) ^ (cell.z & 1)) != 0);
    
        outlineColor.a *= white ? 1 : 0;
    }
    
    //Uses alpha blending, so our alpha value is the outline intensity, and the RGB is the outline color
    
    if (_OutputMode == 0) //Debug: Normals
            return float4((currentNormal + 1) * 0.5, 1);

    if (_OutputMode == 1) //Debug: Depth
            return float4(currentDepth / 100, currentDepth / 100, currentDepth / 100, 1);

    if (_OutputMode == 2) //Outline
        return float4(outlineColor.rgb, outline * outlineColor.a);
    
    if (_OutputMode == 3) //Raw Outline black
        return float4(lerp(float3(0.8, 0.8, 0.8), float3(0.2, 0.2, 0.2), outline), 1);

    if (_OutputMode == 4) //Raw Outline white
    {
        float3 col = lerp(float4(0.2, 0.2, 0.2, 1), float4(0.8, 0.8, 0.8, 1), outline);
        return float4(col, 1);
    }

    if (_OutputMode == 5) //Debug: Fade
        return fade; 

    if (_OutputMode == 6) //Debug: Visualize depth or normal
    {
        float4 baseGrey = float4(0.5, 0.5, 0.5, 1);
        
        // Calculate the debug color
        float4 debugColor = float4(
            sign(saturate(outlineNormal)) * (1 - sign(saturate(outlineDepth))),
            sign(saturate(outlineDepth)) * (1 - sign(saturate(outlineNormal))),
            sign(saturate(outlineNormal)) * sign(saturate(outlineDepth)), 
            1
        );

        float mask = saturate(saturate(outlineNormal) + saturate(outlineDepth));
        
        return lerp(baseGrey, debugColor, mask);
    }

    // FALLBACK
    return float4(0, 0, 0, 0);
}

//A more lightweight outline pass, that only uses normals and doesn't read color
float4 OutlinePass_Fast (Varyings input) : SV_Target
{
    //Vr stuff macro
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    
    //This loads the offsets (uvR, uvL, ...) based on the OutlineSize and the input texcoord (uv)
    CalculateUVOffsets(input.texcoord, _OutlineSize);

    //Sample the current color, depth and normal from the framebuffer and textures
    float currentDepthRaw = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uv).r;

    //Convert the raw depth (0-1) into linear eye-space distance
    float persDepth = LinearEyeDepth(currentDepthRaw, _ZBufferParams);
    //For Orthographic cameras, we dont use LinearEyeDepth, but instead lerp between the clipping planes
    #if UNITY_REVERSED_Z
    //We only manually revert here, since LinearEyeDepth already does this internally
    currentDepthRaw = 1 - currentDepthRaw;
    #endif
    float orthoDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, currentDepthRaw) * 0.005;
    //Based on the cameratype we use the right depth
    float currentDepth = lerp(persDepth, orthoDepth, unity_OrthoParams.w);

    //Calculate the outline normal and depth value
    float outlineNormal = 0;
    
    if (_FilterMode == 0)
        outlineNormal = FilterSimpleGradientNormal();
    else if (_FilterMode == 1)
        outlineNormal = FilterRobertsNormal();
    else if (_FilterMode == 2)
        outlineNormal = FilterSobelNormal();
    else if (_FilterMode == 3)
        outlineNormal = FilterScharrNormal();
    else if (_FilterMode == 4)
        outlineNormal = FilterKirschNormal();
    
    float normalThreshold = _NormalThreshold * _NormalThreshold;

    outlineNormal = step(normalThreshold, outlineNormal);
    
    float outline = saturate(outlineNormal);
    
    float fade = 1;

    if (_FadeMode == 1) //Linear
        fade = saturate(1 - (currentDepth - _MinOutlineDistance) / (_MaxOutlineDistance - _MinOutlineDistance));
    if (_FadeMode == 2) //Exponential
        fade = saturate(pow(saturate(1 - (currentDepth - _MinOutlineDistance) / (_MaxOutlineDistance - _MinOutlineDistance)), _OutlineDistanceExp));

    outline *= fade;
    
    float4 outlineColor = _OutlineColor;

    clip(outline - 0.5);

    return outlineColor;
}