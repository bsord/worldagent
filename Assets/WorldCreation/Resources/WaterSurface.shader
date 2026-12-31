Shader "WorldCreation/WaterSurface"
{
    Properties
    {
        _BaseColor ("Deep color",Color)=(0.02,0.14,0.19,1)
        _Panorama ("Sky",2D)="black"{}
        _Ripples ("Ripple slopes",2D)="gray"{}
        _Strength ("Strength",Range(0,1))=.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w=TransformObjectToWorld(i.p.xyz);
                o.p=TransformWorldToHClip(o.w);
                return o;
            }
            TEXTURE2D(_Panorama);SAMPLER(sampler_Panorama);
            TEXTURE2D(_Ripples);SAMPLER(sampler_Ripples);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Strength;
            CBUFFER_END
            half4 frag(V input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 st=input.w.xz;
                float t=_Time.y;
                half2 slope=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,st*float2(.16,.27)+t*float2(.012,.018)).rg-.5;
                slope+=.55*(SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,st.yx*float2(.51,.31)+t*float2(-.033,.008)).gr-.5);
                half3 n=normalize(half3(slope.x*_Strength,1,slope.y*_Strength));
                float3 view=GetWorldSpaceNormalizeViewDir(input.w);
                float3 r=reflect(-view,n);
                float2 uv=float2(.5-atan2(-r.z,-r.x+.00001)/6.2831853,.5+asin(saturate(r.y))/3.14159265);
                half3 sky=SAMPLE_TEXTURE2D_LOD(_Panorama,sampler_Panorama,uv,1.5).rgb;
                half f=.065+.83*pow(1-saturate(dot(n,view)),4);
                Light sun=GetMainLight();
                half sparkle=pow(saturate(dot(r,sun.direction)),160);
                return half4(lerp(_BaseColor.rgb*(.74+slope.y*.26),sky,f)+sun.color*sparkle*.9,1);
            }
            ENDHLSL
        }
    }
}
