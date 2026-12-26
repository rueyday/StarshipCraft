// Glass, ice and crystal: clear, but the shine on them is not.
Shader "StarshipCraft/Glass"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Colour, gloss or how much of it in alpha", 2D) = "white" {}
        _BumpMap ("Normals", 2D) = "bump" {}
        _EmissionMap ("Where it glows", 2D) = "white" {}
        _EmissionColor ("Glow", Color) = (0,0,0,0)
        _Metallic ("Metal", Range(0,1)) = 1
        _GlossMapScale ("Gloss", Range(0,1)) = 0.9
        _Room ("What it reflects", Cube) = "" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        CGPROGRAM
        #pragma surface surf Standard alpha:premul nolightmap nodynlightmap nodirlightmap nolppv noshadowmask exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "Mirror.cginc"

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            Polish(IN, c, _GlossMapScale, o);
            o.Alpha = c.a;
        }
        ENDCG
    }
}
