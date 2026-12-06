// ボス用のドット絵ライティング。絵の明るさの凹凸と輪郭から向き(法線)を作り、
// 周りの光(ランプ・攻撃の光・スライム)で陰影を付ける。ビルトインRP用。
Shader "SlimeVania/LitSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Bump ("Bump", Float) = 3
        _Edge ("Edge", Float) = 1.6
        _Ambient ("Ambient", Color) = (0.52, 0.52, 0.66, 1)
        _Flip ("Flip", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Bump, _Edge, _Flip;
            fixed4 _Ambient;
            // xy=位置(ワールド) z=高さ(画面手前へ) w=届く距離 / rgb=色 a=強さ
            float4 _BossLightPos[6];
            float4 _BossLightColor[6];
            float _BossLightCount;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; fixed4 color : COLOR; };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                return o;
            }

            float Height (float2 uv)
            {
                fixed4 c = tex2D(_MainTex, uv);
                return dot(c.rgb, float3(.3, .59, .11)) * c.a;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                clip(c.a - .01);
                float2 t = _MainTex_TexelSize.xy;
                float dx = Height(i.uv + float2(t.x, 0)) - Height(i.uv - float2(t.x, 0));
                float dy = Height(i.uv + float2(0, t.y)) - Height(i.uv - float2(0, t.y));
                // 輪郭の近くは外へ向かって丸く落ちる(厚みに見える)
                float ax = tex2D(_MainTex, i.uv + float2(t.x * 2, 0)).a - tex2D(_MainTex, i.uv - float2(t.x * 2, 0)).a;
                float ay = tex2D(_MainTex, i.uv + float2(0, t.y * 2)).a - tex2D(_MainTex, i.uv - float2(0, t.y * 2)).a;
                float3 n = normalize(float3(-(dx * _Bump + ax * _Edge) * _Flip, -(dy * _Bump + ay * _Edge), 1));

                float3 light = _Ambient.rgb;
                for (int k = 0; k < 6; k++)
                {
                    if (k >= (int)_BossLightCount) break;
                    float4 p = _BossLightPos[k];
                    float3 d = float3(p.xy - i.world.xy, p.z);
                    float fade = saturate(1 - length(d.xy) / p.w);
                    fade *= fade;
                    float3 l = normalize(d);
                    float diffuse = saturate(dot(n, l));
                    float shine = pow(saturate(dot(n, normalize(l + float3(0, 0, 1)))), 18);
                    light += _BossLightColor[k].rgb * _BossLightColor[k].a * fade * (diffuse + shine * 1.4);
                }
                // ドット絵らしく明るさを段にする
                light = floor(light * 10 + .5) / 10;
                c.rgb *= light;
                return c;
            }
            ENDCG
        }
    }
}
