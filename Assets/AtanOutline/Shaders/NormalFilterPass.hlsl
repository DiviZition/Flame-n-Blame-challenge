#include "Properties.hlsl"

float4 NormalFilterPass (Varyings input) : SV_TARGET 
{
    return SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_PointClamp, input.texcoord);
}