using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 누름(탭)을 받아 그냥 둔다 — 스위치 줄의 설명 글을 눌러도 위(부모)의 토글이 바뀌지 않게.
/// 끌기는 받지 않으므로 글 위에서 밀면 목록은 그대로 밀린다.
/// 2026-12-06 대표님 「설명 글(줄 전체)을 터치했을 때 설정이 바뀌면 안 됩니다」 — 토글이 줄 맨 위에 붙어 있어 옮길 수 없는 곳(장소 올리기·고치기)에 쓴다.
/// </summary>
public class R0926ClickSink : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData e) { }
}
