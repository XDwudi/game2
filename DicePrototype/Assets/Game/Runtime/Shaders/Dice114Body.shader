Shader "DiceCraft/Art114/Body"
{
    Properties
    {
        _BaseColor("Body",Color)=(.957,.91,.796,1)
        _Shade114("Ink shadow",Color)=(.851,.788,.639,1)
        _Gold114("Gold",Color)=(.953,.73,.345,1)
        _GoldLight114("Gold reflection",Color)=(1,.914,.659,1)
        _GoldShade114("Bronze shade",Color)=(.725,.467,.165,1)
        _Glass("Glass",Range(0,1))=0
        _GlassOpacity("Glass opacity",Range(0,1))=.30
        _ShadowCoverage071("Shadow coverage",Range(0,1))=1
        _Temporary114("Temporary",Float)=0
        _ShadeMode114("0 smooth, 1 two tones, 2 three tones",Float)=1
        _Highlight114("0 none, 1 window, 2 stripe",Float)=1
        _DotPitch114("Shadow dot pitch (design px)",Float)=3.4
        _DotStrength114("Ink dot strength",Float)=.11
        _Reflection114("Ordinary face highlight",Float)=.045
        _Feather114("Highlight edge softness",Float)=0
        _CenterLight114("Milky face centre",Float)=0
        _Octahedron117("Eight-sided body",Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor, _Shade114, _Gold114, _GoldLight114, _GoldShade114;
        half _Glass, _GlassOpacity, _ShadowCoverage071, _Temporary114;
        float _ShadeMode114, _Highlight114, _DotPitch114, _DotStrength114, _Reflection114, _Feather114, _CenterLight114;
        float _FaceFlags114[6];
        float _Octahedron117, _FaceFlags117[8];
        CBUFFER_END
        float _DiceScale114, _GoldPhase114;
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
        struct Varyings { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; float3 local:TEXCOORD2; };
        Varyings Vertex(Attributes a)
        {
            Varyings o;
            o.world=TransformObjectToWorld(a.positionOS.xyz); o.pos=TransformWorldToHClip(o.world);
            o.normal=TransformObjectToWorldNormal(a.normalOS); o.local=a.positionOS.xyz;
            return o;
        }
        // Unity physical face IDs follow +Y,+Z,+X,-X,-Z,-Y. Dominant position assigns
        // half of each bevel to its adjacent face, even on a rotated or modified die.
        int Face(float3 p, out float2 uv)
        {
            float3 a=abs(p);
            if(a.y>=a.x && a.y>=a.z) { uv=float2(p.x,p.y>0?-p.z:p.z); return p.y>0?0:5; }
            if(a.z>=a.x) { uv=float2(p.z>0?p.x:-p.x,p.y); return p.z>0?1:4; }
            uv=float2(p.x>0?-p.z:p.z,p.y); return p.x>0?2:3;
        }
        // V1.1.7: the eight faces E01-E08 of a rounded octahedron, one in each octant, in the frame of what is printed on them
        // (uv.y to the top of the numeral, which is the corner on the body's Y axis; uv.x as in Face: +X is the numeral's left).
        int Face117(float3 p, out float2 uv)
        {
            float3 s=float3(p.x<0?-1:1,p.y<0?-1:1,p.z<0?-1:1);
            uv=float2(dot(p,float3(s.y*s.z,0,-s.x*s.y))*.70710678,dot(p,float3(-s.x,2*s.y,-s.z))*.40824829);
            return (p.x<0?2:0)+(p.y<0?1:0)+(p.z<0?4:0);
        }
        // Distance from the middle of the triangular face toward its nearest edge (the flat part ends at .29).
        float Triangle117(float2 uv) { return max(-uv.y,.8660254*abs(uv.x)+.5*uv.y); }
        float Grain(float3 p)
        {
            p=frac(p*.1031);
            p+=dot(p,p.yzx+33.33);
            return frac((p.x+p.y)*p.z);
        }
        half3 StoneFinish114(float3 local)
        {
            float grains=.62*Grain(floor(local*165))+.38*Grain(floor(local*53));
            return half3(.965,.936,.906)*(.94+.12*grains);
        }
        half Glint(float2 uv, float style, float feather)
        {
            if(style<.5) return 0;
            float2 q=abs(uv-float2(-.19,.265))-(style>1.5?float2(.19,.009):float2(.075,.027));
            float d=length(max(q,0)) + min(max(q.x,q.y),0)-.009;
            return 1-smoothstep(-.001-feather,max(fwidth(d),.002)+feather,d);
        }
        half4 Front(Varyings v):SV_Target
        {
            half3 n=normalize(v.normal), eye=normalize(GetWorldSpaceViewDir(v.world));
            Light key=GetMainLight();
            half l=saturate(dot(n,key.direction)), fresnel=pow(1-saturate(dot(n,eye)),2.4);
            float2 uv, glintUv; float flags, edge;
            if(_Octahedron117>.5)
            {
                flags=_FaceFlags117[Face117(v.local,uv)];
                edge=Triangle117(uv)-.262;
                // The highlight lies along the upper right edge, clear of the numeral.
                glintUv=float2(.5*uv.x+.8660254*uv.y,-.8660254*uv.x+.5*uv.y)+float2(-.19,.265)-float2(.02,.235);
            }
            else
            {
                flags=_FaceFlags114[Face(v.local,uv)];
                edge=max(abs(uv.x),abs(uv.y))-.36;
                glintUv=uv;
            }
            bool gold=flags>=4;
            float finish=flags-(gold?4:0); bool smoothFace=finish==1, rough=finish==2;
            float diagonal=saturate(.5 + (uv.y-uv.x)*.63);
            half window=Glint(glintUv,_Highlight114,_Feather114);
            // The rules always read as glaze or glass, also on matt/no-glint Swiss ceramic.
            half finishWindow=(smoothFace || _Glass>0) ? Glint(glintUv,1,0) : window;
            if(gold)
            {
                half3 metal=lerp(_GoldShade114.rgb,_Gold114.rgb,smoothstep(.06,.49,diagonal));
                metal=lerp(metal,_GoldLight114.rgb,smoothstep(.52,.94,diagonal)*.78);
                // Swiss uses signal red for its UI gold token. Treat it as a faint warm
                // reflected tint, preserving the bronze and pale-gold surface under it.
                if(_Gold114.g<=_Gold114.b)
                {
                    half3 warmMetal=lerp(_GoldShade114.rgb,_GoldLight114.rgb,smoothstep(.08,.94,diagonal)*.82);
                    metal=lerp(warmMetal,_Gold114.rgb,.12*(1-smoothstep(0,.07,abs(diagonal-.5))));
                }
                float brush=sin(uv.y*1050+uv.x*24);
                brush*=saturate(1-fwidth(uv.y)*190);
                metal*=.985+.015*brush;
                float borderDistance=abs(edge);
                metal=lerp(metal,_GoldShade114.rgb,.57*(1-smoothstep(.002,.006+fwidth(borderDistance),borderDistance)));
                half sweep=_GoldPhase114>=0?1-smoothstep(.015,.09,abs(diagonal-lerp(-.1,1.1,_GoldPhase114))):0;
                half3 coating=metal*(.88+.12*l);
                half reflection=window*.10;
                if(smoothFace)
                {
                    // Glaze sits on the gold leaf. Its crisp window remains visible even with the sweep stopped.
                    coating*=1.04;
                    reflection=finishWindow*.40+.15*pow(saturate(dot(n,normalize(key.direction+eye))),100);
                }
                else if(rough)
                {
                    coating*=StoneFinish114(v.local);
                    reflection=0;
                }
                // Only this dominant face and its half of the bevel carry opaque metal.
                // An unplated neighbour on the same glass die continues through the glass path.
                return half4(coating+(sweep*.22+reflection)*_GoldLight114.rgb,1);
            }
            half tone=smoothstep(.2,.85,l);
            if(_ShadeMode114>.5) tone=_ShadeMode114>1.5 ? .5*(smoothstep(.21,.33,l)+smoothstep(.64,.76,l)) : step(.55,l);
            half3 color=lerp(_Shade114.rgb,_BaseColor.rgb,tone);
            color=lerp(color,half3(1,1,1),_CenterLight114*(1-smoothstep(.08,.48,length(uv))));
            if(_DotPitch114>0 && l<.56)
            {
                float2 px=v.pos.xy/max(.4,_DiceScale114);
                float2 dots=frac(float2(px.x+px.y,px.y-px.x)*.7071/_DotPitch114)-.5;
                float d=length(dots);
                color*=1-_DotStrength114*(1-smoothstep(.09,.18+fwidth(d)*.5,d));
            }
            if(rough)
            {
                color*=StoneFinish114(v.local);
            }
            else
            {
                half spec=pow(saturate(dot(n,normalize(key.direction+eye))),smoothFace?100:50);
                color*=smoothFace?1.04:1;
                color+=key.color*(spec*(smoothFace?.21:.065)+finishWindow*(smoothFace?.21:_Reflection114));
                if(!smoothFace && _Reflection114>=1) color=lerp(color,half3(1,1,1),window);
            }
            color=lerp(color,color*half3(.81,.95,1.09),_Temporary114*.36);
            if(_Glass<=0) return half4(color,1);
            half glassWindow=rough?0:finishWindow;
            half3 glass=lerp(_BaseColor.rgb*(.68+.26*l),half3(.83,.96,1),min(.9,fresnel+.5*glassWindow));
            if(rough) glass*=StoneFinish114(v.local);
            if(smoothFace) glass=lerp(glass,half3(.90,.98,1),.42*glassWindow);
            half opacity=saturate(_GlassOpacity+fresnel*.43+glassWindow*(smoothFace?.42:.25));
            return half4(lerp(color,glass,_Glass),lerp(1,opacity,_Glass));
        }
        ENDHLSL
        Pass
        {
            Name "GlassInterior114" Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Interior
            half4 Interior(Varyings v):SV_Target
            {
                clip(_Glass-.0001);
                half away=saturate(-dot(normalize(v.normal),normalize(GetWorldSpaceViewDir(v.world))));
                return half4(_BaseColor.rgb*(.38+.15*away),lerp(.20,.10,away)*_Glass);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Ceramic114" Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Stencil { Ref 8 ReadMask 8 WriteMask 8 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Front
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster071"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex071
            #pragma fragment ShadowFragment071
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            // URP ShadowUtils supplies these for the active shadow-casting light.
            float3 _LightDirection;
            float3 _LightPosition;
            struct ShadowInput071 { float4 positionOS:POSITION;float3 normalOS:NORMAL; };
            struct ShadowOutput071 { float4 positionCS:SV_POSITION; };
            ShadowOutput071 ShadowVertex071(ShadowInput071 input)
            {
                ShadowOutput071 output;
                float3 positionWS=TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS=TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS=normalize(_LightPosition-positionWS);
                #else
                float3 lightDirectionWS=_LightDirection;
                #endif
                output.positionCS=TransformWorldToHClip(ApplyShadowBias(positionWS,normalWS,lightDirectionWS));
                output.positionCS=ApplyShadowClamping(output.positionCS);
                return output;
            }
            half4 ShadowFragment071(ShadowOutput071 input):SV_TARGET
            {
                // Fixed ordered coverage in shadow-map pixels; no frame/time/face-dependent noise.
                // Ordinary dice keep every sample. Existing PCF performs the softening.
                static const half bayer[16]={0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5};
                uint2 cell=((uint2)floor(input.positionCS.xy))&3u;
                half threshold=(bayer[cell.y*4u+cell.x]+0.5)/16.0;
                clip(saturate(_ShadowCoverage071)-threshold);
                return 0;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
