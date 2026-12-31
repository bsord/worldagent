Shader "WorldCreation/ReliefBake"
{
    Properties { _MainTex("Albedo",2D)="white"{} }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment bake
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Slope;
            float heightAt(float2 uv)
            {
                return sqrt(max(.001,dot(tex2D(_MainTex,uv).rgb,float3(.2126,.7152,.0722))));
            }
            float4 bake(v2f_img i):SV_Target
            {
                float2 dx=float2(_MainTex_TexelSize.x,0),dy=float2(0,_MainTex_TexelSize.y);
                float2 slope=float2(heightAt(i.uv-dx)-heightAt(i.uv+dx),heightAt(i.uv-dy)-heightAt(i.uv+dy));
                return float4(normalize(float3(slope*_Slope,1))*.5+.5,1);
            }
            ENDCG
        }
    }
}
