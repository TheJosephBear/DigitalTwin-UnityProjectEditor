Shader "TriLib/StandardSpecularGLTF2"
{
    Properties
    {
        _MainTex("_MainTex", 2D) = "white" {}
        _BumpMap("_BumpMap", 2D) = "bump" {}
        _SpecGlossMap("_SpecGlossMap", 2D) = "white" {}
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
        sampler2D _SpecGlossMap;
        sampler2D _EmissionMap;
        sampler2D _OcclusionMap;
        float4 _MainTex_ST;
        float4 _BumpMap_ST;
        float4 _SpecGlossMap_ST;
        float4 _EmissionMap_ST;
        float4 _Color;
        float4 _EmissionColor;
        float _Glossiness;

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

        void SpecularToMetalness(float4 diffuseBase, float3 specularBase, out float metalness, out float4 baseColor)
        {
            float3 dielectricSpecular = 0.04;
            float epsilon = 1e-5;
            float diffuseBrightness = dot(diffuseBase.xyz, float3(0.2126, 0.7152, 0.0722));
            float specularBrightness = dot(specularBase, float3(0.2126, 0.7152, 0.0722));
            float oneMinusSpecularStrength = 1.0 - max(max(specularBase.r, specularBase.g), specularBase.b);
            if (specularBrightness < dielectricSpecular.r)
            {
                metalness = 0.0;
            }
            else
            {
                float a = dielectricSpecular.r;
                float b = diffuseBrightness * oneMinusSpecularStrength / (1.0 - dielectricSpecular.r) + specularBrightness - 2.0 * dielectricSpecular.r;
                float c = dielectricSpecular.r - specularBrightness;
                float D = b * b - 4.0 * a * c;
                metalness = saturate((-b + sqrt(D)) / (2.0 * a));
            }
            float3 baseColorFromDiffuse = diffuseBase.xyz * (oneMinusSpecularStrength / (1.0 - dielectricSpecular.r) / max(1.0 - metalness, epsilon));
            float3 baseColorFromSpecular = (specularBase - dielectricSpecular * (1.0 - metalness)) / max(metalness, epsilon);
            baseColor = float4(lerp(baseColorFromDiffuse, baseColorFromSpecular, metalness * metalness), diffuseBase.a);
            baseColor = saturate(baseColor);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float4 specGloss = tex2D(_SpecGlossMap, TRANSFORM_TEX(IN.texcoord, _SpecGlossMap));
            float metalness;
            float4 baseColor;
            SpecularToMetalness(tex2D(_MainTex, TRANSFORM_TEX(IN.texcoord, _MainTex)) * _Color, specGloss.rgb, metalness, baseColor);
            baseColor *= IN.color;
            clip(baseColor.a - 0.5);
            o.Albedo = baseColor.rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, TRANSFORM_TEX(IN.texcoord, _BumpMap)));
            o.Metallic = metalness;
            o.Smoothness = _Glossiness * specGloss.a;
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
