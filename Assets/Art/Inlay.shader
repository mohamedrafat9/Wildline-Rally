Shader "Slipstream/Induction"
{
 Properties
 {
   _Part ("Type",Float)=1
   _Tint ("Lamp",Color)=(.15,.82,1,1)
   _Grain ("Surface texture",2D)="grey"{}
 }
 SubShader
 {
   Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "DisableBatching"="True" }
   Cull Off
   CGINCLUDE
   #include "UnityCG.cginc"
   float _Part;
   float4 _Tint;
   sampler2D _Grain;
   struct v2f {
     float4 pos : SV_POSITION;
     float3 local : TEXCOORD0;
     float3 world : TEXCOORD1;
     float kind : TEXCOORD2;
   };
   v2f vert(appdata_base v)
   {
     v2f o;
     o.local=v.vertex.xyz;
     o.kind=v.vertex.y>.1 ? 1 : (abs(v.vertex.y+.011)<.0005 ? 2 : 0);
     if(o.kind==1 && _Part==2) v.vertex.x*=1.8;
     o.pos=UnityObjectToClipPos(v.vertex);
     o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
     return o;
   }
   float lineAA(float a,float hw,float aa)
   {
     return 1-smoothstep(hw-aa,hw+aa,abs(a));
   }
   float cutCorner(float2 p) { return max(max(p.x,p.y),(p.x+p.y+.76)*.5); }
   float3 lamp()
   {
     if(_Part==1) return float3(.18,.78,.25);
     if(_Part==2) return float3(1.05,.62,.14);
     if(_Part==3) return float3(.95,.17,.09);
     return float3(.12,.68,.72);
   }
   float shield(float2 p)
   {
     float x=abs(p.x);
     return max(max(x-.65,p.y-.64+.24*x),max(-p.y-.76+.76*x,-p.y-1.19+1.73*x));
   }
   float octagon(float2 p) {p=abs(p);return max(max(p.x,p.y),.7071*(p.x+p.y));}
   float tick(float2 p,float aa)
   {
     return lineAA(p.y-abs(p.x+.11)+.18,.093,aa)*lineAA(p.x,.34,aa);
   }
   ENDCG
   Pass
   {
     ZWrite On
     CGPROGRAM
     #pragma vertex vert
     #pragma fragment basePanel
     #pragma target 3.5
     float4 basePanel(v2f i):SV_Target
     {
       clip(.45-i.kind);
       float2 uv=i.local.xz;
       float x=abs(uv.x), z=uv.y;
       float2 aa=clamp(fwidth(uv)*.6,.005,.30);
       float a=max(aa.x,aa.y);
       float3 dye=lamp();
       float t=_Time.y;
       float edge=cutCorner(abs(uv));
       float3 grain=tex2D(_Grain,i.world.xz*.39).rgb;
       float noise=saturate(.82 + grain.y*.36);
       float3 steel=float3(.082,.067,.049)*noise;
       float3 c=steel + dye*.025;
       float ribs=lineAA(frac(z*2)-.5,.3,min(.49,aa.y*2));
       float corner=step(3.48,x)*step(3.48,abs(z));
       float bolt=length(float2(x-3.81,abs(z)-3.83));
       float live=.5+.5*cos(z*1.25-t*5);
       float3 silver=float3(.75,.67,.50);
       float3 pearl=lerp(float3(.91,1,1),dye,.23);
       float ring=lineAA(edge-4.46,.105,a);
       float barrier=lineAA(edge-4.71,.05,a);
       float bevel=lineAA(edge-4.89,.085,a);
       float runner=lineAA(x-4.52,.17,aa.x)*lineAA(z,3.78,aa.y);
       float rail=lineAA(x-4.50,.097,aa.x)*lineAA(z,3.76,aa.y);
       float segment=lineAA(frac(z*.84)-.5,.425,min(.475,aa.y*.84));
       // Satin metal perimeter, illuminated kerbs, recessed corner fasteners.
       c+=silver*(.21*bevel+.27*barrier+.48*corner*lineAA(bolt-.103,.03,a));
       c+=dye*(.11*ribs+.76*ring+.10*exp2(-abs(edge-4.44)*3));
       c=lerp(c,steel*1.4+.09*silver,runner);
       c+=rail*segment*(dye*(.7+1.28*live)+pearl*.24);
       float inside=1-smoothstep(3.96-a,3.96+a,edge);
       float3 field=steel*.42+dye*(.044+.06*live);
       field+=dye*.08*ribs+grain.r*.012;
       if(_Part==1)
       {
         // Three forward-facing blades with sequenced, bright leading edges.
         float s=z+.54*x-.83;
         float d=abs(s-2.32*clamp(round(s/2.32),-1,1));
         float flash=pow(saturate(.5+.5*cos(2.094*round(s/2.32)-t*6)),2);
         float width=lineAA(x,3.45,aa.x);
         field+=width*dye*(.12+.40*flash)*exp2(-d*1.3);
         field+=width*lineAA(d,.58,a)*dye*(.5+1.14*flash);
         field+=width*lineAA(d,.28,a)*pearl*(.88+flash);
         field+=lineAA(x-3.69,.065,aa.x)*dye*1.46;
       }
       else if(_Part==2)
       {
         // Five take-off markings across the full width of the launch ramp.
         float blade=abs(frac(uv.x*.677+.5)-.5)*2;
         float guide=z+2.1*blade-.9;
         float bands=lineAA(abs(guide)-1.64,.88,aa.y+aa.x);
         field+=dye*(.36+.47*live);
         field+=bands*lineAA(blade,.82,aa.x*1.4)*(pearl*.81+dye*.52);
         field+=lineAA(abs(z)-3.66,.14,aa.y)*dye;
       }
       else if(_Part==3)
       {
         // Retroreflective diagonals around two broad braking bands.
         float hatch=lineAA(frac((z-x*.72)*.46)-.5,.224,min(.43,a*.46));
         float rim=smoothstep(2.58-a,2.58+a,edge);
         float pulse=.81+.19*cos(5*t);
         field+=dye*pulse*(.13+1.17*rim*hatch+.67*lineAA(edge-2.75,.11,a));
         float crossbar=lineAA(abs(z)-1.02,.49,aa.y)*lineAA(x,2.31,aa.x);
         field+=crossbar*(dye*1.35+pearl*.7);
       }
       else
       {
         float2 p=uv*float2(.228,.193);
         float sd=shield(p);
         float hex=abs(frac((uv.x+.48*uv.y)*1.35)-.5);
         field+=dye*(.085*lineAA(hex,.05,.06)+.24*step(sd,0));
         field+=lineAA(sd,.083,.21*a)*(dye+pearl*.66);
         field+=tick(p,.21*a)*(dye*.64+pearl);
       }
       c=lerp(c,field,inside);
       float farFade=smoothstep(45,135,distance(_WorldSpaceCameraPos,i.world));
       return float4(lerp(c*noise,dye*.26,farFade),1);
     }
     ENDCG
   }
   Pass
   {
     Blend One OneMinusSrcAlpha
     ZWrite Off
     CGPROGRAM
     #pragma target 3.5
     #pragma vertex vert
     #pragma fragment projection
     float4 projection(v2f i):SV_Target
     {
       clip(i.kind-.45);
       float d=distance(_WorldSpaceCameraPos,i.world);
       float3 dye=lamp();
       float t=_Time.y;
       if(i.kind>1.5)
       {
         float2 p=abs(i.local.xz);
         float2 diff=max(0,p-4.35);
         float a=exp2(-diff.x*2.29-diff.y*1.19);
         float grain=tex2D(_Grain,i.world.xz*.46).r;
         a*=smoothstep(.0,.25,7-p.x)*(1-smoothstep(6,8,p.y));
         a*=(.18+.32*grain)*(.8+.2*sin(4*t+p.x));
         return float4(dye*a,0);
       }
       // Approach symbols fade out just before the car reaches their tile.
       float2 p=float2(i.local.x*.465,(i.local.y-1.41)*.87);
       float x=abs(p.x);
       float aa=clamp(.56*max(fwidth(p.x),fwidth(p.y)),.009,.11);
       float3 core=float3(1,.97,.94);
       float icon=0, rim=0, back=0, halo=0;
       float travel=.5+.5*cos(t*4);
       if(_Part==1)
       {
         float ch=abs(p.y+.70*x-.27-.075*travel)-.385;
         float span=lineAA(x,.79,aa);
         icon=lineAA(ch,.086,aa)*span;
         rim=lineAA(ch,.177,aa)*span;
         halo=exp2(-abs(ch)*5)*lineAA(x,.82,.21);
         back=lineAA(ch,.25,aa)*lineAA(x,.82,aa);
       }
       else if(_Part==2)
       {
         float h=abs(frac(p.x*1.27+.5)-.5)*2;
         float arrow=p.y+.94*h-.50-.13*travel;
         icon=lineAA(arrow,.083,aa*2)*lineAA(h,.66,aa*2);
         rim=lineAA(arrow,.205,aa*2)*lineAA(h,.72,aa*2);
         halo=exp2(-abs(arrow)*4)*lineAA(h,.79,.19);
         back=lineAA(arrow,.27,aa)*lineAA(h,.76,aa);
       }
       else if(_Part==3)
       {
         float sd=octagon(p)-.72;
         back=1-smoothstep(.075-aa,.075+aa,sd);
         icon=lineAA(p.y,.107,aa)*lineAA(p.x,.477,aa);
         rim=lineAA(sd,.071,aa);
         halo=exp2(-abs(sd)*7)+.04*back;
       }
       else
       {
         float sd=shield(p);
         back=1-smoothstep(.08-aa,.08+aa,sd);
         rim=lineAA(sd,.074,aa);
         icon=tick(p,aa);
         halo=exp2(-abs(sd)*7)+.12*back;
       }
       float strength=smoothstep(7.4,12.5,d)*(1-smoothstep(63,90,d));
       float scan=1-.078*cos(93*p.y-t*4)*saturate(1-14*aa);
       float3 col=core*icon*1.66+dye*(.22*halo+1.19*rim+.088*back);
       return float4(col*scan*strength,saturate(.78*back+icon+rim)*strength);
     }
     ENDCG
   }
 }
}
