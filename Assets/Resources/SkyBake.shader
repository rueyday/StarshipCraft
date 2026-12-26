// Paints the deep sky once, at the start, into the two pictures Sky.shader shows:
// the Milky Way all the way round, and a sheet of single things (galaxies,
// nebulae, a globular cluster). The card does it, a strip a frame (NightSky.cs).
// Stored as square roots, so 8 bits still hold the faint end.
Shader "StarshipCraft/SkyBake"
{
    Properties
    {
        _Noise3 ("Noise", 3D) = "" {}
        _Piece ("0 the band, then the sheet's cells", Float) = 0
    }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"

            float _Piece;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

            float ridge (float n) { return 1.0 - abs(n * 2.0 - 1.0); }
            float bell (float x) { return exp(-x * x); }

            // ── The river: our own galaxy from the inside, heart at +X ──
            float3 band (float2 uv)
            {
                float lon = (uv.x - 0.5) * 6.2831853, y = tan((uv.y - 0.5) * 2.2142974) * 0.5; // Sky.shader undoes this
                float c = sqrt(saturate(1.0 - y * y));
                float3 d = float3(cos(lon) * c, y, sin(lon) * c);

                float3 warp = fbm4(d * 3.1 + 5.0, 3).xyz - 0.5;
                float3 q = d + warp * 0.10;
                float b = asin(clamp(d.y + warp.y * 0.055, -1.0, 1.0)), l = lon;
                float heart = bell(l / 1.05), near = 0.5 + 0.5 * cos(l);
                float wide = 0.075 + 0.055 * heart;

                float4 slow = fbm4(q * 5.0 + 11.0, 5), fast = fbm4(q * 17.0 + 3.0, 5);
                float disc = 0.62 * bell(b / wide) + 0.38 * exp(-abs(b) / (wide * 1.7));
                float clouds = smoothstep(0.30, 0.72, slow.x) * (0.55 + 0.9 * smoothstep(0.35, 0.7, fast.x));
                float bulge = exp(-1.9 * sqrt(l * l / 0.105 + b * b / 0.034 + 0.02));
                float light = disc * (0.15 + 0.15 * near + 0.26 * heart) * (0.28 + 1.55 * clouds) + bulge * 0.95 * (0.72 + 0.5 * fast.y);

                float warm = saturate(heart * 0.75 + bulge * 1.3 + (slow.y - 0.5) * 0.7);
                float3 col = lerp(float3(0.62, 0.72, 1.0), float3(1.0, 0.80, 0.56), warm) * light;

                // Dust: a torn lane down the middle, split into the Great Rift on
                // one side of the heart, with feathers standing out of the plane.
                float lane = b - 0.018 * sin(l * 2.0 + 0.6) - (slow.z - 0.5) * 0.07;
                float torn = ridge(fbm4(q * 7.0 + warp * 2.2 + 29.0, 5).x), wisp = ridge(fbm4(q * 19.0 + warp * 5.0 + 41.0, 5).y);
                float tau = 2.3 * bell(lane / (0.020 + 0.022 * heart)) * smoothstep(0.42, 0.86, torn * 0.7 + fast.z * 0.45);
                float rift = lane - 0.05 * smoothstep(-0.1, 1.1, l) * smoothstep(2.3, 1.2, l);
                tau += 2.6 * bell(rift / 0.028) * smoothstep(0.45, 0.8, slow.w * 0.6 + torn * 0.45) * smoothstep(-0.3, 0.5, l);
                tau += 1.7 * bell(b / 0.13) * smoothstep(0.80, 0.98, torn) * smoothstep(0.45, 0.62, slow.x + 0.08 * heart);
                tau += 1.2 * bell(b / 0.10) * smoothstep(0.84, 1.0, wisp) * smoothstep(0.42, 0.6, fast.w);
                col *= exp(-tau * float3(0.72, 1.0, 1.42));

                // Glowing hydrogen, only where the young stars are.
                float knot = smoothstep(0.70, 0.84, noise4(q * 15.0 + 7.0).x) * bell(lane / 0.055) * (0.35 + 0.65 * near);
                col += float3(0.62, 0.13, 0.22) * knot * (0.25 + 0.9 * fast.y) * 0.42 * exp(-tau * 0.5);
                // Stars too many and too faint to count.
                col *= 0.86 + 0.28 * noise4(d * 310.0).x + 1.3 * smoothstep(0.86, 1.0, noise4(d * 335.0 + 9.0).y);
                col += float3(0.5, 0.6, 0.9) * 0.010 * smoothstep(0.45, 0.8, slow.y); // cirrus, off the plane
                return col;
            }

            // ── Things on the sheet. p runs -1 to 1 across a cell ──

            float3 spiral (float2 p, float tilt, float wind, float seed, float arms)
            {
                float2 q = float2(p.x, p.y / tilt);
                float r = length(q), a = atan2(q.y, q.x);
                float3 n3 = float3(q * 3.2, seed);
                float4 n = fbm4(n3, 5), fine = fbm4(n3 * 3.7 + 8.0, 4);
                float turn = a * arms - wind * log(r + 0.045) + (n.x - 0.5) * 1.9;
                float arm = pow(0.5 + 0.5 * cos(turn), 2.2), inner = pow(0.5 + 0.5 * cos(turn + 0.85), 7.0);
                float disc = exp(-r * 3.3) * smoothstep(1.0, 0.72, r);
                float3 col = lerp(float3(1.0, 0.83, 0.62), float3(0.56, 0.71, 1.0), smoothstep(0.05, 0.42, r)) * disc * (0.20 + 1.45 * arm * (0.35 + 1.2 * fine.x));
                col *= exp(-1.7 * inner * smoothstep(0.34, 0.62, n.y) * smoothstep(0.03, 0.12, r) * float3(0.7, 1.0, 1.35));
                float knots = smoothstep(0.66, 0.80, fine.y) * arm * disc;
                col += float3(0.95, 0.32, 0.45) * knots * 0.8 + float3(0.55, 0.72, 1.0) * smoothstep(0.68, 0.82, fine.z) * arm * disc * 0.9;
                float core = length(p * float2(1.0, 1.0 / lerp(tilt, 1.0, 0.45)));
                return col + float3(1.0, 0.86, 0.64) * (0.62 * exp(-core * 13.0) + 0.55 * exp(-core * core * 900.0));
            }

            float3 edgeOn (float2 p) // p.y to half a unit
            {
                p.y += 0.022 * p.x * p.x * p.x; // a slight warp
                float4 n = fbm4(float3(p * float2(9.0, 26.0), 3.0), 5);
                float x = abs(p.x), out1 = smoothstep(0.98, 0.7, x);
                float thin = exp(-abs(p.y) / (0.030 + 0.010 * x)) * exp(-x * 2.7) * out1;
                float bulge = exp(-5.2 * sqrt(p.x * p.x / 0.09 + p.y * p.y / 0.030));
                float3 col = lerp(float3(1.0, 0.82, 0.6), float3(0.72, 0.78, 0.98), smoothstep(0.1, 0.6, x)) * thin * (0.6 + 0.7 * n.x) + float3(1.0, 0.84, 0.6) * bulge * 0.95;
                float lane = p.y + 0.004 + (n.y - 0.5) * 0.022;
                float tau = 3.2 * bell(lane / 0.0125) * smoothstep(0.92, 0.55, x) * (0.55 + 0.9 * n.z);
                tau += 1.3 * bell(p.y / 0.045) * smoothstep(0.60, 0.80, n.w) * smoothstep(0.9, 0.4, x);
                return col * exp(-tau * float3(0.75, 1.0, 1.4)) + float3(0.9, 0.85, 0.75) * 0.05 * exp(-3.5 * length(p * float2(1.0, 2.2)));
            }

            float3 elliptical (float2 p)
            {
                float r = length(float2(p.x * 0.8 + p.y * 0.25, p.y * 1.05 - p.x * 0.2));
                return float3(1.0, 0.86, 0.66) * exp(-5.4 * pow(r + 0.002, 0.62)) * 1.6 * smoothstep(1.0, 0.5, r);
            }

            float tail (float2 p, float2 c, float r, float from, float to, float wide)
            {
                float2 q = p - c;
                float t = (frac((atan2(q.y, q.x) - from) / 6.2831853) * 6.2831853) / (to - from);
                return t < 1.0 ? bell((length(q) - r) / (wide * (0.6 + 1.3 * t))) * pow(1.0 - t, 1.3) * smoothstep(0.0, 0.08, t) : 0.0;
            }

            float3 pair (float2 p) // two galaxies pulling each other's arms out
            {
                float4 n = fbm4(float3(p * 5.0, 12.0), 5);
                float2 w = p + (n.xy - 0.5) * 0.09;
                float2 a = w - float2(-0.24, 0.10), b = w - float2(0.27, -0.17);
                float ca = cos(0.6), sa = sin(0.6);
                float3 col = spiral(float2(a.x * ca - a.y * sa, a.x * sa + a.y * ca) * 2.1, 0.62, 3.3, 21.0, 2.0) * 0.95;
                col += spiral(float2(b.x * sa - b.y * ca, b.x * ca + b.y * sa) * 3.1, 0.75, -2.8, 33.0, 2.0) * 0.85;
                float t1 = tail(w, float2(0.02, 0.28), 0.36, 1.5, 4.0, 0.05), t2 = tail(w, float2(-0.02, -0.30), 0.40, 5.6, 8.6, 0.045);
                float2 along = float2(0.51, -0.27);
                float s = saturate(dot(w - float2(-0.24, 0.10), along) / dot(along, along));
                float bridge = bell(length(w - float2(-0.24, 0.10) - along * s) / 0.05) * 0.20;
                col += lerp(float3(0.62, 0.74, 1.0), float3(1.0, 0.82, 0.66), n.z) * ((t1 + t2) * 0.24 + bridge) * (0.35 + 1.2 * n.w);
                return col * smoothstep(1.0, 0.8, length(p));
            }

            float3 globular (float2 p)
            {
                float r = length(p);
                float3 col = float3(1.0, 0.88, 0.7) * (0.42 * exp(-r * 6.0) + 0.25 * exp(-r * r * 60.0)) * smoothstep(1.0, 0.6, r);
                for (int k = 0; k < 3; k++)
                {
                    float grid = 26.0 + k * 13.0;
                    float2 g = p * grid, id = floor(g);
                    for (int y = -1; y <= 1; y++)
                        for (int x = -1; x <= 1; x++)
                        {
                            float2 c = id + float2(x, y);
                            float h = hash1(c + k * 57.0), h2 = hash1(c * 1.7 + 91.0 + k);
                            float2 at = c + 0.5 + (float2(h2, hash1(c + 13.0 + k)) - 0.5) * 0.8;
                            float there = step(h, 1.25 * exp(-length(at / grid) * 3.6));
                            float2 off = (g - at) / grid * 128.0; // in texels
                            col += lerp(float3(1.0, 0.72, 0.5), float3(0.78, 0.87, 1.0), h2) * there * exp(-dot(off, off) * 0.9) * (0.25 + 0.75 * h2 * h2) * smoothstep(1.0, 0.75, r);
                        }
                }
                return col;
            }

            float point_ (float2 p, float2 at, float size) { float2 q = (p - at) / size; return exp(-dot(q, q)) + 0.10 / (1.0 + dot(q, q) * 0.35); }

            // Rose hydrogen round a cavity lit teal by the stars that blew it.
            float3 rosette (float2 p)
            {
                float3 q = swivel(float3(p * 2.3, 4.0));
                float4 w = fbm4(q, 4);
                float4 n = fbm4(q * 1.6 + (w.xyz - 0.5) * 1.1, 6), f = fbm4(q * 5.2 + (w.yzx - 0.5) * 3.0, 5);
                float r = length(p + (w.xy - 0.5) * 0.55);
                float gas = smoothstep(1.0, 0.30, r) * smoothstep(0.26, 0.80, n.x) * (0.45 + 1.1 * f.x);
                float shell = bell((r - 0.42) / 0.24);
                float3 col = float3(0.80, 0.26, 0.27) * gas * (0.30 + 0.9 * shell) + float3(0.26, 0.55, 0.60) * gas * bell(r / 0.36) * 0.85;
                col += float3(1.0, 0.62, 0.42) * pow(ridge(f.y), 5.0) * shell * gas * 0.75;
                float dark = smoothstep(0.74, 0.96, ridge(fbm4(q * 2.3 + (w.zxy - 0.5) * 2.2 + 31.0, 5).x)) * smoothstep(0.9, 0.3, r);
                col *= exp(-1.4 * dark * float3(0.8, 1.0, 1.25));
                col += float3(0.75, 0.88, 1.0) * (point_(p, float2(0.03, 0.05), 0.012) + 0.7 * point_(p, float2(-0.09, -0.03), 0.010) + 0.6 * point_(p, float2(0.07, -0.10), 0.009));
                return col * 0.95 * smoothstep(1.0, 0.8, length(p));
            }

            // What a star left behind: threads of a shell, still going outward.
            float3 veil (float2 p)
            {
                float4 w = fbm4(float3(p * 2.1, 9.0), 4);
                float2 q = p + (w.xy - 0.5) * 0.34;
                float r = length(q * float2(1.0, 1.12));
                float3 s = float3(q * 3.0, 2.0) + (w.yzw - 0.5) * 1.3;
                float a = pow(ridge(fbm4(s, 5).x), 13.0), b = pow(ridge(fbm4(s * 1.5 + 20.0, 5).y), 11.0), c = pow(ridge(fbm4(s * 2.6 + 50.0, 4).z), 9.0);
                float shell = bell((r - 0.66) / 0.13) + 0.32 * bell(r / 0.6), side = 0.25 + 0.95 * smoothstep(0.35, 0.65, noise4(float3(p * 1.5, 40.0)).x);
                float3 col = (float3(0.82, 0.24, 0.24) * a + float3(0.20, 0.58, 0.62) * b + float3(0.55, 0.50, 0.62) * c * 0.5) * shell * side;
                col += (float3(0.40, 0.10, 0.14) * w.x + float3(0.08, 0.20, 0.26) * w.y) * shell * side * 0.22;
                return col * 1.05 * smoothstep(1.0, 0.86, length(p));
            }

            // Cold dust lit blue by a handful of young stars passing through it.
            float3 sisters (float2 p)
            {
                float2 at[5] = { float2(-0.30, 0.16), float2(0.02, 0.27), float2(0.27, 0.02), float2(-0.08, -0.16), float2(0.36, -0.30) };
                float4 w = fbm4(float3(p * 1.8, 60.0), 4);
                float3 col = 0.0;
                for (int i = 0; i < 5; i++)
                {
                    float2 q = p - at[i];
                    float r = length(q);
                    float comb = ridge(fbm4(float3((q.x + q.y * 0.5) * 11.0, (q.y - q.x * 0.5) * 2.6, i * 7.0) + (w.xyz - 0.5) * 2.4, 4).x);
                    col += float3(0.34, 0.47, 0.80) * exp(-r * 5.2) * (0.25 + 0.95 * comb * comb) * (0.45 + 0.9 * w.w) * 0.55;
                    col += float3(0.80, 0.89, 1.0) * point_(p, at[i], 0.015 - i * 0.0012);
                }
                return col * smoothstep(1.0, 0.7, length(p));
            }

            float4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float3 col;
                if (_Piece < 0.5) col = band(i.uv);
                else if (_Piece < 1.5) col = spiral(p, 0.62, 3.6, 2.0, 2.0) * 1.1;
                else if (_Piece < 2.5) col = pair(p);
                else if (_Piece < 3.5) col = rosette(p);
                else if (_Piece < 4.5) col = edgeOn(float2(p.x, p.y * 0.5));
                else if (_Piece < 5.5) col = elliptical(p);
                else if (_Piece < 6.5) col = globular(p);
                else if (_Piece < 7.5) col = veil(p);
                else col = sisters(p);
                if (_Piece > 0.5) { float2 e = smoothstep(1.0, 0.9, abs(p)); col *= e.x * e.y; } // no cell shows its edge
                return float4(sqrt(saturate(col)), 1.0);
            }
            ENDCG
        }
    }
}
