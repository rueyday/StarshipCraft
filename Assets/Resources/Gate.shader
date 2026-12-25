// The film inside a jump gate: light wound into a spiral, turning.
// Lives in Resources so builds include it.
Shader "StarshipCraft/Gate"
{
    Properties
    {
        _Noise ("Noise", 2D) = "gray" {}
        _Deep ("Deep", Color) = (0.1,0.03,0.3,1)
        _Bright ("Bright", Color) = (0.7,0.6,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" } // reads its own centre: two gates merged into one mesh lose it
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Noise;
            float4 _Deep, _Bright;

            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = v.vertex.xy; // the disc is one unit in radius
                return o;
            }

            float2 turn (float2 p, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float r = length(i.p), t = fmod(_Time.y, 628.3185);
                float wind = (1.0 - r) * 4.5;
                float n = tex2D(_Noise, turn(i.p, wind + t * 0.5) * 0.42).r * 0.6
                        + tex2D(_Noise, turn(i.p, wind * 1.6 - t * 0.3) * 0.9 + 0.31).r * 0.4;
                float lit = smoothstep(0.42, 0.78, n) * 0.8 + pow(saturate(r), 9.0) * 0.7 + pow(saturate(1.0 - r), 3.0) * 0.55;
                float3 col = lerp(_Deep.rgb, _Bright.rgb, saturate(lit));
                return fixed4(col, 0.62 + 0.36 * saturate(lit));
            }
            ENDCG
        }
    }
}
