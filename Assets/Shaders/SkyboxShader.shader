Shader "Skybox/NightDay Panoramic URP"
{
    Properties
    {
        // Day / Night
        _Texture1("Texture1", 2D) = "white" {}
        _Texture2("Texture2", 2D) = "white" {}
        _Blend("Blend", Range(0, 1)) = 0.5

        // Per-texture tint
        _Tint1 ("Tint Color (Texture1)", Color) = (0.5,0.5,0.5,0.5)
        _Tint2 ("Tint Color (Texture2)", Color) = (0.5,0.5,0.5,0.5)

        // Panoramic features
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        [KeywordEnum(6 Frames Layout, Latitude Longitude Layout)] _Mapping ("Mapping", Float) = 1
        [Enum(360 Degrees, 0, 180 Degrees, 1)] _ImageType ("Image Type", Float) = 0
        [Toggle] _MirrorOnBack ("Mirror on Back", Float) = 0
        [Enum(None, 0, Side by Side, 1, Over Under, 2)] _Layout ("3D Layout", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Skybox"
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float3 dirOS : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            TEXTURE2D(_Texture1); SAMPLER(sampler_Texture1);
            TEXTURE2D(_Texture2); SAMPLER(sampler_Texture2);

            float4 _Texture1_HDR;
            float4 _Texture2_HDR;

            float4 _Tint1;
            float4 _Tint2;
            float _Exposure;
            float _Rotation;
            float _Blend;
            float _Mapping;
            float _ImageType;
            float _MirrorOnBack;
            float _Layout;

            v2f vert(appdata v)
            {
                v2f o;
                o.dirOS = v.vertex.xyz;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                return o;
            }

            float3 RotateAroundY(float3 dir, float degrees)
            {
                float rad = radians(degrees);
                float s, c;
                sincos(rad, s, c);
                return float3(dir.x * c - dir.z * s, dir.y, dir.x * s + dir.z * c);
            }

            float2 ApplyStereoLayout(float2 uv)
            {
                if (_Layout > 0.5 && _Layout < 1.5)
                {
                    uv.x = uv.x * 0.5 + (unity_StereoEyeIndex == 1 ? 0.5 : 0.0);
                }
                else if (_Layout > 1.5)
                {
                    uv.y = uv.y * 0.5 + (unity_StereoEyeIndex == 1 ? 0.0 : 0.5);
                }
                return uv;
            }

            bool GetLatLongUV(float3 dir, out float2 uv)
            {
                dir = normalize(dir);

                if (_ImageType > 0.5)
                {
                    if (dir.z < 0.0)
                    {
                        if (_MirrorOnBack > 0.5)
                        {
                            dir.z = -dir.z;
                            dir.x = -dir.x;
                        }
                        else
                        {
                            uv = 0;
                            return false;
                        }
                    }
                }

                float longitude = atan2(dir.x, dir.z);
                float latitude = acos(clamp(dir.y, -1.0, 1.0));

                float2 sphere = float2(longitude, latitude);

                float xScale = (_ImageType > 0.5) ? (1.0 / PI) : (0.5 / PI);
                sphere.x *= xScale;
                sphere.y *= (1.0 / PI);

                uv = float2(0.5, 1.0) - sphere;
                uv = ApplyStereoLayout(uv);
                return true;
            }

            bool Get6FrameUV(float3 dir, out float2 uv)
            {
                dir = normalize(dir);
                float3 a = abs(dir);

                float2 faceUV;
                float2 faceOffset;

                if (a.x >= a.y && a.x >= a.z)
                {
                    if (dir.x > 0) { faceUV = float2(-dir.z, dir.y) / a.x; faceOffset = float2(0,0); } // +X
                    else           { faceUV = float2( dir.z, dir.y) / a.x; faceOffset = float2(1,0); } // -X
                }
                else if (a.y >= a.x && a.y >= a.z)
                {
                    if (dir.y > 0) { faceUV = float2( dir.x,-dir.z) / a.y; faceOffset = float2(2,0); } // +Y
                    else           { faceUV = float2( dir.x, dir.z) / a.y; faceOffset = float2(0,1); } // -Y
                }
                else
                {
                    if (dir.z > 0) { faceUV = float2( dir.x, dir.y) / a.z; faceOffset = float2(1,1); } // +Z
                    else           { faceUV = float2(-dir.x, dir.y) / a.z; faceOffset = float2(2,1); } // -Z
                }

                faceUV = faceUV * 0.5 + 0.5;
                uv = (faceUV + faceOffset) * float2(1.0/3.0, 1.0/2.0);
                return true;
            }

            half4 SamplePanoramic(TEXTURE2D_PARAM(tex, samp), float4 texHDR, float3 dir)
            {
                float2 uv;
                bool ok = (_Mapping < 0.5) ? Get6FrameUV(dir, uv) : GetLatLongUV(dir, uv);
                if (!ok) return half4(0,0,0,1);

                half4 c = SAMPLE_TEXTURE2D(tex, samp, uv);
                c.rgb = DecodeHDREnvironment(c, texHDR);
                return c;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = RotateAroundY(i.dirOS, _Rotation);

                half4 c1 = SamplePanoramic(TEXTURE2D_ARGS(_Texture1, sampler_Texture1), _Texture1_HDR, dir);
                half4 c2 = SamplePanoramic(TEXTURE2D_ARGS(_Texture2, sampler_Texture2), _Texture2_HDR, dir);

                c1.rgb *= _Tint1.rgb;
                c2.rgb *= _Tint2.rgb;

                half4 col = lerp(c1, c2, _Blend);
                col.rgb *= _Exposure;
                col.a = 1;

                return col;
            }
            ENDHLSL
        }
    }
    Fallback Off
}