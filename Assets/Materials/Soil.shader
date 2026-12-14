// The earth under the field: one flat brown, no light, no fog. Only the inside faces of the box are drawn, so it is
// invisible from above and a camera that ends up under the ground (a crash) sees plain brown instead of the sky.
Shader "Trainer/Soil"
{
    Properties { _Color ("Colour", Color) = (0.42, 0.29, 0.18, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                // Camera under the top face: draw in front of everything, so the runway slab, the hill and anything
                // else that reaches below the grass is covered as well.
                float top = mul(unity_ObjectToWorld, float4(0, 0.5, 0, 1)).y;
                if (_WorldSpaceCameraPos.y < top) o.pos.z = o.pos.w * lerp(UNITY_NEAR_CLIP_VALUE, 0.5, 0.0001);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
    Fallback Off
}
