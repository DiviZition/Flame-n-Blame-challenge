#include "Properties.hlsl"

/*
 * Edge Detection Filters (Normal & Depth)
 *
 * This file implements multiple edge detection operators for use in the URP outline pass.
 * Each operator has two variants:
 *   • Normal: operates on the scene normals (RGB) to detect silhouette edges based on changes in surface orientation.
 *   • Depth: operates on the linear eye depth buffer to detect edges based on depth discontinuities.
 *
 * Instead of computing a true gradient magnitude (which requires a costly square-root), all functions return either:
 *   – squared gradient (for Normal variants), or
 *   – sum of absolute depth differences (for Depth variants).
 * This avoids expensive sqrt calls and keeps the shaders fast. Each filter samples from a 2D texture
 * (_CameraNormalsTexture for normals, _CameraDepthTexture for depth) using predefined UV offsets (uvLU, uvU, uvRU, uvL, uv, uvR,
 * uvLD, uvD, uvRD, etc.).
 *
 * Available operators:
 *   – SimpleGradient: 4-sample gradient (L, R, U, D)
 *   – Sobel:          3×3 gradient with weights [1, 2, 1]
 *   – Roberts_Cross:  2×2 diagonal gradient
 *   – Scharr:         3×3 gradient with weights [3, 10, 3] for better rotational invariance
 *   – Kirsch:         3×3 “compass” operator (applies 8 directional masks and picks the max response)
 *
 * For each operator, use the Normal variant when comparing surface normals, and the Depth variant for depth-based edges.
 */

float FilterSimpleGradientNormal ()
{
    float4 normal1 = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvR);
    float4 normal2 = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvL);
    float4 normal3 = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvU);
    float4 normal4 = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvD);

    float3 d1 = normal1.xyz - normal2.xyz;
    float3 d2 = normal4.xyz - normal3.xyz;
    
    return dot(d1, d1) + dot(d2, d2);
}

float FilterSimpleGradientDepth ()
{
    float depth1 = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvR).r, _ZBufferParams);
    float depth2 = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvL).r, _ZBufferParams);
    float depth3 = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvU).r, _ZBufferParams);
    float depth4 = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvD).r, _ZBufferParams);
    
    return abs(depth1 - depth2) + abs(depth4 - depth3);
}

float FilterSobelNormal()
{
    float4 nLU = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvLU);
    float4 nU  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvU);
    float4 nRU = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvRU);
    float4 nL  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvL);
    float4 nR  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvR);
    float4 nLD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvLD);
    float4 nD  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvD);
    float4 nRD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvRD);

    float3 Gx = ( nRU.rgb + 2*nR.rgb + nRD.rgb )
               - ( nLU.rgb + 2*nL.rgb + nLD.rgb );
    float3 Gy = ( nLU.rgb + 2*nU.rgb + nRU.rgb )
               - ( nLD.rgb + 2*nD.rgb + nRD.rgb );

    float sobelSq = dot(Gx, Gx) + dot(Gy, Gy);
    return sobelSq * (1.0 / 16.0);
}

float FilterSobelDepth()
{
    float dLU = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvLU).r, _ZBufferParams);
    float dU  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvU ).r, _ZBufferParams);
    float dRU = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvRU).r, _ZBufferParams);
    float dL  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvL ).r, _ZBufferParams);
    float dR  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvR ).r, _ZBufferParams);
    float dLD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvLD).r, _ZBufferParams);
    float dD  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvD ).r, _ZBufferParams);
    float dRD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvRD).r, _ZBufferParams);

    float Gx = ( dRU + 2*dR + dRD ) - ( dLU + 2*dL + dLD );
    float Gy = ( dLU + 2*dU + dRU ) - ( dLD + 2*dD + dRD );
    
    return (abs(Gx) + abs(Gy)) * (1.0 / 4.0);
}

float FilterRobertsNormal()
{
    float4 n    = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uv);
    float4 nR   = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvR);
    float4 nD   = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvD);
    float4 nRD  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvRD);

    float3 Gx = n.rgb   - nRD.rgb;
    float3 Gy = nR.rgb  - nD.rgb;

    float robSq = dot(Gx, Gx) + dot(Gy, Gy);
    return robSq * 0.5;
}

