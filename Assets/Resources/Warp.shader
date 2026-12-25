// A gate jump, whole: the stars draw out into lines, a tunnel bursts open from
// the point ahead (two colours of light wound like a rope, with rings of force
// running up it), and the far side of the jump opens at its end (_Leaving).
// Drawn by EntryView behind the ship. Lives in Resources so builds include it.
Shader "StarshipCraft/Warp"
{
    Properties
    {
        _Noise ("Noise", 2D) = "gray" {}
        _Deep ("Deep", Color) = (0.05,0.02,0.2,1)
        _Bright ("Bright", Color) = (0.72,0.6,1,1)
        _Veil ("Open", Range(0,1)) = 0
        _Leaving ("Coming out", Float) = 0
        _Flow ("Distance flown", Float) = 0
        _Aim ("Heading on screen (xy)", Vector) = (0.5,0.5,0.5,0.5)
        _Aspect ("Aspect", Float) = 1.78
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Noise;
            float4 _Deep, _Bright, _Aim;
            float _Veil, _Leaving, _Flow, _Aspect;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            float hash (float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            // Light streaks: the circle cut into lanes, a dash running out along each.
            float streaks (float turn, float depth, float lanes, float speed, float seed)
            {
                float lane = turn * lanes, id = floor(lane);
                float r = hash(id + seed), across = abs(frac(lane) - 0.5) * 2.0;
                float along = frac(depth * (0.16 + 0.2 * r) + _Flow * speed * (0.7 + 0.6 * r) + r * 7.0);
                return smoothstep(0.75, 0.0, across) * smoothstep(0.62, 0.97, along) * smoothstep(1.0, 0.97, along)
                     * step(0.45, hash(id * 1.7 + seed + 3.0));
            }

            // Stars drawn out into lines, each from where it hung.
            float stretched (float turn, float r, float lanes, float pull, float seed)
            {
                float lane = turn * lanes, id = floor(lane);
                float from = 0.08 + 1.1 * hash(id + seed);
                float to = from * (1.0 + pull * pull * 5.0) + 0.004;
                float thin = smoothstep(0.012 + 0.01 * pull, 0.0, abs(frac(lane) - 0.5) / lanes * 6.28 * r * 2.0);
                return thin * smoothstep(from - 0.01, from + 0.01, r) * smoothstep(to, lerp(to, from, 0.6), r)
                     * step(0.4, hash(id * 1.3 + seed));
            }

            // Light combed into threads along the tube, wound round it.
            // Whole repeats round the circle and no mip lookup: no seam.
            float threads (float turn, float depth, float count, float wind, float speed)
            {
                float2 at = float2(turn * count + wind * depth, depth * 0.05 - _Flow * speed);
                return tex2Dlod(_Noise, float4(at, 0, 0)).r;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = (i.uv - _Aim.xy) * float2(_Aspect, 1.0);
                float r = max(length(p), 0.0001);
                float depth = 0.55 / r;                 // the wall of a straight tube
                float turn = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float far = smoothstep(0.03, 0.45, r);  // too fine to draw in the distance

                float t1 = threads(turn, depth, 7.0, 0.32, -0.9), t2 = threads(turn, depth, 17.0, 0.55, -1.7);
                float t3 = threads(turn, depth, 4.0, -0.21, -0.5);
                float glow = pow(smoothstep(0.35, 0.85, t1), 2.0) * 0.8 + pow(smoothstep(0.45, 0.9, t2), 2.0) * 0.9;
                // Two colours of light, wound round each other like a rope.
                float rope = 0.5 + 0.5 * sin(turn * 6.2831853 * 3.0 + depth * 1.3 - _Flow * 5.0);
                float3 blue = float3(0.22, 0.62, 1.0), tone = lerp(blue, _Bright.rgb, rope);
                float3 col = _Deep.rgb * (0.5 + t3) + tone * glow * far * (0.55 + 0.6 * rope);

                // Rings of force running up the tube past the ship.
                float ring = frac(log2(depth) * 0.42 + _Flow * 1.15);
                col += tone * (smoothstep(0.86, 0.985, ring) * smoothstep(1.0, 0.985, ring)) * far * 0.75;

                float s = streaks(turn, depth, 90.0, 3.2, 1.0) + streaks(turn, depth, 41.0, 2.1, 9.0) * 0.9;
                col += lerp(tone, float3(1, 1, 1), 0.65) * s * far;
                float core = exp(-r * 11.0) * 1.3 + exp(-r * 3.2) * 0.28;
                col += lerp(blue, float3(1, 1, 1), exp(-r * 16.0)) * core;

                float a;
                if (_Leaving > 0.5)
                {
                    // The far side opens ahead; what is left of the light pulls back into points.
                    float out01 = 1.0 - _Veil, size = out01 * out01 * 3.0 - 0.14;
                    a = smoothstep(size - 0.05, size + 0.12, r);
                    float lip = exp(-abs(r - size) * 14.0) * saturate(size * 6.0 + 0.9) * _Veil;
                    float tail = stretched(turn, r, 150.0, _Veil, 5.0) * smoothstep(0.0, 0.25, _Veil);
                    col = lerp(float3(0.85, 0.93, 1.0), col, a) + float3(0.6, 0.8, 1.0) * lip;
                    a = saturate(max(a, max(tail, lip * 0.9)));
                }
                else
                {
                    // Stars stretch, then the tunnel bursts open out of the point ahead.
                    float pull = saturate(_Veil / 0.5), burst = smoothstep(0.46, 0.68, _Veil);
                    float size = burst * burst * 3.0 - 0.1;
                    float open = smoothstep(size + 0.12, size - 0.04, r);
                    float stars = stretched(turn, r, 150.0, pull, 5.0) + stretched(turn, r, 90.0, pull, 21.0);
                    float lip = exp(-abs(r - size) * 9.0) * step(0.001, burst) * (1.0 - smoothstep(0.75, 1.0, _Veil));
                    float spark = exp(-r * lerp(30.0, 7.0, pull)) * pull * (1.0 - open);
                    col = lerp(lerp(float3(0.8, 0.9, 1.0), tone, 0.25), col, open) + float3(0.7, 0.85, 1.0) * lip;
                    a = saturate(open + (saturate(stars) * smoothstep(0.02, 0.2, pull) + spark) * (1.0 - open) + lip);
                }
                return fixed4(col, a);
            }
            ENDCG
        }
    }
}
