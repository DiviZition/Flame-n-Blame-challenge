#include "Properties.hlsl"

float NormalBasedDepthCorrection(float3 N, float3 V)
{
    // Calculate the alignment between the normal and view direction.
    // V is (WorldPos - CameraPos), so it points into the scene.
    // dot(N, V) is -1.0 when facing the camera, and 0.0 at grazing angles.
    float NdotV = abs(dot(N, V));

    // Invert the value so that:
    // 0.0 (Facing Camera) -> Returns 0.0 (No correction)
    // 1.0 (Grazing Angle) -> Returns 1.0 (Max correction)
    // This creates a linear gradient based on surface steepness.
    return 1.0 - NdotV;
}

void CalculateUVOffsets(float2 texcoord, float outlineSize)
{
    float2 invScreen = 1.0 / _ScreenParams.xy;
    float2 offset = outlineSize * invScreen;

    uv = texcoord;

    float ox = offset.x;
    float oy = offset.y;

    // Apply the offsets
    uvR  = uv + float2( ox,  0);
    uvL  = uv + float2(-ox,  0);
    uvU  = uv + float2( 0 ,  oy);
    uvD  = uv + float2( 0 , -oy);
    uvRU = uv + float2( ox,  oy);
    uvLU = uv + float2(-ox,  oy);
    uvRD = uv + float2( ox, -oy);
    uvLD = uv + float2(-ox, -oy);
}

void OffsetUV (float2 offset)
{
    uv += offset;

    uvR  += offset;
    uvL  += offset;
    uvU  += offset;
    uvD  += offset;
    uvRU += offset;
    uvLU += offset;
    uvRD += offset;
    uvLD += offset;
}