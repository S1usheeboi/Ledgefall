// Lights the solid shapes made by DrawList. Perspective is already applied, so this only shades.
// Keep the arithmetic the same as DrawList.Light, which the preview tool uses.
Shader "Ledgefall/Solid"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Input { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 surface : TEXCOORD0; };
            struct Mid { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float4 color : COLOR; float2 surface : TEXCOORD1; };

            Mid vert(Input v)
            {
                Mid o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = v.normal;
                o.color = v.color;
                o.surface = v.surface;
                return o;
            }

            fixed4 frag(Mid i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float d = saturate(dot(n, float3(-0.424, 0.707, -0.566)) * 0.5 + 0.5);
                d = d * d * (3 - 2 * d);
                float edge = 1 - saturate(-n.z);
                float rim = edge * edge * edge * (0.5 + 0.5 * n.y) * 0.13;
                float shine = pow(max(0.0001, dot(n, float3(-0.24, 0.4, -0.885))), 42) * i.surface.y;
                float3 lit = i.color.rgb * lerp(float3(0.40, 0.46, 0.62), float3(1.10, 1.07, 1.00), d) + rim + shine;
                float3 c = lerp(lit, i.color.rgb, i.surface.x);
                #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(saturate(c));
                #endif
                return fixed4(saturate(c), i.color.a);
            }
            ENDCG
        }
    }
}
