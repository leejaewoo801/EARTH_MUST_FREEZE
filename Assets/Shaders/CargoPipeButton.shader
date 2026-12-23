Shader "Factory/Cargo Pipe Button"
{
    Properties { _Tint("Tint", Color) = (0.06, 0.87, 1, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 barycentric : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.barycentric = float3(uv, 1.0 - uv.x - uv.y);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 b = input.barycentric;
                float edge = min(b.x, min(b.y, b.z));
                float aa = max(fwidth(edge), 0.001);
                float rim = 1.0 - smoothstep(0.055 - aa, 0.055 + aa, edge);
                float scan = sin(64.0 * b.z - _Time.y * 4.0);
                half3 fill = _Tint.rgb * (0.82 + 0.12 * scan);
                half3 border = lerp(_Tint.rgb, 1.0, 0.55);
                return half4(lerp(fill, border, rim), lerp(0.64, 1.0, rim));
            }
            ENDHLSL
        }
    }
}
