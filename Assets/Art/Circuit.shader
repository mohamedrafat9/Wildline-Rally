Shader "Slipstream/Circuit"
{
 Properties
 {
   _Part ("Surface", Float) = 0
   _Tint ("Accent", Color) = (0.07,0.9,1,1)
   _Tarmac ("Asphalt",2D)="gray"{}
   _Grain ("Asphalt grain",2D)="gray"{}
   _Rough ("Wetness",2D)="gray"{}
 }
 SubShader
 {
  Tags {"RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Tags {"LightMode"="ForwardBase"}
   Cull Off
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
   #include "UnityCG.cginc"
   #include "AutoLight.cginc"
   struct output {
    float4 pos : SV_POSITION;
    float3 local : TEXCOORD0;
    float3 world : TEXCOORD1;
    float4 screen : TEXCOORD2;
    SHADOW_COORDS(3)
   };
   output vert(appdata_base v)
   {
     output o;
     o.pos=UnityObjectToClipPos(v.vertex);
     o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
     o.local=v.vertex.xyz;
     o.screen=ComputeScreenPos(o.pos);
     TRANSFER_SHADOW(o);
     return o;
   }
   float4 _Tint;
   float _Part,_Sunset;
   float3 _P1World,_P2World;
   sampler2D _WetReflection,_Grain,_Tarmac,_Rough;
   float stripe(float x,float width)
   {
     float aa = clamp(fwidth(x)*.58,0.0002,width);
     return 1-smoothstep(width-aa,width+aa,abs(x));
   }
   float hash(float2 p) { return frac(52.982*frac(dot(p,float2(.06711056,.00583715)))); }
   float3 headlights(float3 p)
   {
     float f = smoothstep(1.7,3.4,p.z)*exp2(-.19*max(0,p.z-2));
     float shine = f*exp2(-abs(abs(p.x)-.86)*3/(1+.36*abs(p.z)));
     float red=exp2(-2*abs(p.z+2.5)-5*abs(abs(p.x)-.78));
     return float3(.22,.38,.58)*shine+float3(.32,.001,.003)*red;
   }
   float4 frag(output i):SV_Target
   {
     float x=abs(i.local.x), z=i.world.z, y=i.world.y;
     float d=distance(_WorldSpaceCameraPos,i.world);
     float3 ice=lerp(float3(.025,.78,1.6),float3(1.7,.4,.045),_Sunset);
     float3 rose=lerp(float3(1.7,.01,.067),float3(.55,.06,1.6),_Sunset);
     float3 led=lerp(ice,rose,step(0,i.local.x));
     float3 white=float3(.9,1,1.22);
     float3 c=0;
     float3 steel=float3(.013,.024,.043);
     float fine=saturate(1-d/70);
     UNITY_BRANCH if (_Part<.5)
     {
       UNITY_BRANCH if(y>.006)
       {
         c=steel*(.4+1.2*stripe(x-9.73,.045))+.014;
         // Low crash rail with bevels, breaks between light sections and reflective marker plates.
         float join=abs(frac((z+.12)*.25)-.5);
         c*=.65+.3*stripe(y-.276,.018);
         c+=led*1.75*stripe(y-.21,.033)*(1-stripe(join,.016));
         c+=white*.70*stripe(y-.156,.095)*stripe(join,.012);
         c+=led*.19*exp2(-abs(y-.21)*6);
         c+=led*stripe(y-3,.8)*.58;
         if (y>6.8 && x<9.15) c=white*3+led;
         if (y<.15) c+=.25*stripe(abs(frac(z*.25)-.5),.046);
       }
       else if (y<-.012)
       {
         c=steel+led*(.08+1.7*stripe(y+.45,.07));
       }
       else
       {
         float2 uv=i.world.xz*.24;
         float2 pebble=tex2D(_Grain,uv).xy*2-1;
         float rough=tex2D(_Rough,uv).r;
         float3 stone=tex2D(_Tarmac,uv).rgb;
         // Asphalt pores break up the wet surface, while tyre paths polish the inner lanes.
         float patch=tex2D(_Rough,i.world.xz*float2(.074,.037)).r;
         float lane=abs(frac(x/4.25)-.5)*4.25;
         float polish=1-smoothstep(.12,.51,abs(lane-.88));
         float water=saturate(.13+.68*(1-smoothstep(.43,.77,rough))+.31*polish+.52*(.53-patch));
         float2 screen=i.screen.xy/i.screen.w;
         float2 bend=pebble*float2(.042,.108)*(1-.58*water)*saturate(1.5-d*.035);
         float2 reflected=saturate(screen+bend);
         float3 mirror=tex2D(_WetReflection,reflected).rgb*.45;
         float2 k=float2(.001,.004+abs(bend.y)*.45);
         mirror+=(tex2D(_WetReflection,reflected+k).rgb+tex2D(_WetReflection,reflected-k).rgb)*.275;
         float lampDelta=9.5*(abs(i.local.z)-.51);
         float lamps=exp2(-lampDelta*lampDelta);
         float fres=pow(1-saturate(_WorldSpaceCameraPos.y/max(d,.01)),3);
         float mid=abs(frac(x/4.25+.5)-.5)*4.25;
         float dash=abs(frac((z-1)*.111111)-.5);
         float paint=stripe(mid,.084)*stripe(dash,.186)*step(x,7.8);
         paint+=stripe(x-8.39,.089)+stripe(x-8.61,.028);
         float seam=stripe(abs(frac(z*.08333)-.5),.0019);
         float wear=saturate(.89+pebble.x*1.1-.14*rough);
         float3 albedo=stone*(.15+.14*lamps)*(.91+patch*.32-.25*polish)+float3(.003,.008,.016);
         float3 laneWhite=lerp(float3(.42,.55,.66),float3(.70,.61,.53),_Sunset);
         albedo+=paint*wear*laneWhite;
         albedo-=seam*.009;
         // Race kerbs and grooved drainage strips. Keep the apex and tile approach clear.
         float kerb=stripe(x-8.96,.264);
         float block=smoothstep(.47,.52,frac(z*.36+.27*x));
         float3 border=lerp(white*.36,led*.39,block);
         albedo=lerp(albedo,border*wear,kerb);
         float drain=stripe(x-9.385,.14);
         albedo=lerp(albedo,steel*(.24+stripe(frac(z*4)-.5,.11)),drain);
         albedo+=led*exp2(-(9.7-x)*1.45)*.20;
         float3 pool=lerp(float3(.16,.36,.56),float3(.6,.24,.09),_Sunset);
         albedo+=pool*lamps*.081*(.7+pebble.y);
         albedo+=headlights(i.world-_P1World)+headlights(i.world-_P2World);
         float occlusion=lerp(.31,1,SHADOW_ATTENUATION(i));
         float shine=(.096+.29*water+.32*fres)*(1-.5*saturate(paint+kerb+drain));
         c=albedo*occlusion+min(mirror,3.5)*shine;
         // Recessed lane reflectors and a raised edge light at each expansion joint.
         float stud=stripe(mid,.064)*stripe(dash-.275,.012)*step(x,7.8);
         float3 beacon=lerp(white,led,.40);
         c+=beacon*stud*1.57+white*stripe(x-8.59,.072)*stripe(dash,.018)*1.17;
         float endDist=(1-abs(i.local.z))*length(unity_ObjectToWorld._m02_m12_m22);
         c+=led*stripe(endDist-.21,.067)*1.24;
         float caution=stripe(endDist-1.02,.71)*stripe(x-7.3,.94);
         c=lerp(c,lerp(steel*.36,white*.56,step(.5,frac((x+z)*.87))),caution*.92);
         // Grazing reflections from distant lamps taper across the passing lanes.
         float streak=exp2(-abs(x-7.73+pebble.x*.45)*2.8);
         c+=pool*streak*lamps*(1.6-rough)*.39;
       }
     }
     else if (_Part<8.5)
     {
       float band=abs(frac((x+y)*1.38)-.5);
       float3 accentGate=(_Part==5)?float3(.018,1.08,.48):(_Part==6?ice:rose);
       float edge=abs(i.local.z);
       float beam=max(y-7.2,max(x-9.1,(x+y-14.2)*.72));
       c=steel*.8+steel*stripe(beam-.08,.05)*2;
       c+=.08*stripe(band-.42,.01);
       c+=accentGate*(.09+.37*exp2(-8*abs(beam-.29)));
       c+=accentGate*1.8*(stripe(beam-.18,.06)+stripe(beam-.77,.023));
       c+=white*.85*stripe(beam-.35,.03);
       if(edge<.56)c=steel+stripe(edge-.37,.036)*accentGate*2;
       if (y<.07 || (y>7.29 && y<7.91 && edge>.58))
         c=(_Part==7 || _Part==6) ? lerp(steel,white*.86,abs(step(.5,frac(x*1.24))-step(.5,frac((y+i.local.z)*1.66)))) : accentGate*1.45;
       if (y>1 && y<4.2) c+=stripe(abs(frac((x+y)*.91)-.5),.16)*accentGate*.56;
     }
     else
     {
       float rim=abs(i.local.z);
       float panel=abs(frac(z/3+.5)-.5)*3;
       c=steel*(1.1+.26*cos(y*13)+.17*cos(x*5));
       c+=.055*stripe(panel-.26,.036);
       c+=led*(1.7*stripe(panel,.085)+.075*stripe(panel,.4));
       c+=led*(stripe(y-1,.065)+.10*exp2(-abs(y-1)*3));
       if(rim>11.87) c=steel+.58*led*(.38+.62*step(.5,frac(x+y)));
       c+=white*1.4*stripe(y-5.4,.075);
       c+=led*.36*stripe(rim-11.62,.055);
     }
     c=lerp(c,lerp(float3(.018,.052,.102),float3(.068,.032,.096),_Sunset),.93*smoothstep(38,230,d));
     return float4(max(c,0),1);
   }
   ENDCG
  }
  UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
}
