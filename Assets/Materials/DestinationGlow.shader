Shader "Abyss/Destination Glow"
{
    Properties { _Color ("Glow Color", Color) = (0.25, 1, 0.9, 0.65) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(Input input)
            {
                Output output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }
            float4 frag(Output input) : SV_Target
            {
                float2 edge = abs(input.uv - 0.5) * 2;
                float distance = max(edge.x, edge.y);
                float border = exp(-pow((distance - 0.78) / 0.09, 2));
                float halo = exp(-pow((distance - 0.78) / 0.25, 2)) * 0.4;
                float fade = 1 - smoothstep(0.9, 1, distance);
                return float4(_Color.rgb, saturate(border + halo + 0.08) * fade * _Color.a);
            }
            ENDHLSL
        }
    }
}
