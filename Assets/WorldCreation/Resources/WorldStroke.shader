Shader "WorldCreation/WorldStroke"
{
 SubShader
 {
    Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True"}
    Blend SrcAlpha OneMinusSrcAlpha
    ZWrite Off
    Offset -2,-2
    Cull Off
    Pass
    {
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct A { float4 pos:POSITION; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos:SV_POSITION; half4 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
        V vert(A i)
        {
            V o;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.pos=TransformObjectToHClip(i.pos.xyz);
            o.color=i.color;
            return o;
        }
        half4 frag(V i):SV_Target { return i.color; }
        ENDHLSL
    }
 }
}
