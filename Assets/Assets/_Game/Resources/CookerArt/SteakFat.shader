Shader "Cooker/SteakFatLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Meat grain", 2D) = "white" {}
        [MainColor] _BaseColor("Lean color", Color) = (1,1,1,1)
        _BumpMap("Meat normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = .35
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Lean smoothness", Range(0,1)) = .3
        _FatColor("Fat color", Color) = (1,.94,.79,1)
        _FatSmoothness("Fat smoothness", Range(0,1)) = .5
        _FatMaskMin("Original volume minimum", Vector) = (0,0,0,0)
        _FatMaskSize("Original volume size", Vector) = (1,1,1,0)
        _FatRemaining("Remaining fat", Range(0,1)) = 1
        _FatEnabled("Fat mask enabled", Float) = 1
        [HideInInspector] _Cutoff("Cutoff", Float) = .5
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _ZWrite("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "Queue"="Geometry" }
        Pass
        {
            Name "SteakForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _FatColor;
                half _BumpScale, _Metallic, _Smoothness, _FatSmoothness, _FatRemaining, _FatEnabled;
                float4 _FatMaskMin, _FatMaskSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
                half fog : TEXCOORD5;
                half3 vertexLighting : TEXCOORD6;
            };
            Varyings Vert(Attributes v)
            {
                Varyings i;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                i.positionCS = pos.positionCS;
                i.positionWS = pos.positionWS;
                i.normalWS = n.normalWS;
                i.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                i.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                i.positionOS = v.positionOS.xyz;
                i.fog = ComputeFogFactor(pos.positionCS.z);
                i.vertexLighting = VertexLighting(pos.positionWS,n.normalWS);
                return i;
            }

            // Tile-free coherent noise in 3D. A cut exposes the same irregular
            // veins rather than inventing another 2D stripe pattern.
            float Hash3(float3 p)
            {
                p = frac(p * .3183099 + .173);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }
            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f*f*(3.0-2.0*f);
                float a = lerp(Hash3(i),Hash3(i+float3(1,0,0)),f.x);
                float b = lerp(Hash3(i+float3(0,1,0)),Hash3(i+float3(1,1,0)),f.x);
                float c = lerp(Hash3(i+float3(0,0,1)),Hash3(i+float3(1,0,1)),f.x);
                float d = lerp(Hash3(i+float3(0,1,1)),Hash3(i+float3(1,1,1)),f.x);
                return lerp(lerp(a,b,f.y),lerp(c,d,f.y),f.z);
            }

            // Evaluate in the original steak, not per face, cut, or world position.
            // A rounded edge and a freshly exposed face share the same 3D pattern.
            half FatMask(float3 q)
            {
                float rem = saturate(_FatRemaining);
                float ripple = .035*(Noise3(float3(q.xy*float2(7.0,3.8),1.37))-.5) + .006*sin(q.x*31.0+q.y*8.0);
                float width = (.10 + ripple) * rem;
                float capDist = q.z - (1.0-width);
                float aa = max(fwidth(capDist), .002);
                float cap = smoothstep(-aa,aa,capDist) * smoothstep(.005,.045,rem);
                // A few restrained, branching pale veins in the lean. These are
                // volume-defined, so cutting cannot generate fresh marbling.
                float3 warp = float3(Noise3(q*7.0),Noise3(q*7.0+21.7),Noise3(q*7.0+43.1));
                float veins = abs(Noise3(q*float3(10.0,7.0,8.0) + warp*1.9)-.5);
                float vd = .036 * rem - veins;
                float branch = smoothstep(.30,.70,Noise3(q*5.7+14.2));
                float marble = smoothstep(-max(fwidth(vd),.008),max(fwidth(vd),.008),vd)*branch*.40*rem;
                return saturate(max(cap,marble) * _FatEnabled);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 original = _FatMaskMin.xyz + saturate(i.positionOS+.5) * _FatMaskSize.xyz;
                half fat = FatMask(original);
                half3 grain = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv), _BumpScale * lerp(1.0,.38,fat));
                half3 bitangent = i.tangentWS.w * cross(i.normalWS,i.tangentWS.xyz);
                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS,half3x3(i.tangentWS.xyz,bitangent,i.normalWS)));
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.bakedGI = SampleSH(input.normalWS);
                input.shadowMask = half4(1,1,1,1);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.fogCoord = i.fog;
                input.vertexLighting = i.vertexLighting;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(_BaseColor.rgb*grain, _FatColor.rgb*lerp(half3(1,1,1),grain,.24), fat);
                surface.normalTS = normalTS;
                surface.metallic = 0;
                surface.smoothness = lerp(_Smoothness,_FatSmoothness,fat);
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 c = UniversalFragmentPBR(input,surface);
                c.rgb = MixFog(c.rgb,input.fogCoord);
                return c;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
