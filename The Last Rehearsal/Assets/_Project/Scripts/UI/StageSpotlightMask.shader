Shader "Rehearsal/StageSpotlightMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI texture", 2D) = "white" {}
        _Beam ("Beam bounds", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Beam;
            struct Input { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct Output { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 local : TEXCOORD0; };
            Output vert(Input input)
            {
                Output output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.local = input.vertex.xy;
                return output;
            }
            fixed4 frag(Output input) : SV_Target
            {
                float2 uv = (input.local - _Beam.xy) / max(_Beam.zw, 0.01);
                float halfWidth = lerp(0.50, 0.19, saturate(uv.y));
                float sides = 1.0 - smoothstep(halfWidth * 0.68, halfWidth, abs(uv.x - 0.5));
                float ends = smoothstep(0.0, 0.19, uv.y) * (1.0 - smoothstep(0.87, 1.0, uv.y));
                input.color.a *= 1.0 - sides * ends;
                return input.color;
            }
            ENDCG
        }
    }
}
