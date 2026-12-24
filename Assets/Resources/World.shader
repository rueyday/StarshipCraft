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
        half _Glow, _Glossiness, _Metallic;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
        };

        void vert (inout appdata_full v)
        {
            float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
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
            fixed3 tex = grain * lerp(1.0, fine * 1.25, 0.6) * 1.35;
            o.Albedo = _Color.rgb * IN.color.rgb * tex;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Emission = IN.color.rgb * (1.0 - IN.color.a) * _Glow + _Emission.rgb * grain;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
