// A sky that changes between two cubemap skies: _Blend 0 = Day, 1 = Night.
// The night sky sweeps across instead of fading in everywhere at once, so the two skies don't show on top of each other:
// it starts on the side away from the sun (_SunDirection) and reaches the sun's side last; going back, the day sky
// returns from the sun's side first. The edge is soft (Edge Softness) and wavy (Edge Waviness), so it isn't a straight
// line and a cloud fades out across it instead of being cut.
// _Blend and _SunDirection are global values (not material properties) that DayNightCycle sets, so the material
// asset never changes.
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
        _EdgeSoftness ("Edge Softness", Range(0.01, 1)) = 0.3
        _EdgeWaviness ("Edge Waviness", Range(0, 0.5)) = 0.15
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
            half _EdgeSoftness;
            half _EdgeWaviness;
            half _Blend;
            float3 _SunDirection; // towards the sun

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

            // How far this direction is from the sun (1 = straight away, -1 = at the sun), made wavy by two slow sine
            // waves so the edge between the skies isn't a straight line. Its range is 1 + _EdgeWaviness each way.
            half AwayFromSun(float3 direction)
            {
                half wave = sin(direction.x * 5 + direction.z * 3) + sin(direction.y * 7 - direction.x * 4);
                return -dot(direction, _SunDirection) + _EdgeWaviness * 0.5 * wave;
            }

            half4 frag(v2f i) : SV_Target
            {
                half3 day = Sky(_Tex, _Tex_HDR, _Tint, i.direction);
                half3 night = Sky(_Tex2, _Tex2_HDR, _Tint2, i.direction);

                // the edge moves from past the far side (_Blend 0: all day) to past the sun's side (_Blend 1: all night)
                half reach = 1 + _EdgeWaviness + _EdgeSoftness;
                half edge = lerp(reach, -reach, _Blend);
                half nightHere = smoothstep(edge - _EdgeSoftness, edge + _EdgeSoftness, AwayFromSun(normalize(i.direction)));
                return half4(lerp(day, night, nightHere) * _Exposure, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
