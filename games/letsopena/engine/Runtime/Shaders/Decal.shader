// Multiply decal (first-person wear, Monday): white leaves the surface alone, darker greys darken it. Dirt,
// stains, cracks, scuffs and glass rings are all just darkening, so no lighting or alpha sorting is needed.
// Drawn on quads laid a hair above floors, walls and table tops; _Strength fades it per decal.
Shader "LOAB/Decal"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Strength ("Strength", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "Queue" = "Geometry+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float _Strength;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.texcoord, _MainTex); return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed g = tex2D(_MainTex, i.uv).r;
                fixed m = lerp(1, g, _Strength);
                return fixed4(m, m, m, 1);
            }
            ENDCG
        }
    }
}
