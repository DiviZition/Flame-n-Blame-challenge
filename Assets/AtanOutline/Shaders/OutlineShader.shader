Shader "AtanOutline/OutlineShader"
{
    HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        //This contains all the methods. In OutlinePass.hlsl you can find vert and frag functions.
        #include "OutlinePass.hlsl"
        #include "NormalFilterPass.hlsl"
        #include "Properties.hlsl"
    ENDHLSL
    
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline" = "UniversalPipeline"}
        LOD 100
        ZWrite Off Cull Off
        
        Pass
        {
            Name "OutlinePass"
            
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            
            HLSLPROGRAM

            #pragma multi_compile_instancing

            //Set the vert and frag functions
            #pragma vertex Vert
            #pragma fragment OutlinePass
            
            ENDHLSL
        }

        Pass
        {
            Name "OutlinePassFast"
            
            HLSLPROGRAM

            #pragma multi_compile_instancing

            //Set the vert and frag functions
            #pragma vertex Vert
            #pragma fragment OutlinePass_Fast
            
            ENDHLSL
        }
    }
}
