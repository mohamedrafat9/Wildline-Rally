Shader "Slipstream/Automotive"
{
    Properties
    {
        _Color ("Lacquer colour", Color) = (0.02, 0.70, 0.99, 1)
        _Mode ("Surface override (-1 reads the car mesh)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            float4 _Color;
            float _Mode;
            float _Sunset; // Global shared with the city's lighting.
            float _Brake;
            float4 _WheelRoll;

            struct VehicleVertex
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 surface : TEXCOORD2;
                float3 local : TEXCOORD3;
                SHADOW_COORDS(4)
                UNITY_FOG_COORDS(5)
            };

            VehicleVertex vert(appdata_base v)
            {
                VehicleVertex o;
                UNITY_INITIALIZE_OUTPUT(VehicleVertex, o);
                // The imported tyre, rim, hub and disc share a pivot. The caliper stays fixed.
                float2 axle = float2(.387755, v.vertex.z > 0 ? 1.25929 : -1.56770);
                float2 spoke = v.vertex.yz - axle;
                if (_WheelRoll.z > .5 && abs(v.vertex.x) > .69 && dot(spoke,spoke) < .155 && v.texcoord.x < .90)
                {
                    float2x2 roll = float2x2(_WheelRoll.y,-_WheelRoll.x,_WheelRoll.x,_WheelRoll.y);
                    v.vertex.yz = axle + mul(roll,spoke);
                    v.normal.yz = mul(roll,v.normal.yz);
                }
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.surface = v.texcoord.xy;
                // Physical metres along the car axes, independent of model import scale.
                o.local = v.vertex.xyz * float3(length(unity_ObjectToWorld._m00_m10_m20),
                    length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // UV.x assigns one of ten surfaces. UV.y is baked ambient occlusion.
            // A manual override also allows previewing individual finishes in the Inspector.
            float surfaceID(float u)
            {
                if (_Mode < -.5) return clamp(floor(u * 10 + .0001), 0, 9);
                if (_Mode < .5) return 0;
                if (_Mode < 1.5) return 2;
                if (_Mode < 2.5) return 7;
                if (_Mode < 3.5) return 8;
                if (_Mode < 4.5) return 5;
                if (_Mode < 5.5) return 4;
                if (_Mode < 6.5) return 3;
                return 6;
            }

            float fifth(float x) { float xx = x*x; return xx*xx*x; }

            float cellNoise(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            // Integrated light strips retain their brightness when narrower than a pixel.
            float strip(float offset, float width, float blur)
            {
                float footprint = max(.001, blur);
                return (1 - smoothstep(width - footprint, width + footprint, abs(offset)))
                       * min(1, width / footprint);
            }

            // Reflection proxy for the two city streets. Project the reflected view ray on
            // side facades, gantries and the road. Each plane moves in correct parallax as
            // either car passes it. The two cameras always use their own view direction.
            float3 street(float3 p, float3 r, float roughness, float3 primary, float3 secondary)
            {
                float3 sky = lerp(float3(.020,.055,.120), float3(.080,.035,.115), _Sunset);
                float3 env = sky * (.45 + 1.65 * exp2(-5 * abs(r.y)));
                float3 neon = lerp(secondary, primary, smoothstep(-.25,.25,r.x));
                float above = smoothstep(-.04,.13,r.y);
                env *= lerp(.32,1.0,above);

                // Rows of irregularly occupied windows and a continuous neon cornice.
                float wallT = max(0, 18 - sign(r.x) * p.x) / max(.18, abs(r.x));
                float2 wall = p.zy + r.zy * wallT;
                float2 tile = wall * float2(.19,.255);
                float2 cell = abs(frac(tile) - .5);
                float2 footprint = fwidth(tile) * .54 + roughness * .36;
                float2 aa = clamp(footprint,.005,.38);
                float visible = 1 - smoothstep(.26,1.1,max(footprint.x, footprint.y));
                float room = cellNoise(floor(tile));
                float lights = strip(cell.x,.34,aa.x) * strip(cell.y,.17,aa.y);
                float3 office = lerp(float3(.42,.72,1),float3(1,.66,.36),step(.89,room));
                float wallMask = smoothstep(.17,.54,abs(r.x)) * smoothstep(.1,3,wall.y);
                float3 facade = office * lights * smoothstep(.44,.91,room) * visible;
                float signLight = strip(wall.y - 5.6, .41, aa.y * 4 + .08);
                float signHalo = exp2(-.62 * abs(wall.y - 5.6));
                facade += neon * (3.4 * signLight + .56 * signHalo);
                env += wallMask * lerp(facade, .07 + neon * .065, roughness);

                // Long luminaires over the road. Their broad spill remains visible on
                // brushed metal while the clearcoat catches two crisp white filament edges.
                float2 ceiling = p.xz + r.xz * (8.5 - p.y) / max(.14,r.y);
                float rail = abs(ceiling.x) - 4.4;
                float spread = min(1.8, fwidth(ceiling.x) * .48 + roughness * 1.1);
                float filament = strip(abs(rail) - .29,.065,spread);
                float softBox = strip(rail,.45,spread + .12);
                float run = .71 + .29 * cos(ceiling.y * .17);
                float3 top = lerp(float3(.61,.84,1),float3(1,.83,.66),_Sunset);
                env += above * run * (top * (4.8 * filament + 1.85 * softBox)
                       + primary * .62 * exp2(-.55 * abs(rail)));

                // Grazing streaks reflected in the shoulders and downturned rear valance.
                float slope = r.y - .40 * abs(r.x);
                float blur = min(.21, .004 + fwidth(slope) * .65 + roughness * .105);
                float edge = strip(slope,.018,blur) + .32 * strip(slope - .065,.008,blur);
                float low = strip(r.y + .34,.038,blur + .022);
                env += neon * (edge * 2.55 + .32 * exp2(-10 * abs(slope)));
                env += (top * .54 + secondary * .46) * low * (.55 + .20 * sin(p.z * .24));
                return env;
            }

            float4 frag(VehicleVertex i) : SV_Target
            {
                float id = surfaceID(i.surface.x);
                float ao = _Mode < -.5 ? lerp(.18,1,saturate(i.surface.y)) : 1;
                float3 primary = lerp(float3(.035,.83,1.0),float3(1,.39,.065),_Sunset);
                float3 secondary = lerp(float3(1,.035,.21),float3(.48,.12,1),_Sunset);
                float3 baseColor = _Color.rgb;
                float3 lightColor = _LightColor0.rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                    baseColor = GammaToLinearSpace(baseColor);
                    lightColor = GammaToLinearSpace(lightColor);
                #endif

                float3 n = normalize(i.normal);
                float3 v = normalize(UnityWorldSpaceViewDir(i.world));
                float3 l = normalize(UnityWorldSpaceLightDir(i.world));
                float NdotV = saturate(dot(n,v));
                float NdotL = saturate(dot(n,l));
                float3 r = reflect(-v,n);
                float rim = fifth(1 - NdotV);
                float shadow = SHADOW_ATTENUATION(i);
                float3 key = lightColor * shadow;
                float3 sideLight = lerp(secondary,primary,.5 + .5*n.x);
                float sky = saturate(.52 + .48*n.y);
                float contact = smoothstep(-.01,.48,i.world.y);
                float3 fill = lerp(float3(.05,.055,.082),float3(.29,.345,.42),sky);
                fill += sideLight * (.045 + .26 * abs(n.x));
                float3 diffuse = fill + .45 * key * NdotL;

                // Each surface keeps its own roughness and reflectance. Body colour is
                // deliberately restricted to the painted shell, including on the red car.
                float rough = .10;
                float3 albedo = baseColor;
                float3 f0 = .047;
                float coat = 1;
                if (id == 1) { albedo=float3(.024,.034,.048); f0=.19; rough=.24; }
                if (id == 2) { albedo=float3(.006,.019,.035); f0=float3(.078,.104,.138); rough=.055; }
                if (id == 3) { albedo=float3(.018,.021,.029); f0=.039; rough=.55; coat=.38; }
                if (id >= 4 && id <= 6) { albedo=.012; f0=.044; rough=.14; }
                if (id == 7) { albedo=float3(.015,.016,.019); f0=.023; rough=.84; coat=.17; }
                if (id == 8) { albedo=float3(.22,.24,.29); f0=float3(.54,.59,.66); rough=.20; }
                if (id == 9) { albedo=float3(.89,.018,.008); f0=.057; rough=.32; }

                float3 reflection = street(i.world,r,rough,primary,secondary);
                float3 F = lerp(f0, 1, rim);
                float align = saturate(dot(r,l));
                float lobe = exp2((align - 1) * lerp(190,9,rough));
                float3 spec = reflection * F * coat * (1 - rough * .55) * 1.55;
                spec += key * F * lobe * lerp(12,.65,rough) * coat;

                // A coloured metallic base under a separate neutral dielectric clearcoat.
                float3 paint = albedo * diffuse * (1 - .55 * rim);
                float flakes = cellNoise(floor((i.local.xy + i.local.zz * .73) * 165));
                if (id == 0)
                {
                    float flakeLight = .94 + .10 * flakes;
                    float3 pearl = sqrt(max(baseColor,.001)) * (sideLight + .32);
                    paint *= flakeLight * (1.04 + .38 * sky);
                    paint += pearl * (.055 + .11 * abs(n.x) + .21 * lobe);
                    paint += baseColor * (.24 * exp2(-5 * abs(r.y)) + .08);
                    paint *= .36 + .46 * sky * sky + .08 * sin(i.world.z * .33);
                }

                // Lens facets and segmented LED cores. Derivatives soften the pattern when
                // a car shrinks into the distance on the opposite half of the screen.
                float2 lensUV = i.local.xy * float2(17,25);
                float2 ledAA = min(.5, fwidth(lensUV) * .5);
                float2 lensCell = abs(frac(lensUV)-.5);
                float leds = strip(lensCell.x,.38,ledAA.x) * strip(lensCell.y,.31,ledAA.y);
                float3 emission = 0;
                if (id == 4) emission = float3(.75,1.02,1.52) * (.83 + .78 * leds);
                if (id == 5) emission = (float3(1.18,.007,.003) + float3(1.38,.116,.067) * leds) * (1+2*_Brake);
                if (id == 6) emission = float3(1.56,.25,.004) * (.78 + .68 * leds);
                float3 colour = (paint * ao + spec * sqrt(ao)) * lerp(.48,1,contact);
                // Soft shoulder on high intensities to retain the pigment under highlights.
                colour = max(0, colour);
                colour = colour / (1 + .29 * colour) + emission;
                // Rear fascia follows the contours of the two body shells in local metres.
                float x = abs(i.local.x), y = i.local.y;
                float aa = clamp(.57 * max(fwidth(i.local.x),fwidth(y)),.002,.038);
                if (i.local.z < -1.94 && y < .93 && (id == 0 || id == 1))
                {
                    float fascia = y - (.802 + .106*x*x);
                    float panel = strip(fascia,.060,aa)*strip(x,.822,aa);
                    float3 carbon = float3(.005,.008,.014) + .21*spec;
                    colour = lerp(colour,carbon,panel);
                    float3 red = float3(1,.008,.003);
                    float ledLine = strip(fascia-.018,.009,aa)*strip(x,.781,aa);
                    float blade = strip(fascia+.012,.021,aa)*strip(x-.624,.157,aa);
                    float bar = strip(frac((x-.72*fascia)*14)-.5,.39,min(.46,aa*14));
                    colour += red*(ledLine*1.3+blade*(.27+1.85*bar))*(1+2.25*_Brake);
                    colour += red*.23*exp2(-abs(fascia)*23)*strip(x,.79,.11);

                    // Inset number panel, silver surround and an original three-slash badge.
                    float2 t = float2(i.local.x,y-.585);
                    float edge = max(x-.208,abs(t.y)-.061);
                    float frame = 1-smoothstep(.009-aa,.009+aa,edge);
                    float inset = 1-smoothstep(-aa,aa,edge);
                    colour = lerp(colour,.135+spec*.3,frame);
                    colour = lerp(colour,float3(.005,.010,.019)+.018*saturate(t.y*16),inset);
                    float slash = t.x-.46*t.y;
                    float mark = strip(slash,.019,aa)+strip(slash-.061,.019,aa)+strip(slash+.061,.019,aa);
                    colour += mark*strip(t.y,.036,aa)*lerp(float3(.86,.94,1),baseColor,step(.028,slash));
                    colour += .22*strip(t.y-.079,.005,aa)*strip(x-.135,.042,aa);

                    // Slanted cooling vents, louvres and the diffuser below the lamps.
                    float slot = max(abs(x-.687-.26*t.y)-.132,abs(t.y+.012)-.074+.2*abs(x-.687));
                    float ribs = strip(frac(y*29)-.50,.14,min(.48,aa*29));
                    colour = lerp(colour,carbon+.055*ribs,1-smoothstep(-aa,aa,slot));
                    colour += red*strip(t.y+.022,.009,aa)*strip(x-.675,.10,aa);
                    if (id == 1 && y < .43)
                    {
                        float vane = strip(frac(7*x)-.5,.069,min(.46,aa*7));
                        colour += float3(.046,.074,.11)*vane*strip(x,.51,aa)*strip(y-.262,.076,aa);
                        colour += .12*strip(y-.20,.008,aa)*strip(x,.47,aa);
                    }
                }
                #ifdef UNITY_COLORSPACE_GAMMA
                    colour = LinearToGammaSpace(colour);
                #endif
                float4 outputColor = float4(colour,1);
                UNITY_APPLY_FOG(i.fogCoord, outputColor);
                return outputColor;
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback Off
}
