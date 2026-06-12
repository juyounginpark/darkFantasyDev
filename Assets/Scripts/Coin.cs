using System;
using System.Collections;
using UnityEngine;
using TMPro;

// 플레이어가 가진 코인을 관리하고 TMP UI 로 표시한다.
// 코인 획득/소모는 Add() / TrySpend() 로 처리한다.
public class Coin : MonoBehaviour
{
    [Header("표시")]
    [Tooltip("코인 수를 표시할 TMP 텍스트")]
    [SerializeField] private TMP_Text coinText;

    [Tooltip("표시 양식. {0} 자리에 코인 수가 들어갑니다.")]
    [SerializeField] private string format = "{0}";

    [Tooltip("숫자가 한 칸 오르내리는 간격(초). 작을수록 빠르게 굴러갑니다.")]
    [SerializeField] private float countStepInterval = 0.04f;

    [Tooltip("카운트 애니메이션 최대 시간(초). 한 번에 많이 변하면 1칸씩이 아니라 더 큰 단위로 점프해 이 시간 안에 끝냅니다.")]
    [SerializeField] private float maxCountDuration = 0.8f;

    [Header("초기값")]
    [Tooltip("시작 시 가지고 있는 코인 수")]
    [SerializeField] private int startingCoins = 0;

    [Header("획득 연출")]
    [Tooltip("획득 위치에서 생성되어 앵커로 날아갈 코인 프리팹. 비우면 연출 없이 즉시 합산됩니다.")]
    [SerializeField] private GameObject coinPrefab;

    [Tooltip("코인이 출발하는 시작 앵커(선택). 할당하면 몬스터/체스트 위치 대신 이 지점에서 코인이 생성됩니다.")]
    [SerializeField] private Transform coinStartAnchor;

    [Tooltip("코인들이 모여드는 목표 지점(보통 코인 UI/지갑 근처). 비우면 연출 없이 즉시 합산됩니다.")]
    [SerializeField] private Transform coinAnchor;

    [Tooltip("한 번에 보여줄 최대 코인 개수. 획득량이 더 많으면 이 개수에 금액을 나눠 담습니다.")]
    [Min(1)]
    [SerializeField] private int maxVisualCoins = 12;

    [Tooltip("코인이 하나씩 생성되는 간격(초)")]
    [SerializeField] private float spawnInterval = 0.08f;

    [Tooltip("코인 하나가 앵커까지 날아가는 시간(초)")]
    [SerializeField] private float flyDuration = 0.6f;

    [Tooltip("생성 위치 주변으로 흩뿌리는 반경 (코인이 겹치지 않게)")]
    [SerializeField] private float scatterRadius = 0.3f;

    [Tooltip("코인 출발 위치 보정 오프셋(월드). 프리팹 피벗이 코인 중심과 어긋날 때 여기서 맞춥니다. 예: 바닥에서 띄우려면 Y를 올림.")]
    [SerializeField] private Vector3 coinSpawnOffset = Vector3.zero;

    private int coins;

    // 화면에 실제로 표시 중인 값(카운트 애니메이션용). coins 를 향해 1칸씩 따라간다.
    private int displayedCoins;
    private Coroutine countRoutine;

    // 현재 코인 수가 바뀔 때 발생 (상점/UI 등에서 구독)
    public event Action<int> Changed;

    // 현재 코인 수
    public int Count => coins;

    private void Awake()
    {
        coins = Mathf.Max(startingCoins, 0);
        displayedCoins = coins;
        UpdateText();
    }

    // 코인을 획득 (amount 만큼 즉시 증가). 음수는 무시.
    public void Add(int amount)
    {
        if (amount <= 0)
            return;

        coins += amount;
        OnChanged();
    }

    // 시작 앵커 → 코인 앵커로 코인들을 하나씩 날린다. startDelay 초 뒤 연출이 시작된다. (체스트=3초)
    // 연출이 모두 끝나면 onComplete 를 호출한다. (호출 측이 이때 게임을 진행시킨다)
    public void AddAt(int amount, Vector3 sourcePosition, float startDelay = 0f, Action onComplete = null)
    {
        if (amount <= 0)
        {
            onComplete?.Invoke();
            return;
        }

        // 프리팹/앵커가 없으면 연출 없이 즉시 합산하고 바로 진행 (폴백)
        if (coinPrefab == null || coinAnchor == null)
        {
            Add(amount);
            onComplete?.Invoke();
            return;
        }

        StartCoroutine(SpawnCoinsRoutine(amount, sourcePosition, startDelay, onComplete));
    }

