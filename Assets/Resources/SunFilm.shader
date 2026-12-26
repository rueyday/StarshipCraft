// Round a ship in the sun's heat: a sun shield's gold film, bowed toward the
// light and rippling, or with no shield (or not enough) a coat of fire.
Shader "StarshipCraft/SunFilm"
{
    Properties
    {
        _Noise3 ("Noise", 3D) = "" {}
        _Hold ("Shield film", Range(0,1)) = 0
        _Burn ("Fire", Range(0,1)) = 0
        _Sun ("Toward the sun, world", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"

            float _Hold, _Burn;
            float4 _Sun;

            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; };
            v2f vert (appdata_base i)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.n = mul((float3x3)unity_ObjectToWorld, i.vertex.xyz);
                o.v = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, i.vertex).xyz;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(i.v);
                float t = fmod(_Time.y, 6283.0), rim = pow(1.0 - saturate(dot(n, v)), 2.6), face = dot(n, _Sun.xyz);
                float ring = 0.5 + 0.5 * sin(acos(clamp(face, -1.0, 1.0)) * 34.0 - t * 5.0);
                float wave = noise4(n * 5.0 + t * 0.5).x;
                float3 gold = float3(1.0, 0.74, 0.32) * (rim * (0.35 + 0.65 * saturate(face + 0.45)) + saturate(face) * saturate(face) * (0.05 + 0.11 * ring * wave)) * _Hold;
                // Fire streams off away from the sun.
                float lick = fbm4(n * 3.6 + _Sun.xyz * t * 1.9, 3).x;
                float3 fire = lerp(float3(1.0, 0.24, 0.03), float3(1.0, 0.74, 0.34), saturate(lick * 1.8 - 0.5)) * smoothstep(0.62 - 0.36 * _Burn, 0.80, lick) * (0.30 + 0.70 * rim) * _Burn;
                return float4(gold + fire, 1.0);
            }
            ENDCG
        }
    }
}
