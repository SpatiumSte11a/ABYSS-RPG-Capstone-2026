Shader "Abyss/Tile Selector"
{
    Properties
    {
        _MainTex ("Selector Sheet", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
    }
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
            sampler2D _MainTex;
            float4 _Color;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(Input input)
            {
                Output output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                // Use the first 64x64 frame of the two-frame sheet.
                output.uv = float2(input.uv.x * 0.5, input.uv.y);
                return output;
            }
            float4 frag(Output input) : SV_Target
            {
                return tex2D(_MainTex, input.uv) * _Color;
            }
            ENDHLSL
        }
    }
}
