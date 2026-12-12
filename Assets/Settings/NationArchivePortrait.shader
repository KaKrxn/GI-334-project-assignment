Shader "Beyond the Last Chart/UI/Archive Portrait"
{
    Properties
    {
        [PerRendererData] _MainTex ("Portrait", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;

            Varyings vert(Vertex input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 image = tex2D(_MainTex, input.uv);
                half3 source = image.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    source = LinearToGammaSpace(source);
                #endif
                half luminance = dot(source, half3(0.2126, 0.7152, 0.0722));
                half3 sepia = lerp(half3(0.12, 0.08, 0.055), half3(0.96, 0.865, 0.705), saturate(luminance));
                #ifndef UNITY_COLORSPACE_GAMMA
                    sepia = GammaToLinearSpace(sepia);
                #endif
                return fixed4(sepia, image.a) * input.color;
            }
            ENDCG
        }
    }
}
