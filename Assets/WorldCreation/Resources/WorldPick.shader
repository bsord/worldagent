Shader "WorldCreation/WorldPick"
{
 Properties
 {
    _Color("Color",Color)=(.3,1,.85,.4)
 }
 SubShader
 {
    Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True"}
    Blend SrcAlpha One
    ZWrite Off
    ZTest LEqual
    Offset -1,-1
    Cull Off
    Pass
    {
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct A { float4 pos:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos:SV_POSITION; half rim:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
        CBUFFER_START(UnityPerMaterial)
        half4 _Color;
        CBUFFER_END
        V vert(A i)
        {
            V o;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 world=TransformObjectToWorld(i.pos.xyz);
            o.pos=TransformWorldToHClip(world);
            // Brighter toward silhouettes so the pointed shape reads without hiding its surface.
            half facing=abs(dot(normalize(TransformObjectToWorldNormal(i.normal)),normalize(GetWorldSpaceViewDir(world))));
            o.rim=.35+.65*(1-facing);
            return o;
        }
        half4 frag(V i):SV_Target
        {
            return half4(_Color.rgb,_Color.a*i.rim);
        }
        ENDHLSL
    }
 }
}
