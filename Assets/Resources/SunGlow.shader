// The light round the sun, on the inside of a big shell in the sun's own units:
// each pixel asks how close its line of sight passes. Streamers and the licking
// limb come from noise on the direction, so there is no seam and no billboard to
// give itself away when you fly in among it.
Shader "StarshipCraft/SunGlow"
{
    Properties
    {
        _Noise3 ("Noise", 3D) = "" {}
        _Near ("How close the eye is", Range(0,1)) = 0
        _Reach ("Radius of the shell", Float) = 6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"

            float _Near, _Reach;

            struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 eye : TEXCOORD1; };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // The far side of the shell can lie past the far plane: hold it there, or a hole opens.
                #if UNITY_REVERSED_Z
                o.pos.z = max(o.pos.z, 1e-6 * o.pos.w);
                #else
                o.pos.z = min(o.pos.z, 0.999999 * o.pos.w);
                #endif
                float size = _Reach * 1.02; // of the shell, in suns (Sun.Create)
                o.at = v.vertex.xyz * size;
                o.eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz * size;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 o = i.eye, d = normalize(i.at - o);
                float along = -dot(o, d), here = length(o);
                float3 c = o + d * max(along, 0.0);
                float b = length(c), t = fmod(_Time.y, 6283.0);
                float3 dir = c / b;
                float behind = along < 0.0 ? 1.0 / (1.0 - 2.5 * along / here) : 1.0; // looking away, out through what is left
                float r = max(b, 1.0);

                float broad = fbm4(dir * 2.6 + float3(0.0, 0.0, t * 0.006), 3).x, fine = fbm4(dir * 9.0 + broad * 2.0 - t * 0.010, 3).y;
                float rays = 0.35 + 1.5 * smoothstep(0.32, 0.72, broad) * (0.55 + 0.9 * fine);

                float skin = exp(-(r - 1.0) * 26.0);
                float inner = exp(-(r - 1.0) * 6.5);
                float corona = pow(r, -4.2) * rays;
                float glare = pow(r, -2.1) * pow(saturate((_Reach - r) / (_Reach - 1.0)), 1.6);

                float far = 1.0 - _Near;
                float3 col = float3(1.0, 0.86, 0.62) * inner * lerp(0.42, 0.75, far)
                           + float3(1.0, 0.74, 0.47) * corona * lerp(0.20, 0.48, far)
                           + float3(1.0, 0.70, 0.42) * glare * lerp(0.07, 0.26, far);

                // Tongues at the limb, always climbing.
                float up = (r - 1.0) * 30.0;
                float lick = fbm4(dir * 26.0 + dir * (up * 0.5 - t * 0.16), 4).x;
                float tongue = saturate(1.0 - up * (0.5 + 1.8 * (1.0 - smoothstep(0.38, 0.72, lick))));
                col += float3(1.0, 0.36, 0.09) * (tongue * tongue * 0.9 + skin * 0.35) * (1.0 - 0.5 * far);
                return float4(col * behind + dither(i.pos.xy), 1.0);
            }
            ENDCG
        }
    }
}
