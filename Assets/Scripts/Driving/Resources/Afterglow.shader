Shader "Slipstream/Afterglow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR0;
            };
            v2f vert(appdata_full input)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(input.vertex);
                o.uv = input.texcoord.xy * 2 - 1;
                o.color = input.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                half falloff = saturate(1 - dot(i.uv, i.uv));
                return fixed4(i.color.rgb + pow(falloff, 7.0) * .64, i.color.a * falloff * falloff);
            }
            ENDCG
        }
    }
}
