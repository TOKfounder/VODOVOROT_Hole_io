Shader "Vodovorot/Round Vortex"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.357, 0.965, 0.804, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.65
        _Sweep ("Sweep", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Tint;
            float _Opacity, _Sweep;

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
                float2 fromCenter = input.uv - 0.5;
                float radius = length(fromCenter);
                float distance = abs(radius - 0.43);
                float edge = 1 - smoothstep(0.012, 0.036, distance);
                float angle = atan2(fromCenter.y, fromCenter.x);
                float sweep = lerp(0.28, 1, pow(saturate(0.5 + 0.5 * cos(angle * 2.0 - _Sweep)), 3.0));
                return fixed4(_Tint.rgb, _Tint.a * _Opacity * edge * sweep);
            }
            ENDCG
        }
    }
}
