Shader "FishSea/Ocean"
{
    Properties { _Surface ("Waterline", Float) = 4.1 _Bottom ("Seabed", Float) = -7.3 _Clock ("Time", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Geometry-20" "RenderType"="Opaque" }
        Cull Off ZWrite On
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local __ FISHSEA_LINEAR
            #include "UnityCG.cginc"
            float _Surface, _Bottom, _Clock;
            struct Varyings { float4 vertex : SV_POSITION; float2 world : TEXCOORD0; };
            Varyings vert(appdata_base input)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(input.vertex);
                o.world = mul(unity_ObjectToWorld, input.vertex).xy;
                return o;
            }
            float hash(float2 p)
            {
                p = frac(p * float2(.3183099,.3678794) + .13);
                return frac(p.x * p.y * (p.x + p.y) * 19.19);
            }
            float noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(cell), hash(cell+float2(1,0)), f.x),
                            lerp(hash(cell+float2(0,1)), hash(cell+1), f.x), f.y);
            }
            float cloud(float2 p)
            {
                return .57*noise(p) + .27*noise(p*2.17+9) + .11*noise(p*4.41-3) + .05*noise(p*8.2);
            }
            float caustic(float2 p, float time)
            {
                float a = sin(p.x * 1.19 + cos(p.y * 1.43 - time*.8) * 1.46 + time);
                float b = sin(p.y * 1.79 + cos(p.x * 1.62 + time*.46) * 1.88 - time*.74);
                return pow(saturate(1 - abs(a+b)), 7);
            }
            fixed4 frag(Varyings input) : SV_Target
            {
                float2 p = input.world;
                float t = _Clock;
                float wave = sin(p.x*.54 + t*1.35)*.15 + sin(p.x*1.24 - t*.94)*.08
                           + sin(p.x*2.78 + t*1.7)*.026;
                float surface = _Surface + wave;
                float3 color;
                if (p.y >= surface)
                {
                    float h = saturate((p.y - surface)/5.2);
                    float2 fromSun = p - float2(-9.4,7.65);
                    float sunHalo = exp(-length(fromSun*float2(.15,.29))*1.42);
                    float sunDisc = 1-smoothstep(.43,.49,length(fromSun));
                    float horizonGlow = exp(-abs(fromSun.x)*.098)*exp(-h*4.3);
                    color = lerp(float3(.74,.86,.89),float3(.23,.57,.85),pow(h,.63));
                    color = lerp(color,float3(1,.78,.59),saturate(sunHalo*.50 + horizonGlow*.43));
                    color = lerp(color,float3(1,.96,.82),sunDisc*.94);
                    float n = cloud(p*float2(.125,.76)+float2(t*.025,4));
                    float cloudCover = smoothstep(.48,.70,n)*smoothstep(.08,.50,h);
                    float3 cloudColor = lerp(float3(.83,.92,.98),float3(1,.87,.75),sunHalo);
                    color = lerp(color,cloudColor,cloudCover*.73*(1-sunDisc*.80));
                    color = lerp(color,float3(.63,.86,.90),exp(-h*16)*.30);
                }
                else
                {
                    float depth = saturate((surface - p.y)/max(.1,_Surface - _Bottom + 1.45));
                    float light = exp(-abs(p.x + 8.5 - depth*8)*.069);
                    float3 shallow = lerp(float3(.035,.51,.67),float3(.13,.80,.75),light);
                    float3 middle = lerp(float3(.045,.28,.46),float3(.055,.43,.51),light);
                    color = lerp(shallow,middle,smoothstep(0,.68,depth));
                    color = lerp(color,float3(.035,.105,.24),smoothstep(.36,1,depth));
                    color += (cloud(p*.22+float2(t*.039,-t*.019))-.5)*float3(.06,.12,.16);

                    float beam = p.x - depth*9.7 + sin(t*.31)*.6;
                    float rays = pow(saturate(.48+.31*sin(beam*1.29)+.19*sin(beam*2.72-1.8)),4);
                    rays += pow(saturate(.48+.41*cos((beam-1.4)*.47+t*.18)),6)*.70;
                    float reach = 1-depth;
                    color += float3(.38,.68,.64)*rays*reach*reach*(.13+.29*light);

                    float distantReef = _Bottom + 1.1 + noise(float2(p.x*.18,1))*.94
                        + noise(float2(p.x*.47,6))*.68;
                    float reefMask = 1-smoothstep(-.34,.31,p.y-distantReef);
                    color = lerp(color,color*float3(.63,.77,.88),reefMask*.53);
                    float d = surface-p.y;
                    float ripple = caustic(float2(p.x*2.7,d*6.2),t*1.45);
                    color += float3(.40,.71,.65)*ripple*exp(-d*1.39)*.28;
                    float crest = (1-smoothstep(.013,.073,d))*lerp(.32,.93,noise(float2(p.x*4.0+t*.68,2.6)));
                    color = lerp(color,float3(.83,1,.94),crest);
                    float reflection = caustic(float2(p.x*4.2,d*4.1),t*.66)*light;
                    color += float3(.27,.21,.10)*reflection*exp(-d*2.85);
                    color += float3(.075,.25,.23)*exp(-abs(d-.17-sin(p.x*.99+t*.9)*.055)*8)*.41;
                    float shelf = _Bottom-.14 + sin(p.x*.22+.8)*.36 + sin(p.x*.48)*.18
                                             + (noise(float2(p.x*.68,3))-.5)*.48;
                    float terrain = 1-smoothstep(-.09,.16,p.y-shelf);
                    float grain = .64*noise(p*2.1) + .36*noise(p*12.4);
                    float floorLight = caustic((p + float2(p.y*.41,0))*float2(2.4,5.7),t*.84);
                    float3 sand = lerp(float3(.07,.15,.20),float3(.33,.42,.38),grain);
                    sand += floorLight*float3(.15,.22,.17)*exp(-abs(p.y-shelf)*.71);
                    color = lerp(color,sand,terrain*.94);
                    float edge = saturate(abs(p.x)/22);
                    color *= 1-edge*edge*.15;
                }
                #if defined(FISHSEA_LINEAR)
                    color = GammaToLinearSpace(saturate(color));
                #endif
                return fixed4(saturate(color),1);
            }
            ENDCG
        }
    }
}
