using System.Collections;
using UnityEngine;

// 게임을 시작하면 몬스터를 '스폰 장소'에서 생성해 '대기(wait) 장소'로 이동시키고,
// 도착하면 GameFlow 에 전투 시작을 요청한다.
// 인스펙터에서 몬스터 프리팹 / 스폰 장소 / 대기 장소 Transform 을 할당하세요.
public class SpawnFlow : MonoBehaviour
{
    // 스폰 후보 한 마리에 대한 정보. 인스펙터에서 이름/프리팹/나올 확률을 지정한다.
    [System.Serializable]
    public class MonsterEntry
    {
        [Tooltip("구분용 이름. (선택, 기능에는 영향 없음)")]
        public string name;

        [Tooltip("스폰할 몬스터 프리팹. (Monster 컴포넌트 권장)")]
        public GameObject prefab;

        [Tooltip("이 몬스터가 뽑힐 가중치(확률). 전체 합 대비 비율로 선택됩니다. 0 이하면 뽑히지 않습니다.")]
        [Min(0f)]
        public float probability = 1f;

        [Tooltip("[디버그] 체크하면 확률을 무시하고 이 몬스터만 스폰됩니다. (여러 개 체크 시 그 중에서만 무작위)")]
        public bool debug = false;
    }

    [Header("몬스터 프리팹")]
    [Tooltip("스폰할 몬스터 후보들. 각 원소의 확률(가중치)에 비례해 무작위로 한 마리가 선택됩니다.")]
    [SerializeField] private MonsterEntry[] monsters;

    [Header("스폰 위치")]
    [Tooltip("몬스터가 처음 생성되는 스폰 장소(Transform).")]
    [SerializeField] private Transform spawnPoint;

    [Tooltip("스폰 후 몬스터가 이동해 와 전투를 벌일 대기(wait) 장소(Transform).")]
    [SerializeField] private Transform waitPoint;

    [Header("전투")]
    [Tooltip("도착 후 전투를 시작시킬 GameFlow. 비우면 씬에서 자동으로 찾습니다.")]
    [SerializeField] private GameFlow gameFlow;

    [Header("맵(배경)")]
    [Tooltip("몬스터와 함께 이동하는 배경 맵(선택). 스폰할 때마다 새 웨이브가 같이 걸어 들어오고, 다음 스폰 시 직전 맵은 앞으로 퇴장합니다.")]
    [SerializeField] private Map map;

    [Header("스폰 설정")]
    [Tooltip("게임 시작 시 자동으로 스폰을 시작합니다.")]
    [SerializeField] private bool spawnOnStart = true;

    [Tooltip("스폰 장소 → 대기 장소로 쭉 이동하는 데 걸리는 시간(초). 이동이 끝나면 전투가 시작됩니다.")]
    [SerializeField] private float moveDuration = 2f;

    private void Awake()
    {
        if (gameFlow == null)
            gameFlow = FindObjectOfType<GameFlow>();
    }

    private void Start()
    {
        if (spawnOnStart)
            Spawn();
    }

    // 몬스터를 스폰 장소에 생성하고, 등장(이동) 코루틴을 시작
    public GameObject Spawn()
    {
        GameObject prefab = PickMonsterPrefab();
        if (prefab == null)
        {
            Debug.LogError($"[SpawnFlow] {name}: 스폰할 수 있는 몬스터가 없습니다. 인스펙터에서 몬스터 목록에 프리팹을 할당하고 확률을 0보다 크게 설정하세요.", this);
            return null;
        }

        if (spawnPoint == null || waitPoint == null)
        {
            Debug.LogError($"[SpawnFlow] {name}: 스폰 장소/대기 장소 Transform 이 할당되지 않았습니다.", this);
            return null;
        }

        GameObject monster = Instantiate(prefab, spawnPoint.position, spawnPoint.rotation);
        SoundManager.Instance?.PlayMonsterSpawn();

        // 배경 맵도 몬스터와 함께 새 웨이브를 걸어 들이고, 직전 웨이브는 앞으로 퇴장시킨다.
        // 몬스터와 동일한 moveDuration 을 넘겨, 같은 프레임·같은 시간으로 정확히 동기화한다.
        if (map != null)
            map.SpawnWave(moveDuration);

        // 한 프리팹에 여러 ICombatant(예: Store + Monster)가 공존할 수 있으므로,
        // 활성화(enabled)된 컴포넌트를 우선 선택한다. (Monster 를 비활성으로 두면 Store 가 선택됨)
        ICombatant combatant = GetActiveCombatant(monster);
        if (combatant != null)
            combatant.Defeated += OnMonsterDefeated; // 처치/종료되어 사라지는 순간 다음 스폰

        StartCoroutine(EnterRoutine(monster, combatant));
        return monster;
    }

