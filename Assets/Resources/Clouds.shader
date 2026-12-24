// A planet's cloud deck seen from space: solid weather systems with clear air
// between them, computed from noise (no texture, so no seam and no pinched
// poles), lit and self-shadowed by the star, thickening into haze at the limb.
// Lives in Resources so builds include it.
Shader "StarshipCraft/Clouds"
{
    Properties
    {
        _Color ("Sunlit cloud", Color) = (1,1,1,1)
        _Shade ("Shadowed cloud", Color) = (0.45,0.5,0.6,1)
        _Haze ("Limb haze", Color) = (0.45,0.72,1,1)
        _Cover ("Coverage", Range(0,1)) = 0.55
        _Scale ("Weather scale", Float) = 2.4
        _Bands ("Banding", Float) = 1.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Color, _Shade, _Haze;
            float _Cover, _Scale, _Bands;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float hash (float3 p)
            {
                // Keep the products small. A hash that multiplies up to large
                // numbers amplifies rounding until neighbouring cells disagree
                // about their shared corner, which cuts straight lines in the sky.
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float noise (float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x),
                         lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                    lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x),
                         lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            float fbm (float3 p, int octaves)
            {
                float sum = 0.0, amp = 0.5, norm = 0.0;
                for (int i = 0; i < octaves; i++)
                {
                    sum += amp * noise(p);
                    norm += amp;
                    amp *= 0.55;
                    p = p * 2.03 + 11.7;
                }
                return sum / norm;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.local);
                float3 q = n * _Scale;
                q.y *= _Bands;
                // Drag the noise around by more noise: fronts and swirls, not blobs.
                float3 drift = float3(_Time.x * 0.12, 0.0, 0.0);
                float3 pull = float3(fbm(q + drift, 3), fbm(q + 5.2, 3), fbm(q + 9.1 - drift, 3)) - 0.5;
                float3 at = q + pull * 2.2;
                float thick = fbm(at, 6);
                float edge = 1.0 - _Cover;
                float cloud = smoothstep(edge * 0.75 + 0.1, edge * 0.75 + 0.3, thick) * step(0.01, _Cover);

                float3 wn = normalize(mul((float3x3)unity_ObjectToWorld, n));
                float3 sun = normalize(_WorldSpaceLightPos0.xyz);
                float3 sunLocal = normalize(mul((float3x3)unity_WorldToObject, sun));
                // Thinner toward the star than here? Then this side is in the light.
                float toward = fbm(at + sunLocal * 0.16, 4);
                float relief = saturate(0.6 + (thick - toward) * 3.5);

                float day = saturate(dot(wn, sun) * 1.15 + 0.12);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float limb = pow(1.0 - saturate(dot(wn, view)), 3.0);

                float3 col = lerp(_Shade.rgb, _Color.rgb, relief) * (day * 0.98 + 0.02);
                float haze = limb * _Haze.a * (0.15 + 0.85 * day);
                col = lerp(col, _Haze.rgb * (0.1 + 0.9 * day), saturate(haze * (1.0 - cloud * 0.6)));
                return fixed4(col, saturate(max(cloud * 0.97, haze)));
            }
            ENDCG
        }
    }
}
