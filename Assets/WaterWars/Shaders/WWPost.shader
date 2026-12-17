// WWPost.shader: the camera's final touch (see Scripts/PostLook.cs).
// Soft glow on bright things, warmer and punchier colors, darker corners.
Shader "Hidden/WaterWars/Post"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "white" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _GlowTex;
    float _Threshold, _GlowStrength;
    float _Exposure, _Contrast, _Saturation, _Vignette;
    float4 _Tint, _ShadowTint;

    // 4 taps around the pixel: a cheap soft blur.
    half3 Box(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        half3 s = tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb
                + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb;
        return s * 0.25;
    }

    // Pass 0: keep only the bright parts, at a smaller size.
    half4 FragBright(v2f_img i) : SV_Target
    {
        half3 c = Box(i.uv, 1);
        half b = max(c.r, max(c.g, c.b));
        half soft = saturate((b - _Threshold + 0.25) / 0.5);
        half w = max(soft * soft * 0.5, b - _Threshold) / max(b, 1e-4);
        return half4(c * saturate(w), 1);
    }

    // Pass 1: blur.
    half4 FragBlur(v2f_img i) : SV_Target { return half4(Box(i.uv, 1), 1); }

    // Pass 2: put it all together.
    half4 FragFinal(v2f_img i) : SV_Target
    {
        half3 c = tex2D(_MainTex, i.uv).rgb;
        c += tex2D(_GlowTex, i.uv).rgb * _GlowStrength;
        c *= _Exposure;
        // Gentle film curve so bright spots roll off instead of clipping.
        c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);
        c = saturate(c);
        half l = dot(c, half3(0.2126, 0.7152, 0.0722));
        c = lerp(l.xxx, c, _Saturation);
        c = saturate((c - 0.5) * _Contrast + 0.5);
        // Warm the lights, cool the shadows a little.
        c *= lerp(_ShadowTint.rgb, _Tint.rgb, smoothstep(0.0, 0.7, l));
        // Darker corners.
        float2 d = i.uv - 0.5;
        c *= 1 - _Vignette * dot(d, d) * 2.2;
        return half4(c, 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment FragBright
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment FragBlur
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment FragFinal
               ENDCG }
    }
    Fallback Off
}
