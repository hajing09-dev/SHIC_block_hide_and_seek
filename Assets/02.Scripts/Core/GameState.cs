namespace SHIC.Core
{
    public enum GameState
    {
        Waiting,    // 대기 상태 (로비 / 준비 전)
        Ready,      // 도망자 위장 및 위치 선점 단계 (15~20초)
        Hunting,    // 술래 탐색 및 배터리 소모 단계
        HidersWin,  // 도망자 승리 (술래 배터리 방전)
        SeekerWin   // 술래 승리 (모든 도망자 회수 완료)
    }
}
