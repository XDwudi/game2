Shader "DiceCraft/Art114/Enamel"
{
    Properties { _BaseColor("Enamel tint",Color)=(1,1,1,1) _ShadeMode114("Tone mode",Float)=1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos:POSITION; float4 color:COLOR; float3 normal:NORMAL; };
            struct V { float4 pos:SV_POSITION; float4 color:COLOR; float3 normal:TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor; float _ShadeMode114;
            CBUFFER_END
            V Vertex(A i)
            {
                V o;
                o.pos=TransformObjectToHClip(i.pos.xyz); o.normal=TransformObjectToWorldNormal(i.normal);
                // The coloured enamel well retains the face's red/blue hue at a deeper value.
                // The paper/ink lip and the small reflected highlight keep their authored colours.
                bool tinted=i.color.r==i.color.g && i.color.g==i.color.b;
                o.color=half4(i.color.rgb*(tinted?_BaseColor.rgb*.72:half3(1,1,1)),1);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half l=saturate(dot(normalize(i.normal),GetMainLight().direction));
                half tone=smoothstep(.2,.85,l);
                if(_ShadeMode114>.5) tone=_ShadeMode114>1.5 ? .5*(smoothstep(.21,.33,l)+smoothstep(.64,.76,l)) : step(.55,l);
                return half4(i.color.rgb*(.76+.24*tone),1);
            }
            ENDHLSL
        }
    }
}
