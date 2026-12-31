Shader "WorldCreation/SceneCards"
{
 Properties
 {
    _BaseMap("Subject on white",2D)="white"{}
    _BaseColor("Tint",Color)=(1,1,1,1)
 }
 SubShader
 {
    Tags {"RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout"}
    Cull Off
    Pass
    {
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        struct A { float4 pos:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 tint:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        CBUFFER_END
        V vert(A i)
        {
            V o;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.pos=TransformObjectToHClip(i.pos.xyz);
            o.uv=i.uv;
            Light light=GetMainLight();
            half3 hemi=SampleSH(half3(0,1,0));
            o.tint=(_BaseColor.rgb*(hemi+half3(.09,.17,.21)+light.color*.43))*(.34+.86*i.uv.y);
            return o;
        }
        half4 frag(V i):SV_Target
        {
            half3 p=SAMPLE_TEXTURE2D_BIAS(_BaseMap,sampler_BaseMap,i.uv,-.7).rgb;
            half l=min(p.r,min(p.g,p.b));
            clip(.46-l);
            return half4((p-.8*max(0,l-.07))*i.tint,1);
        }
        ENDHLSL
    }
 }
}
