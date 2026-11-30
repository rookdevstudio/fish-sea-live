Shader "FishSea/Particles"
{
    Properties { _Ring ("Bubble rim", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            float _Ring;
            Varyings vert(Input v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2 - 1;
                o.color = v.color;
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                float soft = 1 - smoothstep(.05, .98, r);
                float rim = smoothstep(.52,.88,r)*(1-smoothstep(.87,1,r));
                float specular = (1-smoothstep(.10,.49,length(i.uv-float2(-.31,.43))))*.68;
                i.color.a *= lerp(soft*soft, saturate(.09*soft+rim*.61+specular), _Ring);
                return i.color;
            }
            ENDCG
        }
    }
}
