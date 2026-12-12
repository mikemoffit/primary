Shader "Character Kit/Printed Fabric"
{
    Properties
    {
        _Color ("Fabric", Color) = (0.7, 0.7, 0.72, 1)
        _Graphic ("Graphic", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-10" }
        Stencil
        {
            Ref 32
            WriteMask 32
            Comp Always
            Pass Replace
        }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:FabricVertex addshadow exclude_path:deferred
        #pragma target 3.0

        sampler2D _Graphic;
        half4 _Color;

        struct Input
        {
            float3 graphicUV;
        };

        void FabricVertex(inout appdata_full vertex, out Input data)
        {
            UNITY_INITIALIZE_OUTPUT(Input, data);
            data.graphicUV = vertex.texcoord2.xyz;
        }

        void surf(Input data, inout SurfaceOutputStandard surface)
        {
            float2 uv = data.graphicUV.xy;
            float2 interior = step(0.0, uv) * step(uv, 1.0);
            half sampleInk = 1.0h - tex2D(_Graphic, saturate(uv)).r;
            half ink = sampleInk * interior.x * interior.y * smoothstep(0.2h, 0.55h, data.graphicUV.z);

            surface.Albedo = lerp(_Color.rgb, half3(0.014h, 0.014h, 0.015h), ink);
            surface.Smoothness = lerp(0.31h, 0.23h, ink);
            surface.Alpha = 1.0h;
        }
        ENDCG
    }
    FallBack "Diffuse"
}


