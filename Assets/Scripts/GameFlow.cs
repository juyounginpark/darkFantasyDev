using System.Collections;
using UnityEngine;

// 전투의 흐름(시작/배선) + 처치 연출을 담당하는 컨트롤러.
// 플레이어 / 가드 / 공격 / UI / 랜턴 참조를 모아두고, 특정 몬스터를 대상으로 전투를 시작한다.
// 몬스터가 처치되면(Defeated) 활성 랜턴 주위를 돌며 빨려 들어가는 연출을 재생하고 파괴한다.
// - 스폰으로 등장하는 몬스터: SpawnFlow 가 도착 시 StartBattle() 을 호출
// - 씬에 미리 배치한 몬스터: sceneMonster 에 넣어두면 게임 시작과 동시에 전투를 건다
public class GameFlow : MonoBehaviour
{
    [Header("플레이어")]
    [Tooltip("몬스터가 공격할 플레이어 Transform.")]
    [SerializeField] private Transform player;

    [Tooltip("플레이어의 Guard 컴포넌트. 비우면 자동으로 찾습니다.")]
    [SerializeField] private Guard playerGuard;

    [Tooltip("몬스터를 공격 대상으로 지정할 플레이어의 Attack 컴포넌트.")]
    [SerializeField] private Attack playerAttack;

    [Header("UI")]
    [Tooltip("전투 연출(가드 성공 텍스트 / 데미지 패널 / 카메라 떨림). 비우면 자동으로 찾습니다.")]
    [SerializeField] private GameUi gameUi;

    [Tooltip("현재 몬스터 정보(이름/체력) 표시 UI. 비우면 자동으로 찾습니다.")]
    [SerializeField] private InfoUI infoUI;

    [Tooltip("처치(흡수)한 적 수 표시 UI. 비우면 자동으로 찾습니다.")]
    [SerializeField] private StatUI statUI;

    [Header("랜턴")]
    [Tooltip("처치된 몬스터가 빨려 들어갈 랜턴 2개. 처치 시점에 활성화된 쪽으로 들어갑니다.")]
    [SerializeField] private Transform lanternA;
    [SerializeField] private Transform lanternB;

    [Header("처치 연출")]
    [Tooltip("랜턴으로 빨려 들어가는 시간(초). 길수록 천천히 돈다.")]
    [SerializeField] private float deathDuration = 1.5f;

    [Tooltip("랜턴 주위를 도는 바퀴 수")]
    [SerializeField] private float deathOrbitTurns = 2f;

    [Tooltip("랜턴을 도는 최초 반지름 (시작 시점의 궤도 크기)")]
    [SerializeField] private float deathOrbitStartRadius = 2f;

    [Tooltip("랜턴을 도는 동안 유지할 높이(랜턴 기준). 양수면 랜턴보다 살짝 위에서 수평으로 돌다가 끝에서 랜턴으로 가라앉습니다.")]
    [SerializeField] private float deathOrbitHeight = 0.5f;

    [Tooltip("들어가는 동안 제자리 자전 속도(도/초)")]
    [SerializeField] private float deathSelfSpinSpeed = 360f;

    [Tooltip("돌기 시작 전, 제자리에서 확 줄어드는 목표 크기 비율 (0.5 = 50%)")]
    [SerializeField, Range(0f, 1f)] private float deathPreShrinkScale = 0.5f;

    [Tooltip("그 사전 축소에 걸리는 시간(초). 짧을수록 '확' 줄어든다.")]
    [SerializeField] private float deathPreShrinkTime = 0.12f;

    [Header("씬 배치 몬스터")]
    [Tooltip("게임 시작과 동시에 전투를 걸 씬 배치 몬스터(선택). 스폰만 사용한다면 비워두세요.")]
    [SerializeField] private Monster sceneMonster;

    private void Awake()
    {
        if (playerGuard == null && player != null)
            playerGuard = player.GetComponentInChildren<Guard>();
        if (playerGuard == null)
            playerGuard = FindObjectOfType<Guard>();
        if (gameUi == null)
            gameUi = FindObjectOfType<GameUi>();
        if (infoUI == null)
            infoUI = FindObjectOfType<InfoUI>();
        if (statUI == null)
            statUI = FindObjectOfType<StatUI>();

        if (player == null)
            Debug.LogWarning($"[GameFlow] {name}: Player 가 비어 있습니다. 몬스터가 공격할 대상이 없습니다.", this);
        if (playerGuard == null)
            Debug.LogWarning($"[GameFlow] {name}: Guard 를 찾지 못했습니다. 가드 성공 판정이 동작하지 않습니다.", this);
        if (gameUi == null)
            Debug.LogWarning($"[GameFlow] {name}: GameUi 를 찾지 못했습니다. 전투 연출이 표시되지 않습니다.", this);
    }

    private void Start()
    {
        if (sceneMonster != null)
            StartBattle(sceneMonster);
    }

    // 해당 대상(몬스터/상자 등)을 상대로 전투를 시작한다.
    // 플레이어 공격 대상 지정 → 대상에 전투 컨텍스트 주입 → 처치 연출 구독 → 전투 시작.
    public void StartBattle(ICombatant monster)
    {
        if (monster == null)
            return;

        if (playerAttack != null)
            playerAttack.SetTarget(monster);
        else
            Debug.LogWarning($"[GameFlow] {name}: playerAttack 이 비어 있어 플레이어가 몬스터를 공격 대상으로 잡지 못합니다.", this);

        monster.Configure(player, playerGuard, gameUi);
        monster.Defeated += OnMonsterDefeated;

        // 현재 몬스터 정보를 InfoUI 에 표시 (이름/체력)
        if (infoUI != null)
            infoUI.SetMonster(monster);

        monster.StartCombat();
    }

