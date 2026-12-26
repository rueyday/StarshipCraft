// Chrome, gold, lacquer: anything smooth enough to see the world in.
Shader "StarshipCraft/Mirror"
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
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows nolightmap nodynlightmap nodirlightmap nolppv noshadowmask exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "Mirror.cginc"

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * fixed4(_Color.rgb, 1);
            Polish(IN, c, c.a * _GlossMapScale, o);
        }
        ENDCG
    }
}
