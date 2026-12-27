Shader "LastCrate/Contact"
{
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Opaque" }
        Pass
        {
            ZWrite Off ZTest Always Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct InputVertex {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct OutputVertex {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            OutputVertex vert(InputVertex v)
            {
                OutputVertex o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(OutputVertex,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            fixed4 frag(OutputVertex i) : SV_Target
            {
                float stripe = step(.5, frac((i.uv.x+i.uv.y)*7));
                return fixed4(.81+.18*sin(_Time.y*12), .04+.32*stripe, .04+.24*stripe, 1);
            }
            ENDCG
        }
    }
}
