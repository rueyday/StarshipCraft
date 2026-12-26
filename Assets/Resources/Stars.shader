// Every star in one mesh. A star is a soft dot a pixel or so wide however the
// window is sized, spread over the pixels it falls between, so it never blinks
// as the camera turns. The brightest carry a faint cross and a slow twinkle.
Shader "StarshipCraft/Stars"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            // uv: which corner. uv2: x how bright, y above 0 for the ones with a cross.
            struct star { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float3 col : COLOR; float4 at : TEXCOORD0; float cross_ : TEXCOORD1; };

            v2f vert (star v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float scale = max(1.0, _ScreenParams.y / 900.0), bright = v.uv2.x;
                float sigma = 0.80 * scale * (1.0 + 0.55 * saturate(bright - 0.75));
                float half_ = v.uv2.y > 0.0 ? 26.0 * scale * v.uv2.y : sigma * 3.6;
                o.pos.xy += v.uv * half_ * 2.0 / _ScreenParams.xy * o.pos.w;
                float phase = dot(v.vertex.xyz, float3(0.013, 0.027, 0.041));
                float t = fmod(_Time.y, 628.3185);
                float wink = 1.0 + (0.05 + 0.10 * saturate(bright)) * sin(t * (1.0 + frac(phase) * 2.0) + phase) * sin(t * 0.7 + phase * 1.7);
                o.col = v.color.rgb * bright * wink;
                o.at = float4(v.uv * half_, sigma, half_);
                o.cross_ = v.uv2.y;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float2 p = i.at.xy;
                float s = i.at.z, r2 = dot(p, p);
                float dot_ = exp(-r2 / (2.0 * s * s));
                float3 c = i.col * dot_ + saturate(i.col - 0.8) * dot_;
                if (i.cross_ > 0.0)
                {
                    float2 a = abs(p) / i.at.w; // 1 at the edge
                    float fade = saturate(1.0 - sqrt(r2) / i.at.w);
                    float arms = exp(-a.y * a.y * i.at.w * i.at.w / (0.9 * s * s)) * exp(-a.x * 5.0) + exp(-a.x * a.x * i.at.w * i.at.w / (0.9 * s * s)) * exp(-a.y * 5.0);
                    c += i.col * (arms * 0.34 + 0.16 * exp(-sqrt(r2) / (s * 3.2))) * fade * fade;
                }
                return float4(c, 1.0);
            }
            ENDCG
        }
    }
}
