Shader "ExitReady/Study Particle"
{
    Properties
    {
        _Flame ("Flame", Float) = 0
        _Tiles ("Atlas grid", Float) = 1
        _Card ("Core billboard", Float) = 0
        _MainTex ("Particle sheet", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Flame, _Tiles, _Card;
            float hash21(float2 p) {
                float3 q = frac(p.xyx * .1031);
                q += dot(q,q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise2(float2 p) {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),
                    lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 texUV=input.uv;
                if (_Card>.5)
                {
                    float index=floor(frac(_Time.y*(.45+_Flame*.8))*_Tiles*_Tiles);
                    float2 cell=float2(fmod(index,_Tiles),_Tiles-1-floor(index/_Tiles));
                    texUV=(cell+input.uv)/_Tiles;
                    input.color=lerp(half4(.21,.22,.24,.68),half4(1,.55,.08,1),_Flame);
                }
                half4 frame=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,texUV);
                float2 p=(_Card>.5 ? input.uv : frac(input.uv*_Tiles))*2-1;
                float2 uv=p*3-float2(0,_Time.y*(.45+_Flame*2));
                float n=noise2(uv)*.65+noise2(uv*2.7)*.35;
                p.x += _Flame*(n-.5)*.48;
                p.x *= 1+_Flame*(.55+p.y*.6);
                float a=saturate((1-length(p)) * (n+.25)*1.65);
                half3 hot=lerp(half3(1,.105,.008),half3(1,.94,.42),a*a);
                // Preserve coverage in the passthrough compositor even on dim atlas frames.
                half mask=saturate(frame.a*(.45+dot(frame.rgb,half3(.25,.5,.25))));
                half coverage=saturate(a*(.7+mask)+mask*.18*saturate(1-length(p)));
                return half4(lerp(input.color.rgb*(.75+.5*frame.rgb),hot,_Flame),input.color.a*coverage);
            }
            ENDHLSL
        }
    }
}