    // 활성화된 ICombatant 를 우선 반환 (없으면 첫 번째). Store/Monster 공존 프리팹 대응.
    private ICombatant GetActiveCombatant(GameObject go)
    {
        ICombatant[] all = go.GetComponents<ICombatant>();
        foreach (ICombatant c in all)
        {
            if (c is Behaviour b && b.enabled)
                return c;
        }
        return all.Length > 0 ? all[0] : null;
    }

    // 대상이 처치되어 사라지는 순간 호출 → (전리품이 나와 있으면 사라진 뒤) 다음 몬스터를 스폰
    // = 전리품이 사라지고 나서 플레이어가 다음 적으로 걸어가는 느낌
    private void OnMonsterDefeated(ICombatant combatant)
    {
        if (BootyManager.Instance != null)
            BootyManager.Instance.WhenBootyDone(() => Spawn());
        else
            Spawn();
    }

    // 확률(가중치)에 비례해 몬스터 후보 중 하나의 프리팹을 무작위로 선택
    private GameObject PickMonsterPrefab()
    {
        if (monsters == null || monsters.Length == 0)
            return null;

        // [디버그] 디버그 체크된 항목이 있으면 확률을 무시하고 그 항목들 중에서만 선택
        int debugCount = 0;
        foreach (MonsterEntry entry in monsters)
            if (entry != null && entry.prefab != null && entry.debug)
                debugCount++;

        if (debugCount > 0)
        {
            int pick = Random.Range(0, debugCount);
            int seen = 0;
            foreach (MonsterEntry entry in monsters)
            {
                if (entry == null || entry.prefab == null || !entry.debug)
                    continue;
                if (seen == pick)
                    return entry.prefab;
                seen++;
            }
        }

        // 유효한 후보들의 확률 합 계산
        float totalWeight = 0f;
        foreach (MonsterEntry entry in monsters)
        {
            if (entry != null && entry.prefab != null && entry.probability > 0f)
                totalWeight += entry.probability;
        }

        if (totalWeight <= 0f)
            return null;

        // [0, totalWeight) 구간에서 뽑아 누적합으로 후보 결정
        float roll = Random.value * totalWeight;
        float cumulative = 0f;
        foreach (MonsterEntry entry in monsters)
        {
            if (entry == null || entry.prefab == null || entry.probability <= 0f)
                continue;

            cumulative += entry.probability;
            if (roll < cumulative)
                return entry.prefab;
        }

        // 부동소수 오차 대비: 마지막 유효 후보 반환
        for (int i = monsters.Length - 1; i >= 0; i--)
        {
            if (monsters[i] != null && monsters[i].prefab != null && monsters[i].probability > 0f)
                return monsters[i].prefab;
        }
        return null;
    }

    // 스폰 장소 → 대기 장소로 이동 → 도착하면 GameFlow 에 전투 시작 요청
    private IEnumerator EnterRoutine(GameObject monster, ICombatant monsterComp)
    {
        Transform t = monster.transform;

        Vector3 from = t.position;
        Vector3 to = waitPoint.position;

        if (moveDuration <= 0f)
        {
            t.position = to;
            t.rotation = waitPoint.rotation;
        }
        else
        {
            // 몬스터가 다가오는 동안 = 플레이어가 걸어가는 동안: 카메라에 걷기 흔들림
            if (gameFlow != null)
                gameFlow.PlayWalk(moveDuration);

            float elapsed = 0f;
            while (elapsed < moveDuration && monster != null)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / moveDuration);
                t.position = Vector3.Lerp(from, to, k);
                t.rotation = Quaternion.Slerp(t.rotation, waitPoint.rotation, k);
                yield return null;
            }
            if (monster == null)
                yield break;

            t.position = to;
            t.rotation = waitPoint.rotation;
        }

        // 대기 지점 도착 → 스폰 사운드 중단
        SoundManager.Instance?.StopMonsterAction();

        if (monsterComp == null)
        {
            Debug.LogWarning($"[SpawnFlow] {name}: 스폰된 '{monster.name}' 에 ICombatant(Monster/Chest) 컴포넌트가 없습니다.", this);
            yield break;
        }

        if (gameFlow == null)
        {
            Debug.LogWarning($"[SpawnFlow] {name}: GameFlow 가 없어 전투를 시작할 수 없습니다.", this);
            yield break;
        }

        gameFlow.StartBattle(monsterComp);
    }
}
