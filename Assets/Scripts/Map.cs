using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 스폰되는 몬스터와 함께 배경(맵) 오브젝트를 이동시켜 '플레이어가 앞으로 걸어가는' 느낌을 준다.
// - (스폰 지점 → 대기 지점) 쌍마다 랜덤 맵 프리팹을 하나 생성해 스폰→대기로 걸어 들어오게 한다.
//   1번 스폰-1번 대기, 2번 스폰-2번 대기 ... 순서대로 짝지어진다.
// - 몬스터가 죽어 다음 웨이브로 넘어가면, 직전 웨이브의 맵 오브젝트들은 앞으로 쭉 이동해 화면 밖에서 제거된다.
// SpawnFlow 가 몬스터를 스폰할 때마다 SpawnWave() 를 호출해 몬스터와 동기화한다.
public class Map : MonoBehaviour
{
    // 스폰 지점과 대기 지점을 한 쌍으로 묶는다. (1번 스폰-1번 대기 처럼)
    [System.Serializable]
    public class SpawnPair
    {
        [Tooltip("맵 오브젝트가 처음 생성되는 스폰 지점")]
        public Transform spawnPoint;

        [Tooltip("맵 오브젝트가 이동해 와 멈추는 대기 지점")]
        public Transform waitPoint;
    }

    [Header("스폰/대기 지점 쌍")]
    [Tooltip("1번 스폰-1번 대기, 2번 스폰-2번 대기 ... 순서대로 짝지어집니다. 각 쌍마다 맵 오브젝트가 하나씩 생성됩니다.")]
    [SerializeField] private SpawnPair[] points;

    [Header("랜덤 맵 오브젝트")]
    [Tooltip("생성할 맵 오브젝트 프리팹 후보. 각 쌍마다 무작위로 하나가 선택됩니다.")]
    [SerializeField] private GameObject[] mapPrefabs;

    [Header("이동 설정")]
    [Tooltip("스폰 → 대기 로 걸어 들어오는 데 걸리는 기본 시간(초). SpawnFlow 가 SpawnWave(duration) 으로 호출하면 그 값이 우선되어 몬스터와 정확히 동기화됩니다. (단독 spawnOnStart 테스트 시에만 이 값 사용)")]
    [SerializeField] private float moveDuration = 2f;

    [Tooltip("몬스터가 죽으면 앞으로 쭉 이동하는 거리. 화면 밖으로 완전히 나갈 만큼 크게 잡으세요.")]
    [SerializeField] private float exitDistance = 20f;

    [Tooltip("앞으로 쭉 이동(퇴장)하는 데 걸리는 시간(초)")]
    [SerializeField] private float exitDuration = 1.5f;

    [Header("기타")]
    [Tooltip("게임 시작 시 첫 웨이브를 자동 생성. SpawnFlow 가 SpawnWave() 를 호출한다면 꺼두세요.")]
    [SerializeField] private bool spawnOnStart = false;

    // 화면 안에 들어와 있는(대기 중인) 현재 웨이브의 맵 오브젝트들
    private class WaveItem
    {
        public GameObject obj;
        public Vector3 forward;   // 앞으로(스폰→대기 방향) 퇴장할 방향
        public Coroutine walkIn;  // 걸어 들어오는 코루틴 (퇴장 시 중단용)
    }

    private readonly List<WaveItem> currentWave = new List<WaveItem>();

    private void Start()
    {
        if (spawnOnStart)
            SpawnWave();
    }

    // 기본(인스펙터) 이동 시간으로 새 웨이브 생성. (spawnOnStart 등 단독 사용용)
    public void SpawnWave()
    {
        SpawnWave(moveDuration);
    }

