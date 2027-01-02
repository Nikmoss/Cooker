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
        _CrustBumpScale("Crust normal strength", Float) = .43
        _SteakSearedDetailMap("Steak contact/dry pore detail (linear)", 2D) = "gray" {}
        _SteakSearedDetailNormal("Steak raised sear microrelief", 2D) = "bump" {}
        _SteakSearedDetailEnabled("Steak sear detail A/B", Range(0,1)) = 0
        _SteakSearedNormalScale("Steak sear relief strength", Float) = .62
        _InteriorMap("Cut muscle detail", 2D) = "white" {}
        _InteriorNormal("Cut muscle normal", 2D) = "bump" {}
        _OilSheen("Retained oil/butter film", Range(0,1)) = 0
        _Breading("Flour, wash, crumbs coverage and egg set", Vector) = (0,0,0,0)
        _BatterCoverage("Batter coverage", Range(0,1)) = 0
        _MixtureCoat("Arbitrary mixture coating", Range(0,1)) = 0
        _MixtureColor("Arbitrary coating color", Color) = (1,1,1,1)
        _MixtureWetness("Arbitrary coating wetness", Range(0,1)) = 0
        _DoubleCoat("Second coating coverage", Range(0,1)) = 0
        _SkinMap("Potato skin", 2D) = "white" {}
        _SkinNormal("Potato skin normal", 2D) = "bump" {}
        _SkinColor("Skin color", Color) = (.78,.57,.34,1)
        _GoldenColor("Additional ingredient golden crust", Color) = (.72,.42,.18,1)
        _BrownedColor("Additional ingredient deep crust", Color) = (.35,.17,.06,1)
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
            // The same repeat/aniso filtering as the existing crust maps;
            // reuse their samplers to avoid two additional sampler states.
            TEXTURE2D(_SteakSearedDetailMap);
            TEXTURE2D(_SteakSearedDetailNormal);
            TEXTURE2D(_InteriorMap); SAMPLER(sampler_InteriorMap);
            TEXTURE2D(_InteriorNormal); SAMPLER(sampler_InteriorNormal);
            TEXTURE2D(_SkinMap); SAMPLER(sampler_SkinMap);
            TEXTURE2D(_SkinNormal); SAMPLER(sampler_SkinNormal);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _FatColor, _SkinColor, _GoldenColor, _BrownedColor;
                half _BumpScale, _Metallic, _Smoothness, _FatSmoothness, _FatRemaining, _FatEnabled;
                float4 _FatMaskMin, _FatMaskSize;
                half _FoodKind, _FaceCut, _FaceIndex, _Browning, _CrustBumpScale, _OilSheen;
                half _SteakSearedDetailEnabled, _SteakSearedNormalScale;
                float4 _BandDepthA, _BandDepthB, _CrustA, _CrustB, _Dimensions;
                float4 _Breading;
                float _BatterCoverage;
                float _MixtureCoat;
                half4 _MixtureColor;
                float _MixtureWetness;
                float _DoubleCoat;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 surfaceInfo : TEXCOORD1;
                float4 profileTint : COLOR;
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
                half4 profileTint : COLOR;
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
                i.profileTint=v.profileTint;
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
                float3 warp = float3(Noise3(q*9.0),Noise3(q*9.0+21.7),Noise3(q*9.0+43.1));
                float veins = abs(Noise3(q*float3(15.0,10.0,13.0) + warp*2.7)-.5);
                float vd = .022 * rem - veins;
                float branch = smoothstep(.39,.73,Noise3(q*8.7+14.2));
                float marble = smoothstep(-max(fwidth(vd),.005),max(fwidth(vd),.005),vd)*branch*.30*rem;
                // Finer broken marbling sits between the larger veins; the
                // color is restrained so the tissue never looks painted white.
                float tiny=abs(Noise3(q*float3(28,18,24)+warp*3.1)-.5);
                marble=max(marble,(1.0-smoothstep(.002,.017,tiny))*branch*.10*rem);
                return saturate(max(cap,marble) * _FatEnabled);
            }
            // World-meter distances avoid the same gray band occupying
            // an entire thin fry/steak slice merely because it was scaled.
            // Approximate metric distances to the actual tapered steak
            // silhouette. Existing original faces get the curved distance;
            // subsequent knife planes still use their true flat piece distance.
            void MeatContourDistances(float3 q,inout float3 low,inout float3 high)
            {
                float3 p=q*2.0-1.0;
                float taper=.10*saturate((p.x+.2)/1.2)+.022*(.5+.5*sin(3.7*p.x-.8));
                float width=.945-taper;
                float center=.976-width+.025*sin(3.2*p.x+.45)+.014*sin(8.1*p.x+1.4);
                float z=(p.z-center)/width;
                float x=(p.x+.018*sin(z*4.2))/.985;
                float height=.985-.043*(.5+.5*sin(5.0*x+3.0*z));
                float cy=.018*sin(7.0*x-3.0*z);
                float y=(p.y-cy)/height;
                float x2=x*x,z2=z*z,y2=y*y;
                float outline=x2*x2+z2*z2+.1*x2*z2;
                float ycap=pow(max(0.0,1.0-outline*outline),1.0/12.0);
                float y4=y2*y2;
                float h=sqrt(saturate(1.0-y4*y4*y4));
                float xcap=sqrt(max(0.0,(-.1*z2+sqrt(max(0.0,.01*z2*z2+4.0*(h-z2*z2))))*.5));
                float zcap=sqrt(max(0.0,(-.1*x2+sqrt(max(0.0,.01*x2*x2+4.0*(h-x2*x2))))*.5));
                float cx=-.018*sin(z*4.2);
                float3 minBound=float3(cx-.985*xcap,cy-height*ycap,center-width*zcap);
                float3 maxBound=float3(cx+.985*xcap,cy+height*ycap,center+width*zcap);
                float3 halfSize=abs(_Dimensions.xyz)/max(.0001,_FatMaskSize.xyz)*.5;
                float3 originalLow=max(0.0,(p-minBound)*halfSize);
                float3 originalHigh=max(0.0,(maxBound-p)*halfSize);
                low=lerp(low,originalLow,step(_FatMaskMin.xyz,.0002));
                high=lerp(high,originalHigh,step(.9998,_FatMaskMin.xyz+_FatMaskSize.xyz));
            }

            float Band(float d,float depth,float ripple)
            {
                float aa = max(fwidth(d),.00036+depth*.10);
                float edge = depth * (1.0+ripple);
                return step(.00012,depth)*(1.0-smoothstep(max(0.0,edge-aa),edge+aa,d));
            }
            float Border(float d,float b,float face)
            {
                float aa=max(fwidth(d),.0003);
                float onNeighbor=step(.49,abs(_FaceIndex-face));
                // A dark 1–2 mm surface shell, with gray band underneath.
                float thin=1.0-smoothstep(.0008-aa,.00235+aa,d);
                return b*thin*onNeighbor;
            }
            // All coating layers use a continuous original-coordinate mask,
            // so partial egg/crumb coverage cannot invent new coated faces
            // when the piece is rotated or cut.
            half CoatingMask(float density,float grain)
            {
                return step(.0001,density) *
                    smoothstep(1.0-density-.08,1.0-density+.08,grain);
            }

            // Only the steak variant uses this visual material response. A stable
            // irregular contact field combines authored texture data with the
            // original-volume noise, never frame/time/random world coordinates.
            // b is the actual measured face browning: no coverage at zero.
            void SteakSearResponse(float b,float3 detail,float stableNoise,
                out half coverage,out half roast,out half charring,out half3 crustColor)
            {
                float contact=saturate(.52*detail.g+.48*stableNoise);
                coverage=smoothstep(.04,.64,b+(contact-.5)*.70)*smoothstep(0,.14,b);
                roast=smoothstep(.12,1.02,b+(contact-.5)*.98);
                charring=smoothstep(.95,1.68,b+(detail.b-.5)*.60);
                // Amber-brown islands become deeper mahogany; do not make
                // a properly seared steak look painted black before burning.
                crustColor=lerp(half3(.29,.103,.035),half3(.052,.016,.006),roast);
                crustColor*=lerp(.78,1.20,detail.r);
                half pitChar=smoothstep(.72,.93,detail.b)*smoothstep(.48,1.18,b)*.17;
                crustColor=lerp(crustColor,half3(.021,.012,.007),
                    max(charring*lerp(.50,.98,detail.b),pitChar));
            }

            half SteakSearSmoothness(float3 detail,float oil,half charring)
            {
                // Dry pores scatter highlights. Oil creates selective glints
                // on raised/contact islands instead of coating every pixel
                // with mirror smoothness. True geometric bounds stay intact.
                half dryRoughness=lerp(.65,.89,detail.b);
                half glint=smoothstep(.36,.78,detail.g)*(1.0-smoothstep(.58,.94,detail.b));
                return clamp(1.0-dryRoughness+saturate(oil)*lerp(.08,.33,glint)-.06*charring,.07,.62);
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
                half steak = 1.0-step(.5,_FoodKind);
                half additional = step(1.5,_FoodKind);
                half potato = step(.5,_FoodKind)*(1.0-additional);
                // Curved distances describe the thermal border *inside a cut*.
                // On an existing curved exterior every solved silhouette
                // distance can be zero at once; using them there made
                // adjacent-facing gray patches too broad and abruptly edged.
                if (steak>.5 && _FaceCut>.5) MeatContourDistances(original,lo,hi);
                half fat = 0;
                if (steak > .5 && _FatEnabled > .5) fat=FatMask(original);

                half3 grain = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 crustData = SAMPLE_TEXTURE2D(_CrustMap,sampler_CrustMap,i.uv).rgb;
                // Keep all non-steak and old shader paths unchanged. Coating
                // continues to sample its own pre-existing _CrustNormal below.
                half enhancedSteak=steak*step(.5,_SteakSearedDetailEnabled);
                if(enhancedSteak>.5)
                    crustData=SAMPLE_TEXTURE2D(_SteakSearedDetailMap,sampler_CrustMap,i.uv).rgb;
                half skin=potato*saturate(i.exterior);
                half3 color = _BaseColor.rgb * lerp(half3(.77,.77,.77),half3(1.24,1.24,1.24),grain);
                half3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),
                    _BumpScale*lerp(1.0,.38,fat));
                if (potato>.5)
                {
                    half3 peel=SAMPLE_TEXTURE2D(_SkinMap,sampler_SkinMap,i.uv).rgb;
                    half3 skinN=UnpackNormalScale(SAMPLE_TEXTURE2D(_SkinNormal,sampler_SkinNormal,i.uv),.34);
                    color=lerp(color,_SkinColor.rgb*lerp(half3(.49,.49,.49),half3(1.47,1.47,1.47),peel),skin);
                    normalTS=normalize(lerp(normalTS,skinN,skin));
                }
                else if (steak>.5)
                {
                    // A fresh cross section has its own tissue map; it is
                    // softer, with more isotropic fibers than the raw exterior.
                    half cut=saturate(_FaceCut*(1.0-i.exterior));
                    half3 interior=SAMPLE_TEXTURE2D(_InteriorMap,sampler_InteriorMap,i.uv).rgb;
                    half3 interiorN=UnpackNormalScale(SAMPLE_TEXTURE2D(_InteriorNormal,sampler_InteriorNormal,i.uv),.45);
                    color=lerp(color,_BaseColor.rgb*lerp(half3(.70,.70,.70),half3(1.30,1.30,1.30),interior),cut);
                    normalTS=normalize(lerp(normalTS,interiorN,cut));
                    // Uneven, curved gray band follows the cooked contour.
                    // Exposure depths are still measured in meters.
                    float ripple=(Noise3(original*float3(19,22,17))-.5)*.54;
                    float band=max(max(Band(hi.y,_BandDepthA.x,ripple),Band(lo.y,_BandDepthA.y,ripple)),
                               max(Band(lo.x,_BandDepthA.z,ripple),Band(hi.x,_BandDepthA.w,ripple)));
                    band=max(band,max(Band(hi.z,_BandDepthB.x,ripple),Band(lo.z,_BandDepthB.y,ripple)));
                    half3 gray=half3(.265,.178,.133)*lerp(.82,1.13,grain.r);
                    color=lerp(color,gray,band*lerp(.42,.94,_FaceCut));
                }
                else
                {
                    // Original-coordinate patterns survive every cut and
                    // never accidentally inherit the steak fat or potato peel.
                    float variation=Noise3(original*float3(11,23,17));
                    color=_BaseColor.rgb*lerp(.88,1.12,variation);
                    if (_FoodKind<2.5)
                    {
                        // Skinless white poultry: restrained long fibres.
                        float fibers=Noise3(original*float3(6,43,32));
                        color*=lerp(.91,1.08,fibers);
                    }
                    else if (_FoodKind<3.5)
                    {
                        // Signature pale salmon myosepta (chevron fat seams)
                        // follow the underlying 3-D fillet, not a cut UV.
                        float phase=original.x*7.2+abs(original.z-.5)*4.2+
                            .20*(Noise3(original*float3(11,17,13))-.5);
                        float dist=abs(frac(phase)-.5);
                        float aa=max(fwidth(dist),.012);
                        half vein=1.0-smoothstep(max(0.0,.045-aa),.078+aa,dist);
                        color=lerp(color,lerp(color,half3(.84,.72,.54),.65),vein*.85);
                    }
                    else if (_FoodKind<4.5)
                    {
                        // Longitudinal orange skin and a pale central root
                        // core on fresh cross sections.
                        skin=saturate(i.exterior)*.78;
                        float stripe=Noise3(original*float3(7,43,43));
                        half3 peel=_SkinColor.rgb*lerp(.79,1.17,stripe);
                        float rad=length((original.yz-.5)*2.0);
                        half coreBand=(1.0-smoothstep(.13,.41,rad))*saturate(_FaceCut*(1-i.exterior));
                        color=lerp(color,color*half3(1.03,1.20,1.13),coreBand*.82);
                        color=lerp(color,peel,skin);
                    }
                    else if (_FoodKind<5.5)
                    {
                        // Onion's natural translucent lamellae; warm papery
                        // outside with ivory rings left visible after slicing.
                        skin=saturate(i.exterior)*.91;
                        float radial=length((original-.5)*float3(2.0,2.04,2.0));
                        float ringDist=abs(frac(radial*8.6)-.5);
                        float aa=max(fwidth(ringDist),.015);
                        half ring=1.0-smoothstep(max(0.0,.032-aa),.075+aa,ringDist);
                        color=lerp(color,color*half3(.72,.80,.85),ring*saturate(_FaceCut)*.64);
                        float papery=Noise3(original*float3(36,7,36));
                        color=lerp(color,_SkinColor.rgb*lerp(.80,1.15,papery),skin);
                    }
                    else
                    {
                        // One authored profile path for every future solid.
                        // Original-coordinate pigment and exterior/cut masks
                        // survive slicing, no named ingredient conditions.
                        skin=saturate(i.exterior);
                        half3 peel=SAMPLE_TEXTURE2D(_SkinMap,sampler_SkinMap,i.uv).rgb;
                        half3 interior=SAMPLE_TEXTURE2D(_InteriorMap,sampler_InteriorMap,i.uv).rgb;
                        half3 skinN=UnpackNormalScale(SAMPLE_TEXTURE2D(_SkinNormal,sampler_SkinNormal,i.uv),_BumpScale);
                        half3 innerN=UnpackNormalScale(SAMPLE_TEXTURE2D(_InteriorNormal,sampler_InteriorNormal,i.uv),_BumpScale);
                        half3 outside=_SkinColor.rgb*lerp(.78,1.19,peel);
                        half3 inside=_BaseColor.rgb*lerp(.74,1.22,interior);
                        color=lerp(inside,outside,skin)*i.profileTint.rgb;
                        normalTS=normalize(lerp(innerN,skinN,skin));
                    }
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
                half roast=smoothstep(.17,1.06,b+(crustData.g-.5)*.83);
                half charring=smoothstep(.71,1.58,b+(crustData.b-.5)*.80);
                half3 beefCrust=lerp(half3(.36,.148,.038),half3(.075,.023,.006),roast);
                beefCrust*=lerp(.48,1.40,crustData.r);
                half hotPatch=smoothstep(.54,.82,crustData.b)*smoothstep(.25,.78,b);
                beefCrust=lerp(beefCrust,half3(.021,.012,.007),max(charring*lerp(.40,.98,crustData.b),hotPatch*.56));
                if(enhancedSteak>.5)
                {
                    // Broad meat-colored contact islands, with fine detail inside them.
                    float coarseContact=Noise3(original*float3(6,7,5)+float3(8.7,2.1,4.6));
                    float fineContact=Noise3(original*float3(17,23,19)+float3(3.1,7.7,11.4));
                    float stableContact=lerp(fineContact,coarseContact,.75);
                    SteakSearResponse(b,crustData,stableContact,coverage,roast,charring,beefCrust);
                }
                half3 fryCrust=lerp(half3(.93,.57,.12),half3(.43,.17,.025),roast);
                fryCrust*=lerp(.66,1.22,crustData.r);
                fryCrust=lerp(fryCrust,half3(.08,.034,.012),charring*.88);
                fryCrust=lerp(fryCrust,fryCrust*half3(.75,.68,.56),skin*.55);
                half3 cookedCrust=lerp(beefCrust,fryCrust,potato);
                if (additional>.5)
                {
                    cookedCrust=lerp(_GoldenColor.rgb,_BrownedColor.rgb,roast)*
                        lerp(.64,1.28,crustData.r);
                    cookedCrust=lerp(cookedCrust,half3(.025,.013,.008),charring*.90);
                }
                color=lerp(color,cookedCrust,coverage);
                half3 crustN;
                if(enhancedSteak>.5)
                {
                    // Pitted normal relief grows with actual crust. Oil softens
                    // highlight variation a little, but never erases the bumps.
                    half strength=_SteakSearedNormalScale*lerp(.55,1.0,smoothstep(.08,.72,b))*lerp(1.0,.84,_OilSheen);
                    crustN=UnpackNormalScale(SAMPLE_TEXTURE2D(_SteakSearedDetailNormal,sampler_CrustNormal,i.uv),strength);
                }
                else
                    crustN=UnpackNormalScale(SAMPLE_TEXTURE2D(_CrustNormal,sampler_CrustNormal,i.uv),_CrustBumpScale*lerp(1.0,.78,_OilSheen));
                normalTS=normalize(lerp(normalTS,crustN,coverage));

                // Rendered fat maintains its own color, wet sheen and mask.
                // Marbling becomes subdued under the strongly seared crust.
                half fatBlend=fat*lerp(1.0,.32,coverage);
                color=lerp(color,_FatColor.rgb*lerp(half3(.82,.82,.82),half3(1.1,1.1,1.1),grain),fatBlend);

                // Actual coating mass and surface area determine each layer.
                // Crumb color uses the SAME physical browning b as the food;
                // hot oil doesn't paint a finished crust just for entering.
                half coatMask=0,coatSmooth=0;
                if(max(_BatterCoverage,max(_Breading.x,max(_Breading.y,_Breading.z)))>.0001)
                {
                    float coatNoise=saturate(Noise3(original*float3(25,27,24))*.74+
                        Noise3(original*float3(64,58,67))*.26);
                    float grit=Noise3(original*float3(92,88,103));
                    half df=CoatingMask(_Breading.x,coatNoise);
                    half dw=CoatingMask(_Breading.y,coatNoise);
                    half dc=CoatingMask(_Breading.z,coatNoise);
                    half db=CoatingMask(_BatterCoverage,coatNoise);
                    half3 dustColor=lerp(half3(.60,.54,.43),half3(.91,.86,.72),grit);
                    dustColor=lerp(dustColor,half3(.97,.92,.79),_DoubleCoat*.18);
                    // Dry white flour, golden wet eggs, then coarse crumbs.
                    color=lerp(color,dustColor,df);
                    half3 washColor=lerp(half3(.72,.49,.18),half3(.88,.77,.50),_Breading.w);
                    color=lerp(color,washColor*lerp(.92,1.08,grit),dw*lerp(.78,.93,_Breading.w));
                    half3 crumbColor=lerp(half3(.55,.32,.115),half3(.92,.68,.32),grit);
                    half gold=smoothstep(.03,.78,b+(grit-.5)*.24)*smoothstep(0,.12,b);
                    half burnt=smoothstep(.84,1.60,b+(grit-.5)*.27);
                    half3 golden=lerp(half3(.35,.133,.026),half3(.88,.49,.11),grit);
                    crumbColor=lerp(crumbColor,golden,gold);
                    crumbColor=lerp(crumbColor,half3(.047,.021,.008),burnt);
                    // Flour/wash left without crumbs also darken with real heat.
                    half3 batterColor=lerp(half3(.98,.91,.72),half3(.73,.38,.085),gold);
                    batterColor=lerp(batterColor,half3(.065,.025,.009),burnt);
                    color=lerp(color,batterColor*lerp(.94,1.06,grit),db);
                    half paleMask=max(df,dw)*(1.0-dc)*(1.0-db);
                    color=lerp(color,lerp(half3(.74,.40,.10),half3(.07,.025,.009),burnt),paleMask*gold*.8);
                    color=lerp(color,crumbColor,dc);
                    half3 crumbNormal=UnpackNormalScale(SAMPLE_TEXTURE2D(_CrustNormal,sampler_CrustNormal,i.uv),.58+_DoubleCoat*.28);
                    normalTS=normalize(lerp(normalTS,crumbNormal,saturate(dc*.72+_DoubleCoat*max(df,dw)*.16)));
                    coatMask=max(db,max(df,max(dw,dc)));
                    coatSmooth=lerp(.16,lerp(.68,.29,_Breading.w),dw);
                    coatSmooth=lerp(coatSmooth,lerp(.63,.25,gold),db);
                    coatSmooth=lerp(coatSmooth,.18+_OilSheen*.12,dc);
                }
                if(_MixtureCoat>.0001)
                {
                    float noise=saturate(Noise3(original*float3(25,27,24))*.74+
                        Noise3(original*float3(64,58,67))*.26);
                    half mask=CoatingMask(_MixtureCoat,noise);
                    half gold=smoothstep(.03,.85,b);
                    half burnt=smoothstep(.84,1.60,b);
                    half3 mixed=lerp(_MixtureColor.rgb,half3(.68,.35,.09),gold*.80);
                    mixed=lerp(mixed,half3(.05,.022,.008),burnt);
                    color=lerp(color,mixed*lerp(.90,1.10,noise),mask);
                    coatSmooth=lerp(coatSmooth,lerp(.22,.74,_MixtureWetness)*(1-gold*.55),mask);
                    coatMask=max(coatMask,mask);
                }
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
                surface.albedo = color*lerp(1.0,.95,_OilSheen*coverage);
                surface.normalTS = normalTS;
                surface.metallic = 0;
                half baseSmooth=lerp(_Smoothness,.19,skin);
                half crustSmooth=lerp(.40,.27,potato)+(.5-crustData.b)*.22+_OilSheen*lerp(.14,.08,potato);
                if(enhancedSteak>.5) crustSmooth=SteakSearSmoothness(crustData,_OilSheen,charring);
                surface.smoothness = lerp(lerp(baseSmooth,crustSmooth,coverage),_FatSmoothness,fatBlend);
                surface.smoothness = lerp(surface.smoothness,coatSmooth,coatMask);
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
