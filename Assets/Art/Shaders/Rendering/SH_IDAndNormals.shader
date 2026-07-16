Shader "Rendering/IDAndNormals"
{
    Properties
    {
        _Tex ("Texture", 2D) = "white" {}
        _TexScale ("Texture Scale", Vector) = (1, 1, 0, 0)
        _AlphaClipThreshold ("Alpha Clip Threshold", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "IDAndNormals"

            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Tex);
            SAMPLER(sampler_Tex);

            CBUFFER_START(UnityPerMaterial)
                float4 _TexScale;
                float _AlphaClipThreshold;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                
                // Inherit texture scaling from the replaced material
                float2 scale = _TexScale.xy;
                if (scale.x == 0 && scale.y == 0) scale = float2(1, 1);
                output.uv = input.uv * scale;
                
                return output;
            }

            struct FragmentOutput
            {
                float4 idMap     : SV_Target0;
                float4 normalMap : SV_Target1;
            };

            FragmentOutput frag(Varyings input)
            {
                float4 texColor = SAMPLE_TEXTURE2D(_Tex, sampler_Tex, input.uv);
                
                // Dynamically evaluate clipping to prevent background quad overwriting 
                // We purposefully bypass relying on unreliable #if defined(_ALPHATEST_ON) shader keywords
                clip(texColor.a - _AlphaClipThreshold);

                FragmentOutput output;
                output.idMap = input.color;
                output.normalMap = float4(normalize(input.normalWS) * 0.5 + 0.5, 1.0);
                return output;
            }
            ENDHLSL
        }
    }
}
