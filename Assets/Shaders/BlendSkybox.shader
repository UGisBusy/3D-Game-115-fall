// A sky that mixes two cubemap skies: _Blend 0 = Day, 1 = Night.
// _Blend is a global value (not a material property) that DayNightCycle sets, so the material asset never changes.
// Same look as Unity's Skybox/Cubemap for each sky (Tint, Exposure, HDR cubemaps).
Shader "Skybox/Blend Cubemaps"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Day (HDR)", Cube) = "grey" {}
        _Tint ("Day Tint", Color) = (0.5, 0.5, 0.5, 0.5)
        [NoScaleOffset] _Tex2 ("Night (HDR)", Cube) = "grey" {}
        _Tint2 ("Night Tint", Color) = (0.5, 0.5, 0.5, 0.5)
        _Exposure ("Exposure", Range(0, 8)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            samplerCUBE _Tex;
            samplerCUBE _Tex2;
            half4 _Tex_HDR;
            half4 _Tex2_HDR;
            half4 _Tint;
            half4 _Tint2;
            half _Exposure;
            half _Blend;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz; // the sky box is around the camera: its vertex is the view direction
                return o;
            }

            // One sky's color in this direction, like Skybox/Cubemap.
            half3 Sky(samplerCUBE tex, half4 hdr, half4 tint, float3 direction)
            {
                half3 color = DecodeHDR(texCUBE(tex, direction), hdr);
                return color * tint.rgb * unity_ColorSpaceDouble.rgb;
            }

            half4 frag(v2f i) : SV_Target
            {
                half3 day = Sky(_Tex, _Tex_HDR, _Tint, i.direction);
                half3 night = Sky(_Tex2, _Tex2_HDR, _Tint2, i.direction);
                return half4(lerp(day, night, _Blend) * _Exposure, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
