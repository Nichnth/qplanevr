// Skybox: keeps the hills and clouds of the HDRI and replaces its hazy evening sky with a clear blue
// gradient, a sun disc, a halo, glare rays and light shafts (rays of light that stream past clouds,
// hills and tree lines in the sky image). The sun follows the scene's Directional Light: its direction
// and colour (colour x temperature x intensity) come from URP's main light, so they always match the
// light on the ground. _SunDir and _SunColor are only used when there is no main light.
// Not part of the stage guides: added with the visual polish pass.
Shader "Trainer/Vibrant Sky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Cubemap (HDR)", Cube) = "grey" {}
        _Exposure ("Exposure", Range(0, 8)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        _ZenithColor ("Zenith colour", Color) = (0.22, 0.48, 0.93, 1)
        _HorizonColor ("Horizon colour", Color) = (0.70, 0.84, 0.98, 1)
        _SkyCurve ("Gradient curve", Range(0.1, 2)) = 0.45
        _CloudAmount ("Clouds kept from the image", Range(0, 1)) = 0.8
        _HillSaturation ("Hills saturation", Range(0, 2)) = 1.4
        _HillTint ("Hills tint", Color) = (1, 1, 0.92, 1)
        _SunSize ("Sun size (cosine)", Range(0.999, 0.99999)) = 0.99985
        _SunDisc ("Sun disc brightness (x light)", Range(0, 10)) = 3
        _HaloStrength ("Halo around the sun", Range(0, 1)) = 0.35
        _GlareStrength ("Glare rays around the sun", Range(0, 1)) = 0.25
        _RayStrength ("Light shafts", Range(0, 1)) = 0.4
        _RayLength ("Light shaft occlusion reach", Range(0.05, 1)) = 0.8
        _BeamSharpness ("Light shaft sharpness", Range(1, 8)) = 3.5
        _BeamReach ("Light shaft reach", Range(0.1, 1)) = 0.4
        _SunDir ("Fallback sun direction (towards the sun)", Vector) = (-0.352, 0.707, -0.613, 0)
        [HDR] _SunColor ("Fallback sun colour", Color) = (2.3, 2.25, 2.15, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            samplerCUBE _Tex;
            half4 _Tex_HDR;
            half _Exposure, _Rotation, _SkyCurve, _CloudAmount, _HillSaturation, _SunSize;
            half _SunDisc, _HaloStrength, _GlareStrength, _RayStrength, _RayLength, _BeamSharpness, _BeamReach;
            half4 _ZenithColor, _HorizonColor, _HillTint, _SunColor;
            float4 _SunDir;
            // Set globally by URP for the main (directional) light.
            float4 _MainLightPosition;
            half4 _MainLightColor;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 tex : TEXCOORD0;
                float3 dir : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 RotateY(float3 v, float deg)
            {
                float a = deg * UNITY_PI / 180.0, s = sin(a), c = cos(a);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(RotateY(v.vertex.xyz, _Rotation));
                o.tex = v.vertex.xyz;
                o.dir = RotateY(v.vertex.xyz, _Rotation);
                return o;
            }

            half Lum(half3 c) { return dot(c, half3(0.2126, 0.7152, 0.0722)); }

            // How much of the image's sky is open in this world direction: 1 = clear sky,
            // 0 = cloud, hill or tree line.
            half OpenSky(float3 worldDir)
            {
                half3 c = DecodeHDR(texCUBElod(_Tex, float4(RotateY(worldDir, -_Rotation), 2)), _Tex_HDR) * _Exposure;
                half mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
                half sky = saturate((Lum(c) - 0.12) / 0.15) * smoothstep(-0.02, 0.02, worldDir.y);
                half cloud = saturate((mn / max(mx, 1e-4) - 0.55) / 0.35) * smoothstep(0.02, 0.2, worldDir.y);
                return sky * (1 - cloud * 0.9);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                half3 c = DecodeHDR(texCUBE(_Tex, i.tex), _Tex_HDR) * _Exposure;
                half lum = Lum(c);

                // Sky in the image is bright, hills and trees are dark.
                half skyMask = saturate((lum - 0.12) / 0.15) * smoothstep(-0.02, 0.02, dir.y);

                half3 grad = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(dir.y), _SkyCurve));
                half mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
                half white = saturate((mn / max(mx, 1e-4) - 0.55) / 0.35) * smoothstep(0.02, 0.2, dir.y);
                half3 sky = lerp(grad, min(lum, 1.3).xxx, white * _CloudAmount);

                half3 hills = lerp(lum.xxx, c, _HillSaturation) * _HillTint.rgb;
                half3 col = lerp(hills, sky, skyMask);

                // Sun from the main light, or the fallback values.
                bool hasLight = dot(_MainLightColor.rgb, 1) > 0.001;
                float3 s = normalize(hasLight ? _MainLightPosition.xyz : _SunDir.xyz);
                half3 sunCol = hasLight ? _MainLightColor.rgb : _SunColor.rgb;
                half3 sunTint = sunCol / max(max(sunCol.r, max(sunCol.g, sunCol.b)), 1e-4);
                float sd = dot(dir, s);
                half above = smoothstep(-0.05, 0.02, s.y);

                // Disc, hidden by clouds and hills in the image.
                half disc = smoothstep(_SunSize, _SunSize + 0.00005, sd) * skyMask * (1 - white * 0.85);
                col += sunCol * _SunDisc * disc;

                // Halo: forward scattering, wide and soft plus a tight bright core.
                half halo = pow(saturate(sd), 12) * 0.25 + pow(saturate(sd), 300) * 0.75;
                col += sunTint * halo * _HaloStrength * above;

                // Glare rays: thin streaks fixed around the sun.
                float3 a = normalize(cross(s, abs(s.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float3 b = cross(s, a);
                float ang = atan2(dot(dir, b), dot(dir, a));
                float dist = sqrt(max(0, 2 * (1 - sd)));
                half streak = pow(abs(sin(ang * 6.0)), 40) * 0.6 + pow(abs(sin(ang * 9.0 + 1.3)), 60) * 0.4
                            + pow(abs(sin(ang * 23.0 + 0.4)), 80) * 0.25;
                col += sunTint * streak * exp(-dist / 0.07) * _GlareStrength * above * (sd > 0);

                // Light shafts: soft beams fanning out from the sun. Marching from this direction
                // towards the sun through the image's sky dims them where clouds, hills or trees
                // are in the way, which cuts dark gaps into the beams.
                if (sd > 0.3 && _RayStrength > 0)
                {
                    half acc = 0, w = 1, wsum = 0;
                    [unroll] for (int k = 0; k < 12; k++)
                    {
                        float t = (k + 0.5) / 12.0;
                        acc += OpenSky(normalize(lerp(dir, s, t * _RayLength))) * w;
                        wsum += w;
                        w *= 0.88;
                    }
                    half beam = 0.5 + 0.5 * (sin(3 * ang + 1) * 0.45 + sin(7 * ang + 2) * 0.3 + sin(13 * ang + 0.5) * 0.2
                                           + sin(19 * ang + 4) * 0.15 + sin(31 * ang + 2.6) * 0.1);
                    beam = pow(saturate(beam), _BeamSharpness) * exp(-dist / _BeamReach) * smoothstep(0.3, 0.45, sd);
                    col += sunTint * (acc / wsum) * beam * _RayStrength * above * lerp(0.5, 1, skyMask);
                }
                return half4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
