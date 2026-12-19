Shader "TriLib/StandardGLTF2"
{
    Properties
    {
        _MainTex("_MainTex", 2D) = "white" {}
        _BumpMap("_BumpMap", 2D) = "bump" {}
        _MetallicGlossMap("_MetallicGlossMap", 2D) = "white" {}
        _EmissionMap("_EmissionMap", 2D) = "white" {}
        _Color("_Color", Color) = (1, 1, 1, 1)
        [HDR]_EmissionColor("_EmissionColor", Color) = (0, 0, 0, 0)
        _Glossiness("_Roughness", Float) = 0
        _Metallic("_Metallic", Float) = 0
        [NoScaleOffset]_OcclusionMap("_OcclusionMap", 2D) = "red" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" }

        CGPROGRAM
        #pragma surface surf Standard vertex:vert fullforwardshadows addshadow
        #pragma multi_compile_instancing
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _EmissionMap;
        sampler2D _OcclusionMap;
        float4 _MainTex_ST;
        float4 _BumpMap_ST;
        float4 _MetallicGlossMap_ST;
        float4 _EmissionMap_ST;
        float4 _Color;
        float4 _EmissionColor;
        float _Glossiness;
        float _Metallic;

        struct Input
        {
            float2 texcoord;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.texcoord = v.texcoord.xy;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float4 baseColor = tex2D(_MainTex, TRANSFORM_TEX(IN.texcoord, _MainTex)) * _Color * IN.color;
            clip(baseColor.a - 0.5);
            float4 metallicGloss = tex2D(_MetallicGlossMap, TRANSFORM_TEX(IN.texcoord, _MetallicGlossMap));
            o.Albedo = baseColor.rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, TRANSFORM_TEX(IN.texcoord, _BumpMap)));
            o.Metallic = _Metallic * metallicGloss.b;
            o.Smoothness = 1.0 - _Glossiness * metallicGloss.g;
            float3 emissionColor = _EmissionColor.rgb;
            #ifdef UNITY_COLORSPACE_GAMMA
            emissionColor = float3(LinearToGammaSpaceExact(emissionColor.r), LinearToGammaSpaceExact(emissionColor.g), LinearToGammaSpaceExact(emissionColor.b));
            #endif
            o.Emission = tex2D(_EmissionMap, TRANSFORM_TEX(IN.texcoord, _EmissionMap)).rgb * emissionColor;
            o.Occlusion = tex2D(_OcclusionMap, IN.texcoord).r;
            o.Alpha = baseColor.a;
        }
        ENDCG
    }
}
