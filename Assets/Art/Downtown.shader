Shader "Slipstream/Downtown"
{
    Properties
    {
        _Tint ("Facade tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"

            float4 _Tint;
            float _Sunset;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 localNormal : TEXCOORD3;
                nointerpolation float seed : TEXCOORD4;
            };

            float rand2(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                o.localNormal = v.normal;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 pivot = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz;
                o.seed = floor(rand2(floor(pivot.xz * .5)) * 4096.0);
                return o;
            }

            float band(float x, float halfwidth, float aa)
            {
                return 1 - smoothstep(halfwidth - aa, halfwidth + aa, abs(x));
            }
            float periodic(float x, float period)
            {
                return abs(frac(x / period + .5) - .5) * period;
            }

            // Three luminous, oblique speed marks on an LED display with an orbit emblem.
            float3 display(float2 st, float aa, float3 ink, float variant)
            {
                float2 p = st * float2(1.95,1);
                p.x += .21 * p.y;
                float circle = abs(length(p - float2(-.75,0)) - .52);
                float logo = band(circle,.096,aa);
                float sweep = abs(p.y - .17 * (p.x + .75));
                logo = max(logo, band(sweep,.047,aa) * band(p.x + .75,.88,aa));
                float arrows = band(periodic(p.x - .36 * abs(p.y), .417),.117,aa)
                             * band(p.x - .36 * abs(p.y) - .83,.58,aa) * band(p.y,.51,aa);
                float3 backdrop = ink * (.37 + .25 * (st.x * .5 + .5));
                backdrop += ink * .22 * band(st.x + st.y * .24 - .55, .26,.18);
                float art = max(logo,arrows);
                float3 panel = lerp(backdrop, lerp(float3(.84,1,1),float3(1,.96,.79),variant), art);
                panel *= 1 - .1 * sin(st.y * 113) * saturate(1 - aa * 53);
                return panel;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 p = i.local;
                float3 n = normalize(i.normal);
                float3 view = _WorldSpaceCameraPos - i.world;
                float distanceToEye = length(view);
                view /= max(distanceToEye, .01);
                float3 ray = reflect(-view,n);
                float elevation = p.y;
                float tower = clamp(floor((p.z + 40) / 20),0,3);
                float center = tower < .5 ? -30.5 : (tower < 1.5 ? -10.7 : (tower < 2.5 ? 10 : 30));
                float side = step(abs(i.localNormal.z)-.002,abs(i.localNormal.x));
                float u = lerp(p.x,p.z - center,side);
                float facing = abs(i.localNormal.y);
                float ux = max(.002, fwidth(u) * .55);
                float uy = max(.002, fwidth(elevation) * .55);
                float r = rand2(float2(tower, i.seed));
                float warm = saturate(_Sunset);
                float3 accent = lerp(float3(.023,.79,1),float3(1,.52,.14),warm);
                float3 sign = lerp(float3(1,.052,.127),float3(.65,.17,1),warm);
                float3 neon = lerp(accent, sign, step(.66,r));
                float3 steel = lerp(float3(.043,.072,.119),float3(.084,.067,.127),warm);
                float3 tint = _Tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    tint = LinearToGammaSpace(tint);
                #endif
                steel *= lerp(float3(1,1,1), tint, .35);
                float3 color = steel;
                float2 pitch = float2(1.34 + .50 * r, 3.04 + .47 * r);
                float2 cell = float2(u, elevation + 64) / pitch + float2(r * 6, .14);
                float2 id = floor(cell);
                float2 uv = frac(cell);
                float2 aa = float2(ux,uy) / pitch;

                // Reflections of the luminous horizon and adjacent towers across dark glass.
                float horizon = exp2(-5 * abs(ray.y + .045));
                float facingLight = .5 + .5 * dot(n,float3(-.57,.12,-.75));
                float fresnel = 1 - saturate(dot(n,view));
                float reflCoord = dot(ray.xz, float2(10.2,16.3)) + u * .08;
                float refl = lerp(rand2(float2(floor(reflCoord),7.0)),rand2(float2(floor(reflCoord)+1,7.0)),smoothstep(.03,.14,frac(reflCoord)));
                float3 ambient = lerp(float3(.13,.31,.47),float3(.46,.25,.34),warm);
                float3 glass = steel * (.48 + .52 * facingLight) + ambient *
                               (.09 + .62 * horizon) * (.19 + .58 * refl + .7 * fresnel * fresnel);
                glass += accent * (.14 * horizon * band(periodic(reflCoord,6.2), .07, .27));

                // Suites share light levels across adjacent panes. Individual windows
                // carry a roller blind, a darker sill, a ceiling strip and mullions.
                float2 room = float2(floor((id.x + floor(id.y * .5)) * .33),id.y) + floor(r * 200) + 61 * side;
                float office = rand2(room);
                float pane = rand2(id + r * 70);
                float floorUse = rand2(float2(id.y, r * 52));
                float lit = smoothstep(.56,.78,office + .42 * (floorUse - .5) + .19 * (pane - .5));
                float blind = 1 - smoothstep(.36 + .61 * pane - aa.y, .39 + .61 * pane + aa.y,uv.y);
                float ceiling = band(uv.y - .754,.027,aa.y);
                float3 officeLight = lerp(float3(.55,.79,.96),float3(1,.66,.34),
                                     smoothstep(.42,.68,rand2(room + 8.6) + .23 * warm));
                float roomLight = (.23 + .26 * pane + .32 * uv.y) * (.53 + .47 * blind) + .4 * ceiling;
                float windowMask = band(uv.x - .5,.46,aa.x) * band(uv.y - .49,.355,aa.y);
                float frame = band(uv.x - .5,.017,aa.x) * .58;
                float trim = band(uv.y - .095,.013,aa.y) + .45 * band(uv.y - .89,.009,aa.y);
                float3 wall = steel * (.57 + .26 * facingLight + .16 * uv.y);
                float3 interior = glass + officeLight * lit * roomLight;
                color = lerp(wall,interior,windowMask * (1 - frame));
                color += .12 * ambient * trim;
                color += .05 * ambient * band(uv.x - .065,.013,aa.x);
                float far = smoothstep(.21,.68,max(aa.x,aa.y));
                color = lerp(color,glass * .88 + officeLight * (.038 + .09 * floorUse),far);

                // Each tower has a distinct crown profile. The hotel has a separate
                // freestanding billboard, while the telecom tower has a sky terrace.
                float crown = tower < .5 ? 16.65 : (tower < 1.5 ? 31.56 : (tower < 2.5 ? 10.2 : 22.8));
                float roof = tower < .5 ? (29.8 + .44444 * (p.z + 36.8)) :
                             (tower < 1.5 ? 40.2 : (tower < 2.5 ? 14.4 : 39.1));
                float curb = abs(elevation - crown);
                float cornice = abs(elevation - roof + .24);
                float rib = abs(abs(u) - (tower < .5 ? 4.72 : 5.9));
                float neonEdge = min(curb, cornice);
                float behindDeck = 1 - smoothstep(-16,-11,elevation);
                float vert = (1 - smoothstep(crown - .25,crown,elevation)) * smoothstep(-35,-12,elevation);
                float trims = band(neonEdge,.094,uy) + .16 * exp2(-neonEdge * 2.5);
                trims += vert * (.74 * band(rib,.072,ux) + .125 * exp2(-rib * 3)) * step(.28,r);
                color += neon * trims * (1 - .85 * far);
                color += (1 - behindDeck) * .08 * sign * exp2(-.29 * abs(elevation - 2));
                float marquee = (1 - side) * step(2.95,p.z) * step(p.z,3.74) * step(11.56,elevation);
                float2 st = float2((u - .6)/5.82, (elevation - 14.65)/2.88);
                float billboard = step(.5,tower)*step(tower,1.5) * (1 - side) * step(p.z,-17.6);
                if (billboard > .5) st = float2((u + 1.8)/6.47,(elevation - 5.6)/3.1);
                float edge = max(abs(st.x),abs(st.y));
                float signAA = max(ux * .17,uy * .36);
                [branch] if (max(marquee,billboard) > .5 && edge < 1.8)
                {
                    float3 ad = lerp(sign,accent,step(.52,r));
                    float3 led = display(st,signAA,ad,r);
                    color = lerp(color,float3(.035,.04,.06),band(edge,1.05,signAA));
                    color = lerp(color,led,band(edge,1,signAA));
                    color += ad * (.20 * exp2(-abs(edge - 1) * 5));
                }

                if (facing > .67) color = steel + ambient * .08 * horizon;
                if (elevation > roof + .15 && marquee < .5)
                {
                    float louvre = band(periodic(elevation,.48),.066,uy);
                    color = steel * (1.2 + louvre * .47);
                    float tip = tower < 1.5 ? (p.z < -14.8 ? 47 : (p.z > -6.5 ? 44.8 : 55)) : 49;
                    float beacon = saturate((elevation - tip + .8) * 2);
                    color += float3(1,.042,.01) * (beacon + .3 * exp2(-abs(elevation - tip) * 2));
                }
                if (elevation < -40.1)
                {
                    float shop = band(periodic(u,5.8),2.49,ux);
                    float street = band(periodic(elevation + 43,5.15),.14,uy);
                    color = color * (.41 + .59 * shop) + (.36 + .5 * shop) * street * accent;
                    color += .23 * sign * shop * exp2(-abs(elevation + 44));
                }
                float haze = saturate(.82 * smoothstep(52,340,distanceToEye) +
                                       .57 * smoothstep(10,65,-i.world.y));
                float3 fog = lerp(float3(.057,.132,.212),float3(.152,.083,.198),warm);
                fog += ambient * (.28 * smoothstep(9,60,-i.world.y));
                color = lerp(color,fog,haze);
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(max(color,0));
                #endif
                return float4(color,1);
            }
            ENDCG
        }
    }
    FallBack Off
}
