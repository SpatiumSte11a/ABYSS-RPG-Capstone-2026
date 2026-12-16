Shader "Abyss/Sprite Edge Glow"
{
    // 스프라이트의 가장자리 픽셀(바로 옆이 투명한 칸)만 밝은 색으로 그리고 깜빡인다. 안쪽 픽셀은 그리지 않는다.
    // Alt 정보 표시에서 상자·부술 수 있는 소품 위에 같은 그림을 겹쳐 그릴 때 쓴다 (PropHighlights).
    // 색은 SpriteRenderer의 Color로 정한다 (부술 수 있는 것 / 상자 / 열린 상자).
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _PulseSpeed ("Pulse Speed", Float) = 5
        _MinAlpha ("Darkest Alpha", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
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
            float4 _MainTex_TexelSize;
            float4 _Color;
            float _PulseSpeed;
            float _MinAlpha;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Output vert(Input input)
            {
                Output output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            float4 frag(Output input) : SV_Target
            {
                if (tex2D(_MainTex, input.uv).a < 0.5) discard;
                float2 texel = _MainTex_TexelSize.xy;
                float neighbours = min(
                    min(tex2D(_MainTex, input.uv + float2(texel.x, 0)).a, tex2D(_MainTex, input.uv - float2(texel.x, 0)).a),
                    min(tex2D(_MainTex, input.uv + float2(0, texel.y)).a, tex2D(_MainTex, input.uv - float2(0, texel.y)).a));
                // 네 방향이 모두 칠해져 있으면 안쪽 픽셀: 그리지 않는다
                if (neighbours >= 0.5) discard;
                float pulse = lerp(_MinAlpha, 1, 0.5 + 0.5 * sin(_Time.y * _PulseSpeed));
                float4 color = _Color * input.color;
                color.a *= pulse;
                return color;
            }
            ENDHLSL
        }
    }
}
