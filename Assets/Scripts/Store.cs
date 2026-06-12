using System;
using UnityEngine;

// 몬스터처럼 스폰되어 대기 지점으로 걸어온 뒤, 도착하면 상점 패널을 띄우는 상점.
// SpawnFlow 의 몬스터 목록에 넣어 스폰하면, 대기 지점 도착 시 GameFlow.StartBattle → StartCombat() 이 호출되고
// 그 시점에 상점 패널을 켠다. 상점은 공격/피격/처치 카운트를 하지 않는다.
// 닫기 버튼에서 Close() 를 호출하면 패널을 끄고 다음 스폰으로 진행한다.
public class Store : MonoBehaviour, ICombatant
{
    [Header("정보")]
    [Tooltip("InfoUI 등에서 쓰는 이름 (상점은 체력바를 표시하지 않음)")]
    [SerializeField] private string displayName = "상점";

    [Header("상점 UI")]
    [Tooltip("도착 시 열 상점 UI. 비우면 씬에서 자동으로 찾습니다. (StoreUI 는 씬에 지속되는 오브젝트에 두어 가격이 유지되게 하세요)")]
    [SerializeField] private StoreUI storeUI;

    [Header("상점 종료 후 전환")]
    [Tooltip("상점을 닫으면 활성화할 Monster (프리팹에서 기본 비활성으로 두세요). 비우면 같은 오브젝트에서 찾습니다. 없으면 상점은 그냥 사라집니다.")]
    [SerializeField] private Monster monster;

    [Tooltip("전환된 Monster 전투를 시작시킬 GameFlow. 비우면 자동으로 찾습니다.")]
    [SerializeField] private GameFlow gameFlow;

    // 상점이 닫혀 다음으로 진행되는 순간 발생. SpawnFlow(다음 스폰)가 구독한다.
    public event Action<ICombatant> Defeated;

    // ---- ICombatant ----
    public string DisplayName => displayName;
    public int CurrentHealth => 0;        // 0 → InfoUI 가 체력바를 표시하지 않음
    public int MaxHealth => 0;
    public float HealthNormalized => 0f;
    public bool IsDead => closed;
    public Transform Transform => transform;
    public bool HandlesOwnDeath => true;  // 랜턴 흡수 궤도 사용 안 함 (스스로 제거)
    public bool CountsAsKill => false;     // '흡수한 적' 카운트/사운드 제외

    private bool closed;

    private void Awake()
    {
        if (monster == null)
            monster = GetComponent<Monster>();
        if (gameFlow == null)
            gameFlow = FindObjectOfType<GameFlow>();
    }

    // 상점은 전투 컨텍스트가 필요 없다.
    public void Configure(Transform player, Guard guard, GameUi ui) { }

    // 대기 지점 도착 시 호출됨 → 상점 UI 를 연다
    public void StartCombat()
    {
        // StoreUI 가 비활성 패널 위에 있을 수 있으므로 비활성 오브젝트까지 포함해 찾는다.
        if (storeUI == null)
            storeUI = FindObjectOfType<StoreUI>(true);

        if (storeUI != null)
            storeUI.Open(this);
        else
            Debug.LogWarning($"[Store] {name}: StoreUI 를 찾지 못했습니다. 씬에 StoreUI 를 두거나 인스펙터에 할당하세요.", this);
    }

    // 상점은 공격받지 않는다.
    public void TakeDamage(int amount) { }

    // 상점 종료(나가기): 몬스터가 있으면 몬스터로 전환, 없으면 그냥 다음 스폰으로 진행. (StoreUI 의 나가기 버튼이 호출)
    public void Close()
    {
        if (closed)
            return;
        closed = true;

        // 같은 오브젝트의 Monster 로 전환: 몬스터 스크립트 활성화 → 전투 시작, 상점 스크립트 비활성화.
        if (monster != null)
        {
            monster.enabled = true;
            // 전환된 몬스터가 죽으면 Store 의 Defeated 를 발생시켜 SpawnFlow 가 다음을 스폰하게 한다.
            monster.Defeated += OnMonsterDefeatedForward;

            if (gameFlow != null)
                gameFlow.StartBattle(monster); // 플레이어 공격 대상 지정 + InfoUI + 전투 시작
            else
                Debug.LogWarning($"[Store] {name}: GameFlow 가 없어 몬스터 전투를 시작할 수 없습니다.", this);

            enabled = false; // 상점 스크립트 비활성화
            return;
        }

        // 몬스터가 없으면 그냥 다음 스폰으로 진행 후 제거.
        Defeated?.Invoke(this);
        Destroy(gameObject);
    }

    // 전환된 몬스터가 처치되면 → Store 의 Defeated 를 발생시켜 SpawnFlow 가 다음을 스폰.
    // (몬스터 자신의 처치 연출/카운트는 GameFlow 가 monster.Defeated 로 별도 처리)
    private void OnMonsterDefeatedForward(ICombatant defeatedMonster)
    {
        monster.Defeated -= OnMonsterDefeatedForward;
        Defeated?.Invoke(this);
    }
}
