Shader "Cooker/SteakFatLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Meat grain", 2D) = "white" {}
        [MainColor] _BaseColor("Lean color", Color) = (1,1,1,1)
        _BumpMap("Meat normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = .7
        _CrustMap("Crust detail (shade/contact/char)", 2D) = "gray" {}
        _CrustNormal("Crust normal", 2D) = "bump" {}
        _CrustBumpScale("Crust normal strength", Float) = .8
        _SkinMap("Potato skin", 2D) = "white" {}
        _SkinNormal("Potato skin normal", 2D) = "bump" {}
        _SkinColor("Skin color", Color) = (.78,.57,.34,1)
        _FoodKind("Food kind", Float) = 0
        _FaceCut("Cut face", Float) = 0
        _FaceIndex("Face index", Float) = 0
        _Browning("Browning", Float) = 0
        _BandDepthA("Gray band U D L R", Vector) = (0,0,0,0)
        _BandDepthB("Gray band F B", Vector) = (0,0,0,0)
        _CrustA("Neighbor browning U D L R", Vector) = (0,0,0,0)
        _CrustB("Neighbor browning F B", Vector) = (0,0,0,0)
        _Dimensions("Piece dimensions (m)", Vector) = (.25,.08,.15,0)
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
            TEXTURE2D(_CrustMap); SAMPLER(sampler_CrustMap);
            TEXTURE2D(_CrustNormal); SAMPLER(sampler_CrustNormal);
            TEXTURE2D(_SkinMap); SAMPLER(sampler_SkinMap);
            TEXTURE2D(_SkinNormal); SAMPLER(sampler_SkinNormal);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _FatColor, _SkinColor;
                half _BumpScale, _Metallic, _Smoothness, _FatSmoothness, _FatRemaining, _FatEnabled;
                float4 _FatMaskMin, _FatMaskSize;
                half _FoodKind, _FaceCut, _FaceIndex, _Browning, _CrustBumpScale;
                float4 _BandDepthA, _BandDepthB, _CrustA, _CrustB, _Dimensions;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 surfaceInfo : TEXCOORD1;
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
                half exterior : TEXCOORD7;
                half3 normalOS : TEXCOORD8;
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
                i.exterior = v.surfaceInfo.x;
                i.normalOS = v.normalOS;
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
            // World-meter distances avoid the same gray band occupying
            // an entire thin fry/steak slice merely because it was scaled.
            float Band(float d,float depth,float ripple)
            {
                float aa = max(fwidth(d),.00025);
                float edge = depth * (1.0+ripple);
                return step(.00012,depth)*(1.0-smoothstep(max(0.0,edge-aa),edge+aa,d));
            }
            float Border(float d,float b,float face)
            {
                float aa=max(fwidth(d),.0003);
                float onNeighbor=step(.49,abs(_FaceIndex-face));
                // A dark 1–2 mm surface shell, with gray band underneath.
                float thin=1.0-smoothstep(.00065-aa,.0019+aa,d);
                return b*thin*onNeighbor;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 local = saturate(i.positionOS+.5);
                float3 original = _FatMaskMin.xyz + local * _FatMaskSize.xyz;
                float3 low = local*abs(_Dimensions.xyz);
                float3 high = (1.0-local)*abs(_Dimensions.xyz);
                // The organic contour sits slightly inside the proxy on
                // rounded sides. This small offset keeps the surface band
                // attached visually to that actual contour.
                float3 lo = max(0.0,low-.00065);
                float3 hi = max(0.0,high-.00065);
                half potato = step(.5,_FoodKind);
                half fat = 0;
                if (potato < .5 && _FatEnabled > .5) fat=FatMask(original);

                half3 grain = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 crustData = SAMPLE_TEXTURE2D(_CrustMap,sampler_CrustMap,i.uv).rgb;
                half skin=potato*saturate(i.exterior);
                half3 color = _BaseColor.rgb * lerp(half3(.68,.68,.68),half3(1.27,1.27,1.27),grain);
                half3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),
                    _BumpScale*lerp(1.0,.38,fat));
                if (potato>.5)
                {
                    half3 peel=SAMPLE_TEXTURE2D(_SkinMap,sampler_SkinMap,i.uv).rgb;
                    half3 skinN=UnpackNormalScale(SAMPLE_TEXTURE2D(_SkinNormal,sampler_SkinNormal,i.uv),.85);
                    color=lerp(color,_SkinColor.rgb*lerp(half3(.57,.57,.57),half3(1.35,1.35,1.35),peel),skin);
                    normalTS=normalize(lerp(normalTS,skinN,skin));
                }
                else
                {
                    // Time and temperature earned the six penetration depths.
                    // Subtle 3D noise follows the original muscle volume.
                    float ripple=(Noise3(original*float3(23,28,21))-.5)*.27;
                    float band=max(max(Band(hi.y,_BandDepthA.x,ripple),Band(lo.y,_BandDepthA.y,ripple)),
                               max(Band(lo.x,_BandDepthA.z,ripple),Band(hi.x,_BandDepthA.w,ripple)));
                    band=max(band,max(Band(hi.z,_BandDepthB.x,ripple),Band(lo.z,_BandDepthB.y,ripple)));
                    half3 gray=half3(.30,.205,.152)*lerp(.79,1.10,grain.r);
                    color=lerp(color,gray,band*.94);
                }

                float edge=max(max(Border(hi.y,_CrustA.x,0),Border(lo.y,_CrustA.y,1)),
                               max(Border(lo.x,_CrustA.z,2),Border(hi.x,_CrustA.w,3)));
                edge=max(edge,max(Border(hi.z,_CrustB.x,4),Border(lo.z,_CrustB.y,5)));
                // At a curved original exterior exposed by the clipping mesh,
                // use the neighboring original face's browning, not the fresh
                // cut's zero-browning value.
                float3 n=normalize(i.normalOS);
                float3 w=abs(n);w=w*w;w=w*w;w/=max(.001,w.x+w.y+w.z);
                float3 positive=float3(_CrustA.w,_CrustA.x,_CrustB.x);
                float3 negative=float3(_CrustA.z,_CrustA.y,_CrustB.y);
                float extCrust=dot(w,lerp(negative,positive,step(0,n)));
                edge=max(edge,extCrust*saturate(i.exterior));
                float b=max(_Browning,edge*_FaceCut);

                // Contact islands become caramelized gradually, with
                // independent normal/roughness/detail masks. Avoid the old
                // flat orange/brown color swap as the steak enters the pan.
                half coverage=smoothstep(.035,.50,b+(crustData.g-.5)*.27)*smoothstep(0,.12,b);
                half roast=smoothstep(.28,1.10,b+(crustData.g-.5)*.18);
                half charring=smoothstep(.85,1.7,b+(crustData.b-.5)*.64);
                half3 beefCrust=lerp(half3(.39,.17,.052),half3(.115,.037,.011),roast);
                beefCrust*=lerp(.50,1.42,crustData.r);
                beefCrust=lerp(beefCrust,half3(.019,.011,.007),charring*lerp(.40,.98,crustData.b));
                half3 fryCrust=lerp(half3(.91,.57,.16),half3(.48,.205,.034),roast);
                fryCrust*=lerp(.66,1.22,crustData.r);
                fryCrust=lerp(fryCrust,half3(.08,.034,.012),charring*.88);
                fryCrust=lerp(fryCrust,fryCrust*half3(.75,.68,.56),skin*.55);
                half3 cookedCrust=lerp(beefCrust,fryCrust,potato);
                color=lerp(color,cookedCrust,coverage);
                half3 crustN=UnpackNormalScale(SAMPLE_TEXTURE2D(_CrustNormal,sampler_CrustNormal,i.uv),_CrustBumpScale);
                normalTS=normalize(lerp(normalTS,crustN,coverage));

                // Rendered fat maintains its own color, wet sheen and mask.
                // Marbling becomes subdued under the strongly seared crust.
                half fatBlend=fat*lerp(1.0,.40,coverage);
                color=lerp(color,_FatColor.rgb*lerp(half3(.82,.82,.82),half3(1.1,1.1,1.1),grain),fatBlend);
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
                surface.albedo = color;
                surface.normalTS = normalTS;
                surface.metallic = 0;
                half baseSmooth=lerp(_Smoothness,.19,skin);
                half crustSmooth=lerp(.37,.23,potato)+(.5-crustData.b)*.20;
                surface.smoothness = lerp(lerp(baseSmooth,crustSmooth,coverage),_FatSmoothness,fatBlend);
                surface.occlusion = lerp(1.0,lerp(.78,1.0,crustData.r),coverage);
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
