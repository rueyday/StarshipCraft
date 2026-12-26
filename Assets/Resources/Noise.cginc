// Value noise out of a 64-cell cube of random bytes (NightSky.Noise): one fetch
// gives four of them. Every sky and sun shader includes this.
#ifndef STARSHIP_NOISE
#define STARSHIP_NOISE

sampler3D_float _Noise3;

float4 noise4 (float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return tex3Dlod(_Noise3, float4((i + f + 0.5) / 64.0, 0.0));
}

// Turned between octaves, or the cube's grid shows through.
float3 swivel (float3 p) { return float3(0.8 * p.y + 0.6 * p.z, -0.8 * p.x + 0.36 * p.y - 0.48 * p.z, -0.6 * p.x - 0.48 * p.y + 0.64 * p.z); }

float4 fbm4 (float3 p, int octaves)
{
    float4 sum = 0.0;
    float a = 0.5, all = 0.0;
    for (int i = 0; i < octaves; i++)
    {
        sum += noise4(p) * a;
        all += a;
        a *= 0.5;
        p = swivel(p) * 2.03 + 17.3;
    }
    return sum / all;
}

float hash1 (float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }

// One grey step either way: 8 bits can't draw a slow fade in the dark without it.
float dither (float2 pixel) { return (hash1(floor(pixel)) - 0.5) / 255.0; }

#endif
