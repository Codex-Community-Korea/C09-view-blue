Shader "Hidden/Anty/InkBoard"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Hatch ("Hatch", 2D) = "white" {}
        _Team ("Team", Color) = (1,1,1,1)
        _Remaining ("Remaining", Float) = 1
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Hatch;
        float4 _MainTex_TexelSize;
        float4 _Team;
        float _Remaining;

        half4 territory(v2f_img i) : SV_Target
        {
            half4 c = tex2D(_MainTex, i.uv);
            // Tile in world cells so the hatching stays fixed during a pan.
            float2 tile = frac(i.uv * _MainTex_TexelSize.zw / 36.0);
            half hatch = tex2D(_Hatch, tile).a;
            if (c.a > 0.2 && c.a < 0.4) c.a += 0.38 * hatch;
            return c;
        }

        half4 flag(v2f_img i) : SV_Target
        {
            half4 c = tex2D(_MainTex, i.uv);
            // Preserve the warm pole, paper highlights and dark pen outlines.
            half blue = smoothstep(0.02, 0.26, c.b - max(c.g,c.r));
            c.rgb = lerp(c.rgb, _Team.rgb * (0.55 + 0.95*c.b), blue);
            return c;
        }

        half4 gauge(v2f_img i) : SV_Target
        {
            float2 p = i.uv - 0.5;
            float angle = frac(atan2(p.x,p.y) / 6.2831853 + 1.0);
            return half4(1,1,1,tex2D(_MainTex,i.uv).a * step(angle,_Remaining));
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment territory
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment flag
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment gauge
            ENDCG
        }
    }
}
