Shader "CastleFight/GuardContour"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Front ZWrite Off ZTest LEqual Offset 1, 1
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float _CFGuardContourOpacity;

            float4 vert(appdata_base input) : SV_POSITION
            {
                float4 position=UnityObjectToClipPos(input.vertex);
                float3 normal=UnityObjectToWorldNormal(input.normal);
                float2 screenNormal=mul((float3x3)UNITY_MATRIX_V,normal).xy;
                screenNormal.y*=_ProjectionParams.x;
                screenNormal*=rsqrt(max(dot(screenNormal,screenNormal),.005));
                position.xy+=screenNormal*(4.4/_ScreenParams.xy)*position.w;
                return position;
            }

            fixed4 frag() : SV_Target
            {
                return fixed4(1,.70,.25,saturate(_CFGuardContourOpacity)*.88);
            }
            ENDCG
        }
    }
}
