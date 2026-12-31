Shader "WorldCreation/Horizon"
{
    Properties
    {
        _Ocean ("Ocean", Float) = 0
        _UsePanorama ("Use painted sky", Float) = 0
        _Panorama ("Painted panorama", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float _Ocean, _UsePanorama;
            TEXTURE2D(_Panorama);
            SAMPLER(sampler_Panorama);

            // Palette values below are display RGB. Convert once at the output.
            float tent(float x) { return 1 - abs(2 * frac(x) - 1); }

            float3 alpine(float x, float y, float sun)
            {
                float3 c = lerp(float3(.99,.84,.71), float3(.16,.40,.69), smoothstep(.05,.71,y));
                c += float3(.38,.26,.10) * exp(-sun * 6) + .65 * (1 - smoothstep(.049,.052,sun));

                // Whole-number frequencies hide the seam around the back of the sky.
                float farRidge = .19 + .21*tent(11*x+.17) + .062*tent(37*x) + .025*tent(91*x);
                if (y < farRidge) c = lerp(float3(.45,.52,.68), float3(.84,.81,.87), saturate(.9-2*y));

                float crest = tent(7*x+.69);
                float ridge = .055 + .32*crest + .07*tent(26*x) + .018*tent(95*x);
                float snowLine = .235 + .062*tent(43*x+.6) + .023*tent(153*x);
                float fold = frac(7*x+.69 + (ridge-y)*.37 + .04*tent(40*x));
                if (y < ridge)
                {
                    float light = step(.5,fold);
                    c = lerp(float3(.19,.26,.43), float3(.47,.54,.64), light);
                    if (y > snowLine) c = lerp(float3(.73,.81,.93), float3(1,.96,.88), light);
                    c += .14*saturate(1-4*y);
                }
                float foothills = -.035 + .13*tent(5*x+.3) + .041*tent(21*x);
                if (y < foothills) c = float3(.12,.28,.34) + .12*saturate(1-9*y);
                if (y < -.08 + .11*tent(6*x+.68) + .016*tent(258*x))
                    c = float3(.055,.17,.20);
                return c;
            }

            float3 coast(float3 d, float sun)
            {
                float y = d.y;
                if (y >= 0)
                {
                    float3 c = lerp(float3(1,.67,.40), float3(.79,.44,.56), smoothstep(0,.22,y));
                    c = lerp(c, float3(.18,.22,.50), smoothstep(.14,.72,y));
                    return c + float3(.48,.32,.17)*exp(-sun*5) +
                        float3(.65,.75,.60)*(1-smoothstep(.070,.073,sun));
                }

                float depth = max(.008,-y);
                float2 p = d.xz / depth;
                float wave = sin(13*p.y + 1.6*sin(3*p.x)) + .55*sin(24*p.y - 4*p.x);
                float shine = saturate(dot(normalize(d.xz + .00001), normalize(float2(.36,-1))));
                float3 sea = lerp(float3(.04,.62,.69), float3(.10,.27,.48), exp(-depth*8));
                sea += .065*wave*smoothstep(.025,.09,depth);
                float path = pow(shine, 125) * (.28 + .86*smoothstep(.2,1.3,wave));
                sea += float3(1,.59,.32)*path*smoothstep(.01,.04,depth);
                return lerp(float3(.96,.68,.55), sea, smoothstep(0,.039,depth));
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 d = normalize(input.direction);
                if (_UsePanorama > .5)
                {
                    // Blender environment longitude is measured from +X, viewed along +Y.
                    float2 uv = float2(.5 - atan2(-d.z,-d.x + .000001)/6.2831853,
                                       .5 + asin(clamp(d.y,-1.,1.))/3.14159265);
                    return half4(SAMPLE_TEXTURE2D_LOD(_Panorama,sampler_Panorama,uv,0).rgb,1);
                }
                float angle = atan2(d.x, -d.z + .000001) / 6.2831853;
                float3 sun = normalize(float3(.36, _Ocean > .5 ? .135 : .49, -1));
                float distanceToSun = length(d - sun);
                float3 rgb = _Ocean > .5 ? coast(d, distanceToSun) : alpine(angle, d.y, distanceToSun);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = SRGBToLinear(saturate(rgb));
                #endif
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
