Shader "Slipstream/Night Skyline"
{
 Properties { _City ("Midnight",2D)="black"{} _Dusk ("Ember lights", Float)=0 }
 SubShader
 {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off ZWrite Off
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _City;
   float _Dusk;
   struct v2f { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
   v2f vert(appdata_base v)
   {
      v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.ray=v.vertex.xyz; return o;
   }
   float4 frag(v2f i):SV_Target
   {
      float3 d=normalize(i.ray);
      float2 uv=float2(.5+atan2(d.x,d.z)*.63662,.49+asin(d.y)*.96);
      uv.x=abs(frac(uv.x*.5+.5)*2-1);
      float3 rgb=tex2D(_City,float2(uv.x,clamp(uv.y,.005,.99))).rgb;
      rgb=lerp(rgb, float3(1.26*rgb.r+.18*rgb.b,.55*rgb.g+.06*rgb.r,.98*rgb.b),_Dusk);
      rgb=lerp(rgb,float3(.003,.009,.021),smoothstep(.85,1.04,uv.y));
      rgb=lerp(float3(.003,.007,.019),rgb,smoothstep(-.08,.14,uv.y));
      return float4(rgb*1.18,1);
   }
   ENDCG
  }
 }
}
