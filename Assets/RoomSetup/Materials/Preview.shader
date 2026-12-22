// The see-through preview of an item in hand: evenly lit, brighter at its edges, with faint moving lines.
Shader "RoomSetup/Preview"
{
    Properties
    {
        _Color ("Color", Color) = (0.3, 1, 0.5, 1)
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _Color;

    struct appdata
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct v2f
    {
        float4 position : SV_POSITION;
        float3 worldPosition : TEXCOORD0;
        float3 worldNormal : TEXCOORD1;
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
        o.worldNormal = UnityObjectToWorldNormal(v.normal);
        return o;
    }

    fixed4 frag (v2f i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float3 normal = normalize(i.worldNormal);
        float3 view = normalize(_WorldSpaceCameraPos - i.worldPosition);
        float edge = pow(1 - saturate(abs(dot(normal, view))), 2);
        float light = 0.6 + 0.4 * saturate(dot(normal, normalize(float3(0.3, 0.9, 0.4))));
        float scan = 0.06 * sin(i.worldPosition.y * 160 - _Time.y * 6);

        fixed4 color;
        color.rgb = _Color.rgb * (light + edge + scan);
        color.a = saturate(0.42 + 0.45 * edge + scan);
        return color;
    }
    ENDCG

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        // Only the nearest surface shows, so the inside of the item does not add up.
        Pass
        {
            ZWrite On
            ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }

        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }
    }
}
