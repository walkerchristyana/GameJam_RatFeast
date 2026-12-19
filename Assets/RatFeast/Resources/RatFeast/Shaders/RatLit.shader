Shader "RatFeast/Lit"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Picture", 2D) = "white" {}
        _Emission ("Glow", Color) = (0,0,0,1)
        _EmissionMap ("Glow picture", 2D) = "white" {}
        _UseEmissionMap ("Use glow picture", Float) = 0
        _UseVertexColor ("Use vertex colour", Float) = 0
        _Cutoff ("Cut-out", Float) = 0
        _SrcBlend ("Source blend", Float) = 1
        _DstBlend ("Destination blend", Float) = 0
        _ZWrite ("Depth write", Float) = 1
        _Cull ("Cull", Float) = 2
        _Fog ("Fog", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Lambert keepalpha addshadow fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        sampler2D _EmissionMap;
        fixed4 _Color;
        fixed4 _Emission;
        float _UseEmissionMap;
        float _UseVertexColor;
        float _Cutoff;
        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
        };
        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 vc = lerp(fixed4(1,1,1,1), IN.color, _UseVertexColor);
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color * vc;
            if (_Cutoff > 0) clip(c.a - _Cutoff);
            o.Albedo = c.rgb;
            fixed3 glow = _Emission.rgb;
            if (_UseEmissionMap > 0.5) glow *= tex2D(_EmissionMap, IN.uv_MainTex).rgb;
            o.Emission = glow;
            o.Alpha = c.a;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/VertexLit"
}
