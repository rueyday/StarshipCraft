// The face of the sun, on a unit sphere (Sun.cs): boiling granules, dark spots in
// two belts, dark threads, and a limb that reddens. From far off it is simply too
// bright to look at; the detail comes up as you close in, as an eye adjusts.
Shader "StarshipCraft/Sun"
{
    Properties
    {
        _Noise3 ("Noise", 3D) = "" {}
        _Near ("How close the eye is", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"

            float _Near;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; float3 eye : TEXCOORD1; };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                o.eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                return o;
            }

            float ridge (float n) { return 1.0 - abs(n * 2.0 - 1.0); }

            // Bright cells between thin dark lanes; gone once a cell is under a few pixels.
            float cells (float3 p, float pixel, out float seen)
            {
                seen = saturate(1.6 - pixel * 3.0);
                float4 a = noise4(p), b = noise4(swivel(p) * 1.9 + 31.0);
                return smoothstep(0.02, 0.36, abs(a.x + b.x * 0.55 - 0.775)) * (0.75 + 0.5 * b.y);
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.dir), v = normalize(i.eye - n);
                float mu = saturate(dot(n, v)), t = fmod(_Time.y, 6283.0);
                float3 px = fwidth(n);
                float pixel = max(px.x, max(px.y, px.z));

                float3 drift = float3(0.0, 0.0, t * 0.012);
                float4 big = fbm4(n * 3.0 + drift, 4);
                float3 w = (fbm4(n * 9.0 - drift * 2.0, 3).xyz - 0.5);
                float s1, s2, s3, s4;
                float g1 = cells(n * 24.0 + w * 2.6 + t * 0.020, pixel * 24.0, s1);
                float g2 = cells(n * 78.0 + w * 6.0 + t * 0.055, pixel * 78.0, s2);
                float g3 = cells(n * 240.0 + w * 14.0 + t * 0.13, pixel * 240.0, s3);

                float g4 = cells(n * 900.0 + w * 30.0 + t * 0.30, pixel * 900.0, s4);

                float hot = 0.60 + 0.34 * (big.x - 0.5) * 2.0;
                hot *= lerp(1.0, 0.72 + 0.46 * g1, s1 * 0.85);
                hot *= lerp(1.0, 0.72 + 0.42 * g2, s2 * 0.75);
                hot *= lerp(1.0, 0.74 + 0.38 * g3, s3 * 0.8);
                hot *= lerp(1.0, 0.76 + 0.36 * g4, s4 * 0.8);

                // Threads: cool gas held up by the field, dark against the face.
                float thread = smoothstep(0.90, 0.985, ridge(fbm4(n * 5.5 + w * 1.2 + 71.0 + drift, 4).y)) * smoothstep(0.5, 0.62, big.z);
                hot *= 1.0 - 0.42 * thread;

                // Spots, in belts either side of the middle: black heart, combed edge.
                float belt = smoothstep(0.06, 0.16, abs(n.y)) * smoothstep(0.62, 0.42, abs(n.y));
                float blot = noise4(n * 6.5 + w * 0.9 + 13.0).z * 0.8 + noise4(n * 19.0 + w * 2.0 + 5.0).z * 0.2;
                float edge = smoothstep(0.735, 0.80, blot) * belt, heart = smoothstep(0.79, 0.845, blot) * belt;
                float comb = lerp(0.62, 0.42 + 0.5 * g2, s2);
                hot *= lerp(1.0, comb, edge) * lerp(1.0, 0.22, heart);
                // The torn bright net round them.
                float net = pow(ridge(noise4(n * 34.0 + w * 5.0 + t * 0.03).w), 6.0) * smoothstep(0.60, 0.74, blot) * belt * (1.0 - edge);
                hot += net * 0.42;

                hot *= lerp(0.46, 1.0, pow(mu, 0.55));
                hot = saturate(hot * 1.22);
                float3 col = lerp(float3(0.20, 0.025, 0.004), float3(0.93, 0.27, 0.03), smoothstep(0.0, 0.40, hot));
                col = lerp(col, float3(1.0, 0.63, 0.17), smoothstep(0.34, 0.68, hot));
                col = lerp(col, float3(1.0, 0.95, 0.74), smoothstep(0.66, 1.0, hot));
                col += float3(0.95, 0.24, 0.06) * pow(1.0 - mu, 7.0) * 0.55; // the thin red skin, seen edge-on

                float3 glare = lerp(float3(1.0, 0.72, 0.30), float3(1.0, 0.97, 0.88), pow(mu, 0.45));
                col = lerp(lerp(col, glare, 0.985), col, _Near); // spots are for those who come close
                return float4(col + dither(i.pos.xy), 1.0);
            }
            ENDCG
        }
    }
}
