#ifndef WOOPANG_SUN_INCLUDED
#define WOOPANG_SUN_INCLUDED

// 우팡 햇빛 (12-11 대표님 「조명 햇살 … 입체적으로」 → 「응 추천한대로」) — R0926Sun 이 카메라마다 넣는 공용 값.
// 빛은 그 카메라의 왼쪽 위 앞쪽에서 온다. 셰이더는 「이 면이 빛 쪽을 얼마나 향하나」만 보고 밝기를 정한다 (빛 없는 셰이더와 비용이 같다).
// R0926Sun 이 없으면 _WPSunAmt 가 0 이라 아무것도 바뀌지 않는다.
half4 _WPSunDir;     // xyz 빛이 오는 쪽 (월드, 단위 벡터)
half4 _WPSunTint;    // 빛 받는 쪽 색 (낮 · 해 질 녘 · 밤)
half4 _WPSkyTint;    // 그늘 쪽 색 (하늘빛)
half4 _WPSunShade;   // x 가장 어두운 면 · y 가장 밝은 면
half _WPSunAmt;      // 0 꺼짐 ~ 1

// 0 (빛 반대쪽) ~ 1 (빛 쪽) — 반 램버트라 그늘도 까맣게 떨어지지 않는다
half WPSunLit(half3 nWS)
{
    return saturate(dot(nWS, _WPSunDir.xyz) * 0.5h + 0.5h);
}

// 값은 「눈에 보이는 밝기」로 정한다 (반대쪽 옆면 86% 등). 프로젝트가 선형 색 공간이라 곱하기 전에 선형으로 바꾼다 —
// 그대로 곱하면 86% 가 화면에선 93% 로 보여 거의 티가 안 났다 (12-11 미리보기)
half3 WPToLinear(half3 v)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    return v;
#else
    return pow(max(v, 0.0h), 2.2h);
#endif
}

half WPSunShade(half lit, half amt)
{
    return lerp(1.0h, WPToLinear(lerp(_WPSunShade.x, _WPSunShade.y, lit).xxx).x, amt);
}

half3 WPSunTint(half lit, half amt)
{
    return lerp(half3(1.0h, 1.0h, 1.0h), WPToLinear(lerp(_WPSkyTint.rgb, _WPSunTint.rgb, lit)), amt);
}

#endif
