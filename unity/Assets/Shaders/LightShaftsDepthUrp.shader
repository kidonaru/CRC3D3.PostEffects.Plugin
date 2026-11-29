// 光の筋のライト視点の深度。光源からの距離 / far を書き、光源の near より手前と far より奥は捨てる
Shader "Hidden/CRC3D3/LightShaftsDepth"
{
    Properties
    {
        _DepthNear ("Near", Float) = 0
        _DepthFar ("Far", Float) = 1
    }
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _DepthNear;
            float _DepthFar;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float depth : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.depth = -UnityObjectToViewPos(vertex).z;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // 深度でのクリップに任せる形は採らない。正射影では光源の後ろの面が手前に貼り付いて全体を覆う
                clip(i.depth - _DepthNear);
                clip(_DepthFar - i.depth);
                return i.depth / _DepthFar;
            }
            ENDCG
        }
    }
}
