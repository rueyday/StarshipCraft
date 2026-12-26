// Prominences: bundles of glowing threads arching from one foot to the other.
// A thread far away is kept a pixel wide and dimmed instead, so it can't crawl.
Shader "StarshipCraft/SunLoop"
{
    Properties { _Noise3 ("Noise", 3D) = "" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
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

            // vertex: the middle of the thread; normal: out from it; uv: along, which; uv2.x: how thick
            struct thread { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float3 uv : TEXCOORD2; };

            v2f vert (thread i)
            {
                v2f o;
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                float away = distance(eye, i.vertex.xyz);
                float least = away * 1.1 / (_ScreenParams.y * unity_CameraProjection._m11), thick = max(i.uv2.x, least);
                o.pos = UnityObjectToClipPos(float4(i.vertex.xyz + i.normal * thick, 1.0));
                o.n = i.normal;
                o.v = eye - i.vertex.xyz;
                o.uv = float3(i.uv, i.uv2.x / thick);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = fmod(_Time.y, 6283.0), soft = pow(saturate(dot(normalize(i.n), normalize(i.v))), 1.8);
                float id = i.uv.y * 23.0, high = sin(i.uv.x * 3.14159);
                float flow = fbm4(float3(i.uv.x * 7.0 - t * 0.10 * (frac(id * 0.37) - 0.25), id, t * 0.03), 3).x;
                float lit = soft * (0.25 + 1.5 * smoothstep(0.34, 0.68, flow)) * lerp(1.25, 0.6, high) * smoothstep(0.0, 0.03, min(i.uv.x, 1.0 - i.uv.x));
                float3 col = lerp(float3(0.95, 0.20, 0.03), float3(1.0, 0.66, 0.28), saturate(flow * 1.7 - 0.45));
                return float4(col * lit * i.uv.z * 0.42, 1.0);
            }
            ENDCG
        }
    }
}
