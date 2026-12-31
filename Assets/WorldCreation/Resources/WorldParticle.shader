Shader "WorldCreation/WorldParticle"
{
 Properties
 {
    _Dst("Destination blend (10 alpha, 1 additive)",Float)=10
 }
 SubShader
 {
    Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
    Blend SrcAlpha [_Dst]
    ZWrite Off
    Cull Off
    Pass
    {
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct A { float4 pos:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
        CBUFFER_START(UnityPerMaterial)
        float _Dst;
        CBUFFER_END
        V vert(A i)
        {
            V o;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.pos=TransformObjectToHClip(i.pos.xyz);
            o.color=i.color;
            o.uv=i.uv;
            return o;
        }
        half4 frag(V i):SV_Target
        {
            // Soft round sprite without a texture.
            half2 d=i.uv*2-1;
            half a=saturate(1-dot(d,d));
            return half4(i.color.rgb,i.color.a*a*a);
        }
        ENDHLSL
    }
 }
}
