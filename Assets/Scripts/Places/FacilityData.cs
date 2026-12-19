using System;
using System.Collections.Generic;

[System.Serializable]
public class FacilityData
{
    public long id { get; set; }               // public_facilities.id — 삭제 요청이 싣는다 (12-19 · 옛 서버 · 옛 캐시면 0)
    public string type { get; set; }
    public string name { get; set; }
    public double latitude { get; set; }
    public double longitude { get; set; }
    public string address { get; set; }
    public string extra_info { get; set; }
    public float altitude { get; set; }
    public string main_photo { get; set; }

    // 지하철역 — 서버가 국토교통부 TAGO 역과 맞춘 것만 붙는다 (11-27 23 · 24번 · server/transit_info.py). 없으면 null
    public List<string> lines { get; set; }    // 노선 「1호선」 「2호선」
    public string exits { get; set; }          // 「1번 서울시립미술관 · 2번 국립현대미술관 …」 한 줄
    public List<string> photos { get; set; }   // 첫차·막차 · 출구 안내 카드 그림 주소 (서버가 그린다 — 기차역 · 버스터미널도 이 칸으로 · 11-27 저녁)

    // 이름 아래 로마자 한 줄 (1218 — 서울역 → Seoul Station · 강남역 2호선 → Gangnam Station Line 2). 옛 서버면 null
    public string name_read { get; set; }
    public string name_lang { get; set; }      // 이름의 언어 — 기기 언어와 같으면 줄을 숨긴다 (R0926Romanizer)

    /// <summary>받은 시설들의 읽는 줄을 기억해 둔다 — 지하철 · 기차 · 터미널 매니저가 받자마자 부른다</summary>
    public static void RememberReads(List<FacilityData> list)
    {
        if (list == null) return;
        foreach (var f in list) if (f != null) R0926Romanizer.Remember(f.name, f.name_read, f.name_lang);
    }
}