    // startDelay 대기 후, 금액을 합산하고(획득 보장) 시각용 코인을 하나씩 생성해 앵커로 날린다.
    // 마지막 코인이 도착해 연출이 끝나면 onComplete 를 호출한다.
    private IEnumerator SpawnCoinsRoutine(int amount, Vector3 source, float startDelay, Action onComplete)
    {
        if (startDelay > 0f)
            yield return new WaitForSeconds(startDelay);

        // 연출 도착 여부와 무관하게 여기서 실제 획득을 확정한다. (코인은 순수 시각 효과)
        Add(amount);

        // 시작 앵커가 할당돼 있으면 그 위치에서 출발, 비어 있으면 획득 위치(죽은 상자/몬스터 자리)에서 출발
        // coinSpawnOffset 으로 프리팹 피벗 어긋남 등을 보정한다.
        Vector3 origin = (coinStartAnchor != null ? coinStartAnchor.position : source) + coinSpawnOffset;

        int n = Mathf.Clamp(amount, 1, maxVisualCoins);
        for (int i = 0; i < n; i++)
        {
            Vector3 spawnPos = origin + UnityEngine.Random.insideUnitSphere * scatterRadius;
            GameObject coinObj = Instantiate(coinPrefab, spawnPos, coinPrefab.transform.rotation);
            StartCoroutine(FlyCoinRoutine(coinObj, spawnPos));

            if (spawnInterval > 0f)
                yield return new WaitForSeconds(spawnInterval);
        }

        // 마지막으로 생성된 코인이 앵커에 도착할 때까지 기다린 뒤 게임 진행 알림
        yield return new WaitForSeconds(flyDuration);
        onComplete?.Invoke();
    }

    // 시각용 코인 하나를 시작 위치 → 앵커로 직선으로 이동시키고, 도착하면 제거. (회전 없음, 합산도 하지 않음)
    private IEnumerator FlyCoinRoutine(GameObject coinObj, Vector3 start)
    {
        if (coinObj == null)
            yield break;

        Transform t = coinObj.transform;
        float dur = Mathf.Max(flyDuration, 0.0001f);

        float elapsed = 0f;
        while (elapsed < dur)
        {
            if (coinObj == null)
                yield break;

            // 앵커가 사라졌으면 코인만 정리 (획득은 이미 확정됨)
            if (coinAnchor == null)
            {
                Destroy(coinObj);
                yield break;
            }

            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / dur);

            // 앵커 방향을 따라 곧장 직선 이동 (앵커 실시간 추적)
            t.position = Vector3.Lerp(start, coinAnchor.position, k);

            yield return null;
        }

        // 앵커 도착 → 코인 획득 소리
        SoundManager.Instance?.PlayCoin();

        if (coinObj != null)
            Destroy(coinObj);
    }

    // 코인이 충분하면 amount 만큼 소모하고 true, 부족하면 아무 것도 하지 않고 false.
    public bool TrySpend(int amount)
    {
        if (amount <= 0)
            return true;
        if (coins < amount)
            return false;

        coins -= amount;
        OnChanged();
        return true;
    }

    // 코인 수를 직접 지정 (리셋 등에 사용). 음수는 0으로 보정. (애니메이션 없이 즉시 반영)
    public void SetCoins(int amount)
    {
        coins = Mathf.Max(amount, 0);
        OnChanged(false);
    }

    private void OnChanged(bool animate = true)
    {
        // 실제 값 변경은 즉시 알린다. (표시 숫자만 애니메이션으로 따라간다)
        Changed?.Invoke(coins);

        if (!animate)
        {
            // 즉시 반영 (리셋 등)
            if (countRoutine != null)
            {
                StopCoroutine(countRoutine);
                countRoutine = null;
            }
            displayedCoins = coins;
            UpdateText();
            return;
        }

        // 표시 숫자를 coins 까지 1칸씩 굴린다. 이미 돌고 있으면 새 목표(coins)를 그대로 따라간다.
        if (countRoutine == null)
            countRoutine = StartCoroutine(CountRoutine());
    }

    // 표시 숫자(displayedCoins)를 coins 값까지 1칸씩(많이 남으면 더 큰 단위로) 올리거나 내린다.
    private IEnumerator CountRoutine()
    {
        while (displayedCoins != coins)
        {
            int diff = coins - displayedCoins;

            // 기본은 1칸. 남은 양이 많아 maxCountDuration 을 넘길 것 같으면 더 큰 단위로 점프.
            int step = diff > 0 ? 1 : -1;
            int remaining = Mathf.Abs(diff);
            int maxSteps = Mathf.Max(1, Mathf.FloorToInt(maxCountDuration / Mathf.Max(countStepInterval, 0.0001f)));
            if (remaining > maxSteps)
                step = diff / maxSteps; // 부호 유지한 채 큰 단위로

            displayedCoins += step;
            UpdateText();

            if (countStepInterval > 0f)
                yield return new WaitForSeconds(countStepInterval);
            else
                yield return null;
        }

        displayedCoins = coins;
        UpdateText();
        countRoutine = null;
    }

    private void UpdateText()
    {
        if (coinText != null)
            coinText.text = string.Format(format, displayedCoins);
    }
}
