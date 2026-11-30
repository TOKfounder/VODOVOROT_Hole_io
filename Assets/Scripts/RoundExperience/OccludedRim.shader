Shader "Vodovorot/Occluded Player Rim"
{
    Properties
    {
        _RimColor ("Rim", Color) = (0.38, 0.96, 0.82, 0.95)
        _EdgeColor ("Edge", Color) = (0.08, 0.19, 0.23, 0.80)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Greater
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _RimColor, _EdgeColor;

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Interpolators { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Interpolators vert (Vertex input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                return output;
            }

            fixed4 frag (Interpolators input) : SV_Target
            {
                float radius = length(input.uv - 0.5);
                float pixel = max(fwidth(radius), 0.01);
                float distance = abs(radius - 0.440);
                float outline = 1.0 - smoothstep(pixel * 1.45, pixel * 2.3, distance);
                float core = 1.0 - smoothstep(pixel * 0.5, pixel * 1.35, distance);
                clip(outline - 0.005);
                fixed4 color = lerp(_EdgeColor, _RimColor, core);
                color.a *= outline;
                return color;
            }
            ENDCG
        }
    }
}
