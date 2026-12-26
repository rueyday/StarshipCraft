// The deep sky as painted by SkyBake: the Milky Way on a dome, or one thing from
// the sheet on a quad. Light only: it adds to the black behind it.
Shader "StarshipCraft/Sky"
{
    Properties
    {
        _MainTex ("Painted sky (square roots)", 2D) = "black" {}
        _Dome ("On the dome", Float) = 0
        _Gain ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"

            sampler2D _MainTex;
            float _Dome, _Gain;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; float3 uv : TEXCOORD1; };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                o.uv = float3(v.texcoord.xy, v.color.a); // alpha: how bright this one is
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 c;
                if (_Dome > 0.5)
                {
                    float3 d = normalize(i.dir);
                    float2 uv = float2(atan2(d.z, d.x) / 6.2831853 + 0.5, atan(d.y * 2.0) / 2.2142974 + 0.5);
                    c = tex2Dlod(_MainTex, float4(uv, 0.0, 0.0)).rgb;
                    c = c * c * _Gain;
                }
                else
                {
                    c = tex2D(_MainTex, i.uv.xy).rgb;
                    c = c * c * _Gain * i.uv.z;
                }
                return float4(c + dither(i.pos.xy), 1.0);
            }
            ENDCG
        }
    }
}
