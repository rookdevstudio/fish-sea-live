Shader "FishSea/Shoal"
{
    Properties
    {
        _Color ("Fish tint", Color) = (.05,.32,.42,.7)
        _SwimClock ("Swim time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-30" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct FishVertex
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                half tone : TEXCOORD0;
            };
            half4 _Color;
            float _SwimClock;

            Varyings vert(FishVertex input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 origin = unity_ObjectToWorld._m03_m13_m23;
                float phase = _SwimClock*11.5 + origin.x*1.9 + origin.y*1.7;
                float tail = saturate((.25-input.vertex.x)*1.16);
                input.vertex.z += sin(phase+input.vertex.x*4.2)*tail*tail*.23;
                input.vertex.y += cos(phase)*tail*tail*.036;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.tone = input.color.r*(.95 + .09*sin(phase));
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(_Color.rgb*input.tone, _Color.a);
            }
            ENDCG
        }
    }
}
