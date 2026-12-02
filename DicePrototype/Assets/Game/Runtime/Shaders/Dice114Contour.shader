Shader "DiceCraft/Art114/Contour"
{
    Properties { _BaseColor("Ink",Color)=(.086,.15,.16,1) _Width("Legacy model width",Float)=.018 _PixelWidth("Contour design pixels",Range(1,4))=2 _Temporary114("Temporary",Float)=0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            Stencil { Ref 8 ReadMask 8 WriteMask 0 Comp NotEqual Pass Keep }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;float _Width;float _PixelWidth;float _Temporary114;
            CBUFFER_END
            float _DiceScale114;
            float4 vert(float4 p:POSITION,float3 n:NORMAL):SV_POSITION
            {
                float4 clip=TransformObjectToHClip(p.xyz);
                float3 worldNormal=TransformObjectToWorldNormal(n);
                float3 viewNormal=mul((float3x3)UNITY_MATRIX_V,worldNormal);
                // Express the normal in the reference canvas before drawing its stroke in physical pixels.
                // This preserves the 1920x1080 ink shape when a taller or wider window reveals more table.
                float2 designNormal=mul((float2x2)UNITY_MATRIX_P,viewNormal.xy)*(_ScreenParams.xy/float2(1920,1080));
                designNormal/=max(length(designNormal),.0001);
                clip.xy+=designNormal*(_PixelWidth*max(.4,_DiceScale114)*2/_ScreenParams.xy)*clip.w;
                return clip;
            }
            half4 frag(float4 pos:SV_POSITION):SV_Target
            {
                if(_Temporary114>.5)
                {
                    float stripe=frac((pos.x+pos.y)*.7071/(14*max(.4,_DiceScale114)));
                    clip(8./14.-stripe);
                }
                return _BaseColor;
            }
            ENDHLSL
        }
    }
}
