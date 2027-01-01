Shader "Hidden/Slipstream/NightLens"
{
 Properties
 {
  _MainTex ("Source", 2D) = "white" {}
  _Highlights ("Glow", 2D) = "black" {}
 }
 SubShader
 {
  Cull Off ZWrite Off ZTest Always
  CGINCLUDE
  #include "UnityCG.cginc"
  sampler2D _MainTex, _Highlights;
  float4 _MainTex_TexelSize;
  float _Pace;
  float4 bright(v2f_img i) : SV_Target
  {
    float2 k = abs(_MainTex_TexelSize.xy)*.92;
    float3 rgb = .25*(tex2D(_MainTex,i.uv+k).rgb + tex2D(_MainTex,i.uv-k).rgb +
        tex2D(_MainTex,i.uv+k*float2(1,-1)).rgb + tex2D(_MainTex,i.uv-k*float2(1,-1)).rgb);
    float peak=max(rgb.r,max(rgb.g,rgb.b));
    return float4(min(rgb,4.0)*smoothstep(.42,1.26,peak),1);
  }
  float4 halo(float2 uv,float2 delta)
  {
    float3 col = tex2D(_MainTex,uv).rgb*.227;
    col += (tex2D(_MainTex,uv+delta*1.3846).rgb+tex2D(_MainTex,uv-delta*1.3846).rgb)*.3162;
    col += (tex2D(_MainTex,uv+delta*3.2307).rgb+tex2D(_MainTex,uv-delta*3.2307).rgb)*.0703;
    return float4(col,1);
  }
  float4 blurX(v2f_img i) : SV_Target { return halo(i.uv,float2(_MainTex_TexelSize.x*1.48,0)); }
  float4 blurY(v2f_img i) : SV_Target { return halo(i.uv,float2(0,_MainTex_TexelSize.y)); }
  float4 finish(v2f_img i) : SV_Target
  {
    float2 uv=i.uv;
    float2 delta=uv-.5;
    float r=dot(delta,delta);
    float3 rgb=tex2D(_MainTex,uv).rgb;
    float f=saturate(4*r-.18)*smoothstep(.32,1,_Pace);
    float2 motion=delta*(.021*f);
    float3 trail=(tex2D(_MainTex,uv-motion).rgb+tex2D(_MainTex,uv-motion*.5).rgb)*.5;
    rgb=lerp(rgb,trail,f*.47);
    float3 glow=tex2D(_Highlights,uv).rgb;
    rgb+=glow*.64;
    rgb*=1.06-.72*r;
    float3 m=max(rgb-.003,0);
    float3 c=m*(1.0+.22*m)/(1+.61*m);
    return float4(c,1);
  }
  ENDCG
  Pass
  {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment bright
   ENDCG
  }
  Pass
  {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment blurX
   ENDCG
  }
  Pass
  {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment blurY
   ENDCG
  }
  Pass
  {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment finish
   ENDCG
  }
 }
}
