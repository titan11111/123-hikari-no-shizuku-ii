// 光の層を画面へ重ねる。0.5で元のまま、それより暗いと影、明るいと光る(2倍乗算)。
Shader "SlimeVania/LightMultiply"
{
    Properties { _MainTex ("Light", 2D) = "gray" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend DstColor SrcColor
        ZWrite Off ZTest Always Cull Off Lighting Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target { fixed3 c = tex2D(_MainTex, i.uv).rgb; return fixed4(min(c, 1), 1); }
            ENDCG
        }
    }
}