float FilterRobertsDepth()
{
    float d = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uv).r, _ZBufferParams);
    float dR = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvR).r, _ZBufferParams);
    float dD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvD).r, _ZBufferParams);
    float dRD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvRD).r, _ZBufferParams);

    float Gx = d - dRD;
    float Gy = dR - dD;

    return (abs(Gx) + abs(Gy)) * 0.5;
}

float FilterScharrNormal()
{
    float4 nLU = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvLU);
    float4 nU  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvU);
    float4 nRU = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvRU);
    float4 nL  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvL);
    float4 nR  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvR);
    float4 nLD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvLD);
    float4 nD  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvD);
    float4 nRD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvRD);

    float3 Gx = ( 3*nRU.rgb + 10*nR.rgb + 3*nRD.rgb )
               - ( 3*nLU.rgb + 10*nL.rgb + 3*nLD.rgb );
    float3 Gy = ( 3*nLU.rgb + 10*nU.rgb + 3*nRU.rgb )
               - ( 3*nLD.rgb + 10*nD.rgb + 3*nRD.rgb );

    float scharrSq = dot(Gx, Gx) + dot(Gy, Gy);
    return scharrSq * (1.0 / 256.0);
}

float FilterScharrDepth()
{
    float dLU = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvLU).r, _ZBufferParams);
    float dU  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvU ).r, _ZBufferParams);
    float dRU = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvRU).r, _ZBufferParams);
    float dL  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvL ).r, _ZBufferParams);
    float dR  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvR ).r, _ZBufferParams);
    float dLD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvLD).r, _ZBufferParams);
    float dD  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvD ).r, _ZBufferParams);
    float dRD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvRD).r, _ZBufferParams);

    float Gx = ( 3*dRU + 10*dR + 3*dRD )
             - ( 3*dLU + 10*dL + 3*dLD );
    float Gy = ( 3*dLU + 10*dU + 3*dRU )
             - ( 3*dLD + 10*dD + 3*dRD );
    
    return (abs(Gx) + abs(Gy)) * (1.0 / 16.0);
}

float FilterKirschNormal()
{
    float4 nLU = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvLU);
    float4 nU  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvU);
    float4 nRU = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvRU);
    float4 nL  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvL);
    float4 nR  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvR);
    float4 nLD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvLD);
    float4 nD  = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvD);
    float4 nRD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, uvRD);
    
    float3 m0 = (-3)*nLU.rgb + (-3)*nU.rgb + (-3)*nRU.rgb
              + (-3)*nL.rgb  + (-3)*nR.rgb
              + ( 5)*nLD.rgb + ( 5)*nD.rgb  + ( 5)*nRD.rgb;

    float3 m1 = (-3)*nLU.rgb + (-3)*nU.rgb + (-3)*nRU.rgb
              + (-3)*nL.rgb  + (+5)*nR.rgb
              + (-3)*nLD.rgb + (+5)*nD.rgb  + (+5)*nRD.rgb;
    
    float3 m2 = (-3)*nLU.rgb + (-3)*nU.rgb + (+5)*nRU.rgb
              + (-3)*nL.rgb  + (+5)*nR.rgb
              + (-3)*nLD.rgb + (-3)*nD.rgb  + (+5)*nRD.rgb;
    
    float3 m3 = (-3)*nLU.rgb + (+5)*nU.rgb + (+5)*nRU.rgb
              + (-3)*nL.rgb  + (+5)*nR.rgb
              + (-3)*nLD.rgb + (-3)*nD.rgb  + (-3)*nRD.rgb;
    
    float3 m4 = (+5)*nLU.rgb + (+5)*nU.rgb + (+5)*nRU.rgb
              + (-3)*nL.rgb  + (-3)*nR.rgb
              + (-3)*nLD.rgb + (-3)*nD.rgb  + (-3)*nRD.rgb;
    
    float3 m5 = (+5)*nLU.rgb + (+5)*nU.rgb + (-3)*nRU.rgb
              + (+5)*nL.rgb  + (-3)*nR.rgb
              + (-3)*nLD.rgb + (-3)*nD.rgb  + (-3)*nRD.rgb;

    float3 m6 = (+5)*nLU.rgb + (-3)*nU.rgb + (-3)*nRU.rgb
              + (+5)*nL.rgb  + (-3)*nR.rgb
              + (+5)*nLD.rgb + (-3)*nD.rgb  + (-3)*nRD.rgb;

    float3 m7 = (-3)*nLU.rgb + (-3)*nU.rgb + (-3)*nRU.rgb
              + (+5)*nL.rgb  + (-3)*nR.rgb
              + (+5)*nLD.rgb + (+5)*nD.rgb  + (-3)*nRD.rgb;

    float s0 = dot(m0, m0);
    float s1 = dot(m1, m1);
    float s2 = dot(m2, m2);
    float s3 = dot(m3, m3);
    float s4 = dot(m4, m4);
    float s5 = dot(m5, m5);
    float s6 = dot(m6, m6);
    float s7 = dot(m7, m7);

    float maxSq = s0;
    maxSq = max(maxSq, s1);
    maxSq = max(maxSq, s2);
    maxSq = max(maxSq, s3);
    maxSq = max(maxSq, s4);
    maxSq = max(maxSq, s5);
    maxSq = max(maxSq, s6);
    maxSq = max(maxSq, s7);

    return maxSq * (1.0 / 81.0);
}

