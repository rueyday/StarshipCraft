// Planet surfaces: ground, liquid sheet, props and towns all draw with this.
// Three things the Standard shader can't do for us:
//   - the horizon CURVES: geometry far from the camera sinks, so a flat looping
//     map reads as the skin of a planet and never shows an edge
//   - vertex colour tints, and vertex ALPHA is a glow mask (1 = none, 0 = full),
//     so lit windows, lava cracks and bare rock share one material
//   - the texture is sampled at two scales, so it holds up at 5 m and at 5 km
// Lives in Resources so builds include it. Nothing within BEND_START of the
// camera moves, so what you can touch is exactly where physics says it is.
Shader "StarshipCraft/World"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Grain", 2D) = "gray" {}
        _Emission ("Emission", Color) = (0,0,0,0)
        _Glow ("Vertex glow strength", Float) = 1.6
        _Glossiness ("Smoothness", Range(0,1)) = 0.25
        _Metallic ("Metallic", Range(0,1)) = 0.05
        _Cloth ("Dullness where the second UV says cloth", Range(0,1)) = 0
        _Strata ("Rock layers on cliffs", Range(0,1)) = 0
        _Wash ("Waves running up the shore", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma target 3.0

        #define BEND_START 800.0
        #define BEND_CURVE 0.000025 // 1 / (2 * 20 km)

        sampler2D _MainTex;
        fixed4 _Color, _Emission;
        half _Glow, _Glossiness, _Metallic, _Strata, _Cloth, _Wash;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 worldNormal;
            float3 high; // x: metres up, before the horizon bends it; y: metres from the eye
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.high.x = v.vertex.y;
            o.high.z = _Cloth > 0.0 ? v.texcoord1.x : 0.0; // only people have a second UV; elsewhere it is junk
            float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.high.y = distance(w, _WorldSpaceCameraPos.xyz);
            float d = max(0.0, distance(w.xz, _WorldSpaceCameraPos.xz) - BEND_START);
            w.y -= d * d * BEND_CURVE;
            v.vertex = mul(unity_WorldToObject, float4(w, 1.0));
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // 7 is a whole number on purpose: the sheet still tiles when the
            // liquid plane snaps along by one repeat.
            fixed3 grain = tex2D(_MainTex, IN.uv_MainTex).rgb;
            fixed3 fine = tex2D(_MainTex, IN.uv_MainTex * 7.0).rgb;
            // Underfoot a repeat of 220 m is a blur: two more octaves fade in as
            // you come down to walking height, and the broad cracks step back.
            half dirtOn = step(0.1, _Strata); // ground, not buildings
            half close = dirtOn * saturate(1.15 - IN.high.y / 90.0), mid = dirtOn * saturate(1.1 - IN.high.y / 600.0);
            fixed3 dirt = tex2D(_MainTex, IN.uv_MainTex * 31.0).rgb, grit = tex2D(_MainTex, IN.uv_MainTex * 127.0).rgb;
            fixed3 tex = lerp(grain, dot(grain, 0.333).xxx * 0.35 + 0.42, dirtOn * 0.45) * lerp(1.0, fine * 1.25, 0.6) * 1.35;
            tex *= lerp(1.0, 0.55 + dirt * 0.75, mid * 0.8) * lerp(1.0, 0.5 + grit * 0.85, close * 0.8);
            // Cliffs show their layers: broad beds with thin dark seams between.
            half cliff = smoothstep(0.12, 0.45, 1.0 - abs(IN.worldNormal.y)) * _Strata;
            float bed = IN.high.x * 0.085 + grain.r * 0.9;
            half layer = 0.82 + 0.36 * smoothstep(0.25, 0.75, abs(frac(bed) * 2.0 - 1.0));
            layer *= 1.0 - 0.35 * smoothstep(0.86, 0.97, frac(bed * 2.7));
            tex *= lerp(1.0, layer, cliff);
            o.Albedo = _Color.rgb * IN.color.rgb * tex;
            // Water runs up the beach and slips back, darkening what it wets.
            half reach = 0.55 + 0.4 * sin(_Time.y * 0.9 + grain.r * 9.0 + fine.r * 3.0);
            half shore = _Wash * saturate(1.4 - IN.high.y / 500.0) * saturate(IN.worldNormal.y * 3.0 - 2.0);
            half damp = shore * saturate((reach + 0.1 - IN.high.x) * 5.0);
            o.Albedo *= 1.0 - 0.4 * damp;
            o.Albedo = lerp(o.Albedo, half3(0.75, 0.84, 0.87), shore * 0.7 * fine.r * saturate(1.0 - abs(IN.high.x - reach) * 6.0));
            o.Metallic = _Metallic;
            o.Smoothness = lerp(_Glossiness * (1.0 - _Cloth * IN.high.z), 0.75, damp);
            o.Emission = IN.color.rgb * (1.0 - IN.color.a) * _Glow + _Emission.rgb * grain;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
