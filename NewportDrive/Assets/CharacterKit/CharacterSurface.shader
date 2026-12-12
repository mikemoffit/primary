Shader "Character Kit/Skin and Eyes"
{
    Properties
    {
        _MainTex ("Color", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _SurfaceMap ("Occlusion and Roughness", 2D) = "white" {}
        _Roughness ("Roughness", Range(0, 1)) = .65
        _NormalStrength ("Normal Strength", Range(0, 1)) = .65
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = .35
        _Specular ("Specular", Range(0, .08)) = .02
        _AlphaCutoff ("Alpha Cutoff", Range(0, 1)) = 0
        [HideInInspector] _CoverageRef ("Coverage Reference", Float) = 0
        [HideInInspector] _CoverageRead ("Coverage Read Mask", Float) = 0
        [HideInInspector] _CoverageWrite ("Coverage Write Mask", Float) = 0
        [HideInInspector] _CoverageCompare ("Coverage Comparison", Float) = 8
        [HideInInspector] _CoveragePass ("Coverage Operation", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Stencil
        {
            Ref [_CoverageRef]
            ReadMask [_CoverageRead]
            WriteMask [_CoverageWrite]
            Comp [_CoverageCompare]
            Pass [_CoveragePass]
        }
        CGPROGRAM
        #pragma surface surf StandardSpecular fullforwardshadows addshadow exclude_path:deferred
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _SurfaceMap;
        half _Roughness, _NormalStrength, _OcclusionStrength, _Specular, _AlphaCutoff;

        struct Input { float2 uv_MainTex; };

        void surf(Input data, inout SurfaceOutputStandardSpecular surface)
        {
            half4 albedo = tex2D(_MainTex, data.uv_MainTex);
            half4 profile = tex2D(_SurfaceMap, data.uv_MainTex);
            clip(albedo.a - _AlphaCutoff);
            surface.Albedo = albedo.rgb;
            surface.Normal = UnpackScaleNormal(tex2D(_BumpMap, data.uv_MainTex), _NormalStrength);
            surface.Occlusion = lerp(1.0h, profile.r, _OcclusionStrength);
            surface.Smoothness = 1.0h - _Roughness * profile.g;
            surface.Specular = _Specular;
            surface.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}


