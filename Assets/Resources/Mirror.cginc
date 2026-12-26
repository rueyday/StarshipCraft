// Polished things: what Mirror (solid) and Glass (seen through) share.
// The scene's one reflection is a soft blue murmur, tuned for painted hulls;
// chrome and gold need a room with something in it. FX.Room draws it.
sampler2D _MainTex, _BumpMap, _EmissionMap;
samplerCUBE _Room;
fixed4 _Color, _EmissionColor;
half _Metallic, _GlossMapScale;

struct Input
{
    float2 uv_MainTex;
    float3 viewDir;
    float3 worldRefl;
    INTERNAL_DATA
};

void Polish (Input IN, fixed4 c, half gloss, inout SurfaceOutputStandard o)
{
    o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
    half3 room = texCUBElod(_Room, float4(WorldReflectionVector(IN, o.Normal), (1 - gloss) * 6)).rgb;
    half3 square = lerp(0.04, c.rgb, _Metallic);
    half edge = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), 5);
    half3 shine = square + saturate(gloss - square) * edge;
    half lit = saturate(0.4 + dot(UNITY_LIGHTMODEL_AMBIENT.rgb, 0.45)); // darker where it is dark
    o.Albedo = c.rgb * (1 - 0.5 * _Metallic);
    o.Metallic = _Metallic;
    o.Smoothness = gloss;
    o.Emission = room * shine * lit + _EmissionColor.rgb * tex2D(_EmissionMap, IN.uv_MainTex).rgb;
}
