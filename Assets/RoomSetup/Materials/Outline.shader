// A glowing outline around an item. Drawn on a slightly larger copy of the item, of which only the back
// faces show, so it can only be seen around the edges.
Shader "RoomSetup/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (0.3, 1, 0.5, 1)
        _Width ("Width, as a part of the view's height", Float) = 0.005
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Width;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Grows with the distance, so the line looks equally thick near and far.
                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 worldNormal = UnityObjectToWorldNormal(v.normal);
                worldPosition += worldNormal * _Width * distance(worldPosition, _WorldSpaceCameraPos);
                o.position = UnityWorldToClipPos(worldPosition);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return _Color * (0.85 + 0.15 * sin(_Time.y * 5));
            }
            ENDCG
        }
    }
}