    // 새 웨이브 생성: 직전 웨이브는 앞으로 퇴장시키고, 각 쌍마다 랜덤 맵 오브젝트를 스폰→대기로 걸어 들어오게 한다.
    // walkDuration 은 몬스터의 등장 이동 시간과 동일한 값을 받아, 몬스터와 정확히 동기화한다.
    public void SpawnWave(float walkDuration)
    {
        // 직전 웨이브를 앞으로 쭉 보내 화면 밖에서 제거
        ExitCurrentWave();

        if (points == null || points.Length == 0)
            return;

        foreach (SpawnPair pair in points)
        {
            if (pair == null || pair.spawnPoint == null || pair.waitPoint == null)
                continue;

            GameObject prefab = PickPrefab();
            if (prefab == null)
                continue;

            GameObject obj = Instantiate(prefab, pair.spawnPoint.position, pair.spawnPoint.rotation);

            // 퇴장 방향 = 스폰 → 대기 방향(= 앞으로). 두 지점이 같으면 스폰 지점의 정면을 사용.
            Vector3 forward = pair.waitPoint.position - pair.spawnPoint.position;
            if (forward.sqrMagnitude < 0.0001f)
                forward = pair.spawnPoint.forward;
            forward.Normalize();

            WaveItem item = new WaveItem { obj = obj, forward = forward };
            item.walkIn = StartCoroutine(WalkIn(obj, pair.spawnPoint, pair.waitPoint, walkDuration));
            currentWave.Add(item);
        }
    }

    // 직전 웨이브 전체를 앞으로 쭉 이동시킨 뒤 제거하고, 목록은 비운다 (새 웨이브가 채운다).
    private void ExitCurrentWave()
    {
        if (currentWave.Count == 0)
            return;

        foreach (WaveItem item in currentWave)
        {
            if (item.obj == null)
                continue;

            // 아직 걸어 들어오는 중이면 멈추고 곧장 앞으로 내보낸다.
            if (item.walkIn != null)
                StopCoroutine(item.walkIn);

            StartCoroutine(ExitForward(item));
        }
        currentWave.Clear();
    }

    // 스폰 지점 → 대기 지점으로 이동 (몬스터의 등장 이동과 동일한 방식·동일한 시간)
    private IEnumerator WalkIn(GameObject obj, Transform from, Transform to, float duration)
    {
        Transform t = obj.transform;
        Vector3 fromPos = from.position;
        Vector3 toPos = to.position;
        Quaternion fromRot = from.rotation;
        Quaternion toRot = to.rotation;

        if (duration <= 0f)
        {
            t.position = toPos;
            t.rotation = toRot;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && obj != null)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / duration);
            t.position = Vector3.Lerp(fromPos, toPos, k);
            t.rotation = Quaternion.Slerp(fromRot, toRot, k);
            yield return null;
        }

        if (obj != null)
        {
            t.position = toPos;
            t.rotation = toRot;
        }
    }

    // 대기 위치에서 앞으로(forward 방향) exitDistance 만큼 쭉 이동한 뒤 화면 밖에서 제거
    private IEnumerator ExitForward(WaveItem item)
    {
        GameObject obj = item.obj;
        if (obj == null)
            yield break;

        Transform t = obj.transform;
        Vector3 startPos = t.position;
        Vector3 endPos = startPos + item.forward * exitDistance;

        if (exitDuration <= 0f)
        {
            Destroy(obj);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < exitDuration && obj != null)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / exitDuration);
            t.position = Vector3.Lerp(startPos, endPos, k);
            yield return null;
        }

        if (obj != null)
            Destroy(obj);
    }

    // null 이 아닌 후보 중 하나를 무작위로 선택
    private GameObject PickPrefab()
    {
        if (mapPrefabs == null || mapPrefabs.Length == 0)
            return null;

        int start = Random.Range(0, mapPrefabs.Length);
        for (int i = 0; i < mapPrefabs.Length; i++)
        {
            GameObject p = mapPrefabs[(start + i) % mapPrefabs.Length];
            if (p != null)
                return p;
        }
        return null;
    }
}
