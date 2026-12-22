// Shows an outdoor scene through a flat window pane. The picture is looked up by viewing direction,
// so the view shifts as the teacher moves and has depth in both eyes, without cutting a hole in the wall.
Shader "RoomSetup/OutdoorView"
{
    Properties
    {
        _MainTex ("Surroundings, 360 degrees wide", 2D) = "white" {}
        _LowestAngle ("Angle at the bottom of the picture", Float) = -30
        _HighestAngle ("Angle at the top of the picture", Float) = 60
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _LowestAngle;
            float _HighestAngle;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 worldPosition : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 direction = normalize(i.worldPosition - _WorldSpaceCameraPos);
                float2 uv;
                uv.x = atan2(direction.x, direction.z) / UNITY_TWO_PI + 0.5;
                uv.y = (degrees(asin(direction.y)) - _LowestAngle) / (_HighestAngle - _LowestAngle);
                return tex2D(_MainTex, uv);
            }
            ENDCG
        }
    }
}
