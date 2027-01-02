Shader "Cooker/SeasoningSurface"
{
    Properties
    {
        _BaseColor ("Base color", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 shadowCoord : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.shadowCoord = GetShadowCoord(p);
                o.color = v.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                Light light = GetMainLight(i.shadowCoord);
                half3 view = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                half3 halfway = SafeNormalize(view + light.direction);
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half diffuse = saturate(dot(n,light.direction));
                half spec = pow(saturate(dot(n,halfway)), lerp(10.0h,48.0h,_Smoothness)) *
                            _Smoothness * 0.20h * diffuse;
                half3 ambient = max(SampleSH(n),half3(.13h,.13h,.13h));
                half3 albedo = i.color.rgb * _BaseColor.rgb;
                return half4(albedo*(ambient + light.color*diffuse*atten) +
                             light.color*spec*atten,1);
            }
            ENDHLSL
        }
    }
}
