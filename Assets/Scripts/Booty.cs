using System.Collections;
using UnityEngine;

// 몬스터/체스트가 붙은 프리팹에 함께 붙이는 전리품 스크립트.
// - 몬스터가 처치되면(Monster.Defeated) 즉시
// - 체스트가 열리면(Chest 가 IsDead 가 된 뒤) chestDelay(기본 2초) 후
// 할당한 앵커 위치에 전리품 후보 중 하나를 확률(%)에 따라 생성한다. (확률 합은 100%로 자동 조정)
// 생성된 전리품은 호스트가 파괴돼도 살아남도록 부모 없이(월드) 생성되며,
// 스스로 lootLifetime(n)초 동안 회전한 뒤 사라진다.
[DisallowMultipleComponent]
public class Booty : MonoBehaviour
{
    // 전리품 후보 하나: 프리팹 + 획득 확률(%)
    [System.Serializable]
    public class LootEntry
    {
        [Tooltip("구분용 이름 (선택)")]
        public string name;

        [Tooltip("생성될 전리품 프리팹")]
        public GameObject prefab;

        [Tooltip("이 전리품이 뽑힐 확률(%). 전체 합이 100%가 되도록 자동 조정된다.")]
        [Range(0f, 100f)]
        public float probability = 0f;
    }

    [Header("전리품")]
    [Tooltip("전리품이 생성될 위치(앵커) Transform. (몬스터 처치 드랍에 사용)")]
    [SerializeField] private Transform anchor;

    [Tooltip("체스트에서 떨어질 때 사용할 별도 드랍 앵커. 비우면 일반 앵커/매니저 앵커를 사용한다.")]
    [SerializeField] private Transform chestAnchor;

    [Tooltip("전리품 후보들. 각 확률(%)에 따라 하나가 뽑혀 생성된다. 확률 합은 100%로 자동 조정된다.")]
    [SerializeField] private LootEntry[] loots;

    [Header("타이밍")]
    [Tooltip("체스트가 열린(애니메이션 시작) 뒤 전리품이 나오기까지의 지연(초)")]
    [SerializeField] private float chestDelay = 2f;

    [Tooltip("전리품이 회전하며 떠 있다가 사라지기까지의 시간(초) = n")]
    [SerializeField] private float lootLifetime = 3f;

    [Header("전리품 회전")]
    [Tooltip("전리품 회전 축 (기본 Y축)")]
    [SerializeField] private Vector3 lootRotationAxis = Vector3.up;

    [Tooltip("전리품 회전 속도 (초당 각도)")]
    [SerializeField] private float lootRotationSpeed = 90f;

    private Monster monster;
    private Chest chest;

    // 전리품을 이미 냈는지(또는 예약했는지) — 중복 생성 방지
    private bool done;

    // BootyManager 등 외부에서 드랍 앵커를 지정할 때 사용
    public void SetAnchor(Transform dropAnchor)
    {
        anchor = dropAnchor;
    }

    // 체스트 전용 드랍 앵커를 외부에서 지정할 때 사용
    public void SetChestAnchor(Transform dropAnchor)
    {
        chestAnchor = dropAnchor;
    }

    private void Awake()
    {
        monster = GetComponent<Monster>();
        chest = GetComponent<Chest>();

        // 몬스터 처치 시점에 전리품 생성
        if (monster != null)
            monster.Defeated += OnMonsterDefeated;
    }

    private void OnDestroy()
    {
        if (monster != null)
            monster.Defeated -= OnMonsterDefeated;
    }

    private void Update()
    {
        if (done || chest == null)
            return;

        // 체스트가 열리면(IsDead) chestDelay 후 전리품 생성 (체스트 전용 앵커 사용)
        if (chest.IsDead)
        {
            done = true;
            StartCoroutine(SpawnAfterDelay(chestDelay, true));
        }
    }

    private void OnMonsterDefeated(ICombatant combatant)
    {
        if (done)
            return;
        done = true;
        SpawnLoot(false);
    }

