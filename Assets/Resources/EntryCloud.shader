// Flying through cloud: noise layers that grow outward from the point you are
// heading for, thickening in patches instead of fading in like a curtain.
// EntryView draws one sheet behind the ship and a thin one in front of it.
// Lives in Resources so builds include it.
Shader "StarshipCraft/EntryCloud"
{
    Properties
    {
        _Noise ("Noise", 2D) = "gray" {}
        _Color ("Cloud", Color) = (1,1,1,1)
        _Veil ("Cover", Range(0,1)) = 0
        _Flow ("Distance flown", Float) = 0
        _Aim ("Heading on screen (xy), ship on screen (zw)", Vector) = (0.5,0.5,0.5,0.5)
        _Aspect ("Aspect", Float) = 1.78
        _Front ("In front of the ship", Float) = 0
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
            float4 _Color, _Aim;
            float _Veil, _Flow, _Aspect, _Front;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 wide = float2(_Aspect, 1.0);
                float2 p = (i.uv - _Aim.xy) * wide;
                float n = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float at = _Flow + k * 0.25, t = frac(at);
                    float w = sin(t * 3.14159);
                    // A fresh patch of noise each time a layer comes round again.
                    float2 patch = frac(floor(at) * float2(0.37, 0.61) + k * float2(0.23, 0.47));
                    n += tex2D(_Noise, p * exp2(-3.2 * t) * 1.5 + patch).r * w * w;
                }
                n *= 0.5; // the four weights always sum to 2
                float body = smoothstep(0.3, 0.7, n);
                float3 col = _Color.rgb * lerp(0.6, 1.12, body);

                float edge = lerp(0.95, -0.4, _Veil);
                float a = smoothstep(edge, edge + 0.38, n);
                // The near sheet only whips past the edges: never over the ship.
                float off = length((i.uv - _Aim.zw) * wide);
                float near = smoothstep(0.42, 0.78, n) * smoothstep(0.28, 0.85, off) * _Veil * 0.75;
                return fixed4(col, lerp(a, near, _Front));
            }
            ENDCG
        }
    }
}
