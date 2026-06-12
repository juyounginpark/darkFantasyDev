using UnityEngine;
using TMPro;

// 처치(흡수)한 적의 수를 세어 TMP UI 로 표시한다.
// 양식: "흡수한 적\n{처치수}" (GameFlow 가 몬스터 처치 시 AddKill() 호출)
public class StatUI : MonoBehaviour
{
    [Header("표시")]
    [Tooltip("처치 수를 표시할 TMP 텍스트")]
    [SerializeField] private TMP_Text countText;

    [Tooltip("표시 양식. {0} 자리에 처치 수가 들어갑니다.")]
    [SerializeField] private string format = "흡수한 적\n{0}";

    private int killCount;

    // 처치(흡수)한 적 수 (가드 홀드 데미지 보너스 등에서 사용)
    public int KillCount => killCount;

    private void Awake()
    {
        UpdateText();
    }

    // 적을 하나 처치했을 때 호출 (카운트 +1)
    public void AddKill()
    {
        killCount++;
        UpdateText();
    }

    // 처치 수를 직접 지정 (리셋 등에 사용)
    public void SetKills(int count)
    {
        killCount = Mathf.Max(count, 0);
        UpdateText();
    }

    private void UpdateText()
    {
        if (countText != null)
            countText.text = string.Format(format, killCount);
    }
}
