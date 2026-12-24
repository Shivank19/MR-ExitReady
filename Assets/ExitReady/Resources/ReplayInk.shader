Shader "ExitReady/ReplayInk"
{
    Properties { _Color ("Color",Color) = (1,1,1,1)
        _UseFade ("Beam fade",Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 pos:POSITION; half4 tint:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; half fade:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            half4 _Color;
            half _UseFade;
            Output vert(Input v)
            {
                Output o=(Output)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.fade=lerp(1.0h,v.tint.a,_UseFade);
                return o;
            }
            half4 frag(Output i):SV_Target { return half4(_Color.rgb,_Color.a*i.fade); }
            ENDHLSL
        }
    }
}
