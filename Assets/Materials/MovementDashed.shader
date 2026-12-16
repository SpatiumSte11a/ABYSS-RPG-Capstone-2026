Shader "Abyss/Movement Dashed"
{
    Properties
    {
        _MainTex ("Line Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Repeat ("Dashes Per Unit", Float) = 3
        _DashLength ("Dash Length", Range(0.1,1)) = 0.6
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
            float4 _MainTex_ST, _Color;
            float _Repeat, _DashLength;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Output vert(Input input)
            {
                Output output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }
            float4 frag(Output input) : SV_Target
            {
                float4 color = tex2D(_MainTex, TRANSFORM_TEX(input.uv, _MainTex)) * input.color;
                color.a *= step(frac(input.uv.x * _Repeat), _DashLength);
                return color;
            }
            ENDHLSL
        }
    }
}
