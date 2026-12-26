// What a colossus is made of: the World shader's bend, tint and glow mask, but
// the weather only half hides it, so a thing this size stands out of the haze
// as a dark shape from kilometres off, long before you can see what it is.
Shader "StarshipCraft/Giant"
{
    Properties
    {
        _MainTex ("Plate", 2D) = "gray" {}
        _Glow ("Vertex glow strength", Float) = 1.7
        _Glossiness ("Smoothness", Range(0,1)) = 0.36
        _Metallic ("Metallic", Range(0,1)) = 0.25
        _Haze ("Share of the fog it takes", Range(0,1)) = 0.42
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert finalcolor:haze addshadow nofog
        #pragma target 3.0

        #define BEND_START 800.0     // as in World.shader
        #define BEND_CURVE 0.000025

        sampler2D _MainTex;
        half _Glow, _Glossiness, _Metallic, _Haze;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 viewDir;
            float3 far; // x: metres from the eye
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.far.x = distance(w, _WorldSpaceCameraPos.xyz);
            float d = max(0.0, distance(w.xz, _WorldSpaceCameraPos.xz) - BEND_START);
            w.y -= d * d * BEND_CURVE;
            v.vertex = mul(unity_WorldToObject, float4(w, 1.0));
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed3 broad = tex2D(_MainTex, IN.uv_MainTex * 0.37).rgb, plate = tex2D(_MainTex, IN.uv_MainTex).rgb, fine = tex2D(_MainTex, IN.uv_MainTex * 5.0).rgb;
            half worn = dot(broad, 0.333);
            o.Albedo = IN.color.rgb * plate * lerp(1.0, fine * 1.3, 0.55) * (0.75 + worn) * 1.25;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness * (0.6 + 0.8 * worn);
            // Lights breathe, and have a middle and an edge instead of one flat colour.
            half deep = saturate(dot(normalize(IN.viewDir), o.Normal));
            o.Emission = IN.color.rgb * (1.0 - IN.color.a) * _Glow * (0.3 + 0.9 * deep * deep) * (0.55 + 0.9 * worn) * (0.88 + 0.12 * sin(_Time.y * 3.0));
            o.Alpha = 1.0;
        }

        // The scene's own exponential fog, over a shorter distance.
        void haze (Input IN, SurfaceOutputStandard o, inout fixed4 c)
        {
            fixed3 into = unity_FogColor.rgb;
            #ifdef UNITY_PASS_FORWARDADD
            into = 0;
            #endif
            c.rgb = lerp(into, c.rgb, saturate(exp2(-unity_FogParams.y * IN.far.x * _Haze)));
        }
        ENDCG
    }
    FallBack "Diffuse"
}