    // 몬스터 접근(=플레이어 전진) 동안 카메라에 걷기 흔들림을 준다. SpawnFlow 가 이동 구간에 호출.
    public void PlayWalk(float duration)
    {
        if (gameUi != null)
            gameUi.WalkBob(duration);
    }

    // 대상이 처치되면 처치 연출을 재생한다. (게임 진행용 다음 스폰은 SpawnFlow 가 별도로 처리)
    private void OnMonsterDefeated(ICombatant monster)
    {
        monster.Defeated -= OnMonsterDefeated;

        // 처치(흡수) 카운트 +1 (상점 등 처치 대상이 아니면 제외)
        if (monster.CountsAsKill)
        {
            if (statUI != null)
                statUI.AddKill();
            if (playerGuard != null)
                playerGuard.NotifyEnemyKilled(); // 처치 시 가드 게이지 충전
            SoundManager.Instance?.PlayAbsorb();
        }

        // 상자처럼 자체 흡수 연출을 가진 대상은 본인이 처리하므로 랜턴 흡수 궤도를 돌리지 않는다.
        if (!monster.HandlesOwnDeath)
            StartCoroutine(DeathRoutine(monster.Transform));
    }

    // 처치 연출: 활성 랜턴 주위를 (인스펙터로 정한 최초 반지름에서 시작해) 나선형으로 돌며 빨려 들어가고,
    // 동시에 제자리 자전 + 크기 0 축소. 랜턴 위치는 매 프레임 실시간 추적한다.
    private IEnumerator DeathRoutine(Transform t)
    {
        if (t == null)
            yield break;

        Transform lantern = ActiveLantern();
        Vector3 startScale = t.localScale;
        Vector3 orbitScale = startScale * deathPreShrinkScale; // 사전 축소 후 궤도 시작 크기(50%)
        float duration = Mathf.Max(deathDuration, 0.0001f);

        // 0) 빠른 사전 축소: 현재 자리에서 크기를 50%까지 확 줄이고 시작
        float pre = Mathf.Max(deathPreShrinkTime, 0f);
        if (pre > 0f)
        {
            float pe = 0f;
            while (pe < pre && t != null)
            {
                pe += Time.deltaTime;
                t.localScale = Vector3.Lerp(startScale, orbitScale, Mathf.Clamp01(pe / pre));
                t.Rotate(Vector3.up, deathSelfSpinSpeed * Time.deltaTime, Space.Self);
                yield return null;
            }
        }
        if (t == null)
            yield break;
        t.localScale = orbitScale;

        // 랜턴이 없으면 제자리에서 자전 + 축소만 (폴백)
        if (lantern == null)
        {
            float e = 0f;
            while (e < duration && t != null)
            {
                e += Time.deltaTime;
                t.localScale = orbitScale * (1f - Mathf.Clamp01(e / duration));
                t.Rotate(Vector3.up, deathSelfSpinSpeed * Time.deltaTime, Space.Self);
                yield return null;
            }
            if (t != null)
                Destroy(t.gameObject);
            yield break;
        }

        // 시작 각도/높이는 실제 위치 기준, 반경은 인스펙터 값으로 시작
        Vector3 flat = t.position - lantern.position;
        flat.y = 0f;
        float startAngle = flat.sqrMagnitude > 0.0001f ? Mathf.Atan2(flat.z, flat.x) : 0f;
        float startHeight = t.position.y - lantern.position.y;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (t == null)
                yield break;

            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / duration);

            Vector3 center = lantern.position; // 실시간 추적
            float angle = startAngle + deathOrbitTurns * Mathf.PI * 2f * k;
            float radius = deathOrbitStartRadius * (1f - k);

            // 높이: 앞부분에서 '랜턴보다 살짝 위(deathOrbitHeight)'로 올라와 수평으로 돌다가,
            //       끝부분에서 랜턴(0)으로 가라앉으며 들어간다. (아래에서 도는 느낌 제거)
            float rise = Mathf.Clamp01(k / 0.3f);          // 앞 30% 동안 궤도 높이로 상승
            float sink = Mathf.Clamp01((k - 0.7f) / 0.3f); // 뒤 30% 동안 랜턴으로 하강
            float orbitH = Mathf.Lerp(startHeight, deathOrbitHeight, rise);
            float height = Mathf.Lerp(orbitH, 0f, sink);

            Vector3 pos = center;
            pos.x += Mathf.Cos(angle) * radius;
            pos.z += Mathf.Sin(angle) * radius;
            pos.y += height;

            t.position = pos;
            t.localScale = orbitScale * (1f - k); // 50% → 0
            t.Rotate(Vector3.up, deathSelfSpinSpeed * Time.deltaTime, Space.Self); // 자전
            yield return null;
        }

        if (t != null)
        {
            t.position = lantern.position;
            t.localScale = Vector3.zero;
            Destroy(t.gameObject);
        }
    }

    // 처치 시점에 활성화된 랜턴을 고른다. (둘 다 비활성이면 A → B 순으로 폴백)
    private Transform ActiveLantern()
    {
        if (lanternA != null && lanternA.gameObject.activeInHierarchy)
            return lanternA;
        if (lanternB != null && lanternB.gameObject.activeInHierarchy)
            return lanternB;
        return lanternA != null ? lanternA : lanternB;
    }
}