float FilterKirschDepth()
{
    float dLU = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvLU).r, _ZBufferParams);
    float dU  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvU ).r, _ZBufferParams);
    float dRU = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvRU).r, _ZBufferParams);
    float dL  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvL ).r, _ZBufferParams);
    float dR  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvR ).r, _ZBufferParams);
    float dLD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvLD).r, _ZBufferParams);
    float dD  = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvD ).r, _ZBufferParams);
    float dRD = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_PointClamp, uvRD).r, _ZBufferParams);
    
    float k0 = (-3)*dLU + (-3)*dU  + (-3)*dRU
             + (-3)*dL  + (-3)*dR
             + ( 5)*dLD + ( 5)*dD  + ( 5)*dRD;

    float k1 = (-3)*dLU + (-3)*dU  + (-3)*dRU
             + (-3)*dL  + (+5)*dR
             + (-3)*dLD + (+5)*dD + (+5)*dRD;

    float k2 = (-3)*dLU + (-3)*dU  + (+5)*dRU
             + (-3)*dL  + (+5)*dR
             + (-3)*dLD + (-3)*dD + (+5)*dRD;

    float k3 = (-3)*dLU + (+5)*dU  + (+5)*dRU
             + (-3)*dL  + (+5)*dR
             + (-3)*dLD + (-3)*dD + (-3)*dRD;

    float k4 = (+5)*dLU + (+5)*dU  + (+5)*dRU
             + (-3)*dL  + (-3)*dR
             + (-3)*dLD + (-3)*dD + (-3)*dRD;

    float k5 = (+5)*dLU + (+5)*dU  + (-3)*dRU
             + (+5)*dL  + (-3)*dR
             + (-3)*dLD + (-3)*dD + (-3)*dRD;

    float k6 = (+5)*dLU + (-3)*dU  + (-3)*dRU
             + (+5)*dL  + (-3)*dR
             + (+5)*dLD + (-3)*dD + (-3)*dRD;

    float k7 = (-3)*dLU + (-3)*dU  + (-3)*dRU
             + (+5)*dL  + (-3)*dR
             + (+5)*dLD + (+5)*dD  + (-3)*dRD;

    float maxK = abs(k0);
    maxK = max(maxK, abs(k1));
    maxK = max(maxK, abs(k2));
    maxK = max(maxK, abs(k3));
    maxK = max(maxK, abs(k4));
    maxK = max(maxK, abs(k5));
    maxK = max(maxK, abs(k6));
    maxK = max(maxK, abs(k7));

    return maxK * (1.0 / 9.0);
}