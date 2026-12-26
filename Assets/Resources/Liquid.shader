// What fills the low ground on a wet world: water that ripples and drifts, or
// lava that crawls under its crust. Ice stays on the World shader; it is still.
//   - every sample is a whole number of repeats per texture tile, so the sheet
//     can snap along under the camera one tile at a time and nobody sees it
//   - ripples flatten with distance: far water is a calm mirror, not glitter
//   - sinks with the horizon exactly as World.shader does
Shader "StarshipCraft/Liquid"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Emission ("Emission", Color) = (0,0,0,0)
        _MainTex ("Grain", 2D) = "gray" {}
        _Waves ("Slope in RG, height in B", 2D) = "gray" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.9
        _Lava ("Lava", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard vertex:vert
        #pragma target 3.0

        #define BEND_START 800.0
        #define BEND_CURVE 0.000025

        sampler2D _MainTex, _Waves;
        fixed4 _Color, _Emission;
        half _Glossiness, _Lava;

        struct Input { float2 uv_MainTex; float away; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.away = distance(w, _WorldSpaceCameraPos.xyz);
            float d = max(0.0, distance(w.xz, _WorldSpaceCameraPos.xz) - BEND_START);
            w.y -= d * d * BEND_CURVE;
            v.vertex = mul(unity_WorldToObject, float4(w, 1.0));
        }

        // Drift wraps every whole tile, so the clock never costs precision. The
        // turn is whole numbers too: each layer lies at its own angle and still
        // tiles, so no two of them line up into a grid.
        float3 swell(float2 uv, float2 turn, float2 drift)
        {
            float2 p = float2(uv.x * turn.x - uv.y * turn.y, uv.x * turn.y + uv.y * turn.x);
            float3 s = tex2D(_Waves, p + frac(_Time.y * drift)).rgb * 2.0 - 1.0;
            s.xy = float2(s.x * turn.x + s.y * turn.y, s.y * turn.x - s.x * turn.y) / length(turn);
            return s;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.uv_MainTex;
            half near = saturate(1.0 - IN.away / 160.0), mid = saturate(1.0 - IN.away / 1400.0);
            // Broad swell, chop across it, and ripples you only see close to.
            float3 a = swell(uv, float2(7.0, 3.0), float2(0.021, 0.013));
            float3 a2 = swell(uv, float2(4.0, -5.0), float2(-0.012, 0.017));
            float3 b = swell(uv, float2(23.0, -17.0), float2(-0.045, 0.062));
            float3 c = swell(uv, float2(97.0, 61.0), float2(0.17, -0.12));
            // Gusts: wide patches of rougher and smoother water.
            half gust = 0.55 + 0.9 * saturate(swell(uv, float2(1.0, 1.0), float2(0.003, 0.002)).z * 0.5 + 0.5);
            a = (a * 0.6 + a2 * 0.6) * gust;
            half lift = (a.z * 0.6 + b.z * 0.4 * mid) * (0.35 + 0.65 * mid);

            // Lava: the crust slides, and the slide itself wavers.
            float2 creep = uv * 4.0 + frac(_Time.y * float2(0.0035, 0.0021)) + a.xy * 0.012;
            fixed3 crust = tex2D(_MainTex, creep).rgb * lerp(1.0, tex2D(_MainTex, creep * 7.0).rgb * 1.25, 0.6) * 1.35;
            half beat = 0.75 + 0.5 * saturate(0.5 + lift);

            fixed3 water = _Color.rgb * (0.85 + 0.45 * lift);
            // White where two crests meet.
            half foam = smoothstep(0.62, 0.95, a.z * 0.55 + b.z * 0.6 + c.z * 0.18 * near) * mid;
            water = lerp(water, half3(0.75, 0.85, 0.88), foam * 0.55);

            o.Albedo = lerp(water, _Color.rgb * crust, _Lava);
            o.Emission = _Emission.rgb * lerp(0.35 + 0.9 * saturate(0.35 + lift), crust * beat, _Lava);
            half2 slope = a.xy * 0.16 * saturate(1.0 - IN.away / 5000.0) + b.xy * 0.2 * mid + c.xy * 0.16 * near;
            slope *= 1.0 - _Lava * 0.8;
            o.Normal = normalize(half3(-slope, 1.0));
            o.Metallic = 0.05;
            o.Smoothness = _Glossiness * (0.86 + 0.14 * near) * (1.0 - foam * 0.6);
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
