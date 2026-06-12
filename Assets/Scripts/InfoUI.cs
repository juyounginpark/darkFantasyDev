using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 현재 전투 중인 몬스터의 정보를 화면 UI로 표시한다.
// - 정보 RawImage: 현재 몬스터가 있을 때만 활성화
// - 슬라이더: 몬스터 체력에 맞춰 조절
// - 이름 TMP: 몬스터의 DisplayName
// - 체력 TMP: {현재체력}/{전체체력}
// 표시 대상은 GameFlow 가 SetMonster() 로 지정한 '현재 몬스터' 기준이다.
public class InfoUI : MonoBehaviour
{
    [Header("정보 이미지")]
    [Tooltip("몬스터가 현재 있을 때 활성화되는 정보 RawImage")]
    [SerializeField] private RawImage infoImage;

    [Header("체력")]
    [Tooltip("몬스터 체력에 맞춰 조절되는 슬라이더")]
    [SerializeField] private Slider healthSlider;

    [Tooltip("체력 표시 TMP. 양식: {현재체력}/{전체체력}")]
    [SerializeField] private TMP_Text healthText;

    [Header("이름")]
    [Tooltip("몬스터 이름 표시 TMP")]
    [SerializeField] private TMP_Text nameText;

    private ICombatant monster;

    private void Awake()
    {
        SetVisible(false);
    }

    // 표시할 현재 전투 대상을 지정 (GameFlow 가 전투 시작 시 호출)
    public void SetMonster(ICombatant target)
    {
        monster = target;
    }

    private void LateUpdate()
    {
        // 체력이 0이거나 사망/없음이면 정보 비활성
        bool has = monster != null && !monster.IsDead && monster.CurrentHealth > 0;
        SetVisible(has);
        if (!has)
            return;

        if (nameText != null)
            nameText.text = monster.DisplayName;

        if (healthText != null)
            healthText.text = $"{monster.CurrentHealth}/{monster.MaxHealth}";

        if (healthSlider != null)
        {
            healthSlider.maxValue = monster.MaxHealth;
            healthSlider.value = monster.CurrentHealth;
        }
    }

    // 정보 UI 요소들을 일괄 표시/숨김
    private void SetVisible(bool visible)
    {
        Toggle(infoImage != null ? infoImage.gameObject : null, visible);
        Toggle(healthSlider != null ? healthSlider.gameObject : null, visible);
        Toggle(healthText != null ? healthText.gameObject : null, visible);
        Toggle(nameText != null ? nameText.gameObject : null, visible);
    }

    private static void Toggle(GameObject go, bool visible)
    {
        if (go != null && go.activeSelf != visible)
            go.SetActive(visible);
    }
}