    private IEnumerator SpawnAfterDelay(float delay, bool fromChest)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);
        SpawnLoot(fromChest);
    }

    // 앵커 위치에 전리품 프리팹 하나를 확률에 따라 생성 (부모 없이 월드에 생성).
    // fromChest=true 면 체스트 전용 드랍 앵커를 우선 사용한다.
    private void SpawnLoot(bool fromChest)
    {
        GameObject prefab = PickLootPrefab();
        if (prefab == null)
            return;

        // 드랍 앵커 결정: 체스트면 체스트 앵커 → (없으면) 일반 앵커 순으로,
        // 개별 앵커가 없으면 BootyManager 의 공용 앵커를 사용한다.
        Transform dropAnchor = null;
        if (fromChest)
        {
            dropAnchor = chestAnchor;
            if (dropAnchor == null && BootyManager.Instance != null)
                dropAnchor = BootyManager.Instance.ChestDropAnchor;
        }
        if (dropAnchor == null)
            dropAnchor = anchor;
        if (dropAnchor == null && BootyManager.Instance != null)
            dropAnchor = BootyManager.Instance.DropAnchor;

        // 앵커가 있으면 위치와 회전을 모두 앵커에서 받아온다. 없으면 호스트 위치 + 프리팹 회전.
        Vector3 pos;
        Quaternion rot;
        if (dropAnchor != null)
        {
            pos = dropAnchor.position;
            rot = dropAnchor.rotation;
        }
        else
        {
            pos = transform.position;
            rot = prefab.transform.rotation;
        }

        GameObject loot = Instantiate(prefab, pos, rot);

        // 전리품이 나오는 동안은 다음 스폰(걷기)을 미루도록 매니저에 알린다.
        if (BootyManager.Instance != null)
            BootyManager.Instance.BootyStarted();

        // 전리품 스스로 회전하다 사라지게 한다 (호스트 파괴와 무관하게 동작).
        // 사라지는 순간: (체스트면) 정지된 열림 애니메이션을 재개시키고, 매니저에 알려 다음 스폰을 진행한다.
        BootyItem item = loot.AddComponent<BootyItem>();
        item.lifetime = lootLifetime;
        item.rotationAxis = lootRotationAxis;
        item.rotationSpeed = lootRotationSpeed;
        item.onDisappear = () =>
        {
            if (fromChest && chest != null)
                chest.ResumeOpen(); // 전리품 사라짐 → 체스트 닫힘 애니메이션 재개
            if (BootyManager.Instance != null)
                BootyManager.Instance.BootyEnded();
        };
    }

    // 확률(%)에 비례해 전리품 후보 중 하나의 프리팹을 무작위로 선택
    private GameObject PickLootPrefab()
    {
        if (loots == null || loots.Length == 0)
            return null;

        // 유효한 후보들의 확률 합
        float total = 0f;
        foreach (LootEntry e in loots)
            if (e != null && e.prefab != null && e.probability > 0f)
                total += e.probability;

        if (total <= 0f)
            return null;

        // [0, total) 구간에서 뽑아 누적합으로 후보 결정
        float roll = Random.value * total;
        float cumulative = 0f;
        foreach (LootEntry e in loots)
        {
            if (e == null || e.prefab == null || e.probability <= 0f)
                continue;

            cumulative += e.probability;
            if (roll < cumulative)
                return e.prefab;
        }

        // 부동소수 오차 대비: 마지막 유효 후보 반환
        for (int i = loots.Length - 1; i >= 0; i--)
            if (loots[i] != null && loots[i].prefab != null && loots[i].probability > 0f)
                return loots[i].prefab;

        return null;
    }

    // 인스펙터에서 확률을 수정할 때, 전체 합이 100%가 되도록 비례 조정한다.
    private void OnValidate()
    {
        if (loots == null || loots.Length == 0)
            return;

        float total = 0f;
        foreach (LootEntry e in loots)
        {
            if (e == null)
                continue;
            if (e.probability < 0f)
                e.probability = 0f;
            total += e.probability;
        }

        if (total <= 0f)
            return;

        // 합이 100이 아니면 모든 값을 같은 비율로 조정해 합을 100으로 맞춘다.
        if (Mathf.Abs(total - 100f) > 0.01f)
        {
            float scale = 100f / total;
            foreach (LootEntry e in loots)
                if (e != null)
                    e.probability *= scale;
        }
    }
}

// 생성된 전리품에 런타임으로 붙어, 등장 팝(10%→130%→100%) 후 일정 시간 회전하다 스스로 파괴되는 컴포넌트.
public class BootyItem : MonoBehaviour
{
    public float lifetime = 3f;
    public Vector3 rotationAxis = Vector3.up;
    public float rotationSpeed = 90f;

    // 수명이 다해 사라질 때 1회 호출되는 콜백 (다음 스폰 진행용)
    public System.Action onDisappear;

    // 등장 팝 연출: 기준 크기의 10% → 130% → 100%
    private const float StartScale = 0.1f;
    private const float OvershootScale = 1.3f;
    private const float FinalScale = 1f;

    [Tooltip("10% → 130% 으로 커지는 시간(초)")]
    public float popUpTime = 0.18f;

    [Tooltip("130% → 100% 으로 줄어드는 시간(초)")]
    public float popDownTime = 0.12f;

    private Vector3 baseScale;
    private float popElapsed;
    private float elapsed;
    private bool done;

    private void Awake()
    {
        baseScale = transform.localScale;
        transform.localScale = baseScale * StartScale; // 10%에서 시작
    }

    private void Update()
    {
        UpdateSpawnPop();

        // 회전
        if (rotationSpeed != 0f && rotationAxis != Vector3.zero)
            transform.Rotate(rotationAxis.normalized, rotationSpeed * Time.deltaTime, Space.World);

        // 수명 종료 → 사라짐
        elapsed += Time.deltaTime;
        if (!done && elapsed >= lifetime)
        {
            done = true;
            onDisappear?.Invoke();
            Destroy(gameObject);
        }
    }

    // 등장 팝: 10% → 130% → 100% 로 크기 보간
    private void UpdateSpawnPop()
    {
        float total = popUpTime + popDownTime;
        if (popElapsed >= total)
        {
            transform.localScale = baseScale * FinalScale;
            return;
        }

        popElapsed += Time.deltaTime;

        float mult;
        if (popElapsed < popUpTime)
        {
            float k = popUpTime > 0f ? popElapsed / popUpTime : 1f;
            mult = Mathf.SmoothStep(StartScale, OvershootScale, k);
        }
        else
        {
            float k = popDownTime > 0f ? (popElapsed - popUpTime) / popDownTime : 1f;
            mult = Mathf.SmoothStep(OvershootScale, FinalScale, k);
        }

        transform.localScale = baseScale * mult;
    }
}
