using System.Collections;
using UnityEngine;
using TMPro;

// 체력을 HP 비율에 따라 4단계(lv1~lv4)로 나눠, 각 구간에 맞는 하트 오브젝트만 활성화하는 컴포넌트.
// 기본 체력은 100이며, 체력이 변할 때마다 현재 구간의 오브젝트만 SetActive(true), 나머지는 SetActive(false).
//   lv1: 75% 초과   (체력 많음)
//   lv2: 50% 초과 ~ 75%
//   lv3: 25% 초과 ~ 50%
//   lv4: 0 ~ 25%    (체력 적음)
public class Heart : MonoBehaviour
{
    [Header("체력")]
    [Tooltip("최대 체력 (기본 100)")]
    [SerializeField] private int maxHealth = 100;

    [Tooltip("현재 HP를 표시할 TMP 텍스트")]
    [SerializeField] private TMP_Text hpText;

    [Tooltip("HP 표시 형식. {0} 자리에 현재 HP 값이 들어간다.")]
    [SerializeField] private string hpFormat = "{0}";

    [Header("레벨별 하트 오브젝트 (lv1=체력 많음 ~ lv4=체력 적음)")]
    [Tooltip("체력 75~100% 구간에 켜질 하트 오브젝트 (체력 가장 많음)")]
    [SerializeField] private GameObject lv1Prefab;

    [Tooltip("체력 50~75% 구간에 켜질 하트 오브젝트")]
    [SerializeField] private GameObject lv2Prefab;

    [Tooltip("체력 25~50% 구간에 켜질 하트 오브젝트")]
    [SerializeField] private GameObject lv3Prefab;

    [Tooltip("체력 0~25% 구간에 켜질 하트 오브젝트 (체력 가장 적음)")]
    [SerializeField] private GameObject lv4Prefab;

    [Header("연출")]
    [Tooltip("HP 숫자가 1씩 바뀌는 간격(초). 작을수록 빠르게 카운트.")]
    [SerializeField] private float hpCountStepDelay = 0.03f;

    // lv1~lv4 하트 오브젝트를 인덱스(0~3)로 다루기 위한 배열
    private GameObject[] levelObjects;

    // 현재 체력 / 현재 켜져 있는 레벨(1~4, 아직 없으면 -1)
    private int currentHealth;
    private int currentLevel = -1;

    // 텍스트에 표시 중인 HP(실제 HP로 1씩 따라간다) + 카운트 코루틴 + 현재 활성 하트의 애니메이터
    private int displayedHealth;
    private Coroutine hpCountRoutine;
    private HeartAnimator activeAnimator;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => currentHealth <= 0;

    // 체력 비율 (0~1)
    public float HealthRatio => maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;

    // 현재 레벨 (1~4)
    public int CurrentLevel => currentLevel;

    private void Awake()
    {
        levelObjects = new[] { lv1Prefab, lv2Prefab, lv3Prefab, lv4Prefab };

        currentHealth = maxHealth;
        displayedHealth = maxHealth; // 시작은 애니메이션 없이 바로 표시
        RefreshLevel();
        UpdateHpUI();
    }

    // 체력을 직접 지정 (0~최대치로 클램프 후 갱신)
    public void SetHealth(int value)
    {
        currentHealth = Mathf.Clamp(value, 0, maxHealth);
        RefreshLevel();

        // HP 숫자가 1씩 실제 값으로 따라가는 카운트 애니메이션 시작
        if (hpCountRoutine == null && displayedHealth != currentHealth)
            hpCountRoutine = StartCoroutine(AnimateHpCount());
    }

    // 피해를 받아 체력 감소 + 피격 펀치 연출
    public void TakeDamage(int amount)
    {
        SetHealth(currentHealth - amount);

        if (amount > 0)
            TriggerHitPop();
    }

    // 체력 회복
    public void Heal(int amount)
    {
        SetHealth(currentHealth + amount);
    }

    // 현재 체력 비율에 맞는 구간을 구해, 레벨이 바뀌었으면 해당 하트만 켜고 나머지는 끈다.
    private void RefreshLevel()
    {
        int level = LevelFromRatio(HealthRatio);
        if (level == currentLevel)
            return; // 같은 구간이면 그대로 둔다

        currentLevel = level;

        // 해당 레벨(level-1)만 활성화, 나머지는 비활성화
        for (int i = 0; i < levelObjects.Length; i++)
        {
            if (levelObjects[i] != null)
                levelObjects[i].SetActive(i == level - 1);
        }

        // 현재 활성 하트의 애니메이터를 기억 (피격 펀치 호출용)
        GameObject active = levelObjects[level - 1];
        activeAnimator = active != null ? active.GetComponent<HeartAnimator>() : null;
    }

    // 표시 중인 HP를 실제 HP로 1씩 따라가게 한다.
    private IEnumerator AnimateHpCount()
    {
        WaitForSeconds wait = new WaitForSeconds(Mathf.Max(hpCountStepDelay, 0f));
        while (displayedHealth != currentHealth)
        {
            displayedHealth += currentHealth > displayedHealth ? 1 : -1;
            UpdateHpUI();
            yield return wait;
        }
        hpCountRoutine = null;
    }

    // 표시 중인 HP를 TMP 텍스트에 표시. {0} 자리에 값이 들어간다.
    private void UpdateHpUI()
    {
        if (hpText == null)
            return;

        hpText.text = string.Format(hpFormat, displayedHealth);
    }

    // 피격 시 활성 하트의 애니메이터에 펀치를 요청한다. (자전/펄스와 동시에 적용됨)
    private void TriggerHitPop()
    {
        if (activeAnimator != null)
            activeAnimator.Punch();
    }

    // 0~1 비율을 1~4 레벨로 4등분. 체력이 높을수록 낮은 레벨(lv1=체력 많음).
    private int LevelFromRatio(float ratio)
    {
        if (ratio > 0.75f) return 1;
        if (ratio > 0.5f) return 2;
        if (ratio > 0.25f) return 3;
        return 4;
    }
}
