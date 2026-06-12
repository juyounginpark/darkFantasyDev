using System;
using System.Collections;
using UnityEngine;
using TMPro;

// 몬스터처럼 플레이어의 타격을 받지만(피격 연출 + 체력) 스스로는 공격하지 않는 보물 상자.
// 체력이 0이 되면 Animator 의 'isOpen' 파라미터를 켜 열리는 애니메이션을 재생하고,
// pauseOpenAfter(2초) 뒤 애니메이션을 정지(열린 채 유지) → 전리품이 사라지면 ResumeOpen 으로 재개(닫힘) → 흡수(Defeated)된다.
// Attack / GameFlow / SpawnFlow / InfoUI 는 ICombatant 를 통해 몬스터와 동일하게 다룬다.
public class Chest : MonoBehaviour, ICombatant
{
    [Header("정보")]
    [Tooltip("InfoUI 에 표시할 이름")]
    [SerializeField] private string displayName = "보물 상자";

    [Tooltip("이름을 표시할 TMP 텍스트 (선택)")]
    [SerializeField] private TMP_Text nameText;

    [Header("체력")]
    [SerializeField] private int maxHealth = 100;

    [Tooltip("체력을 표시할 TMP 텍스트 (선택)")]
    [SerializeField] private TMP_Text healthText;

    [Tooltip("체력 표시 형식. {0}=현재 체력, {1}=최대 체력")]
    [SerializeField] private string healthFormat = "{0}/{1}";

    [Tooltip("체력 가득일 때 색 (초록)")]
    [SerializeField] private Color healthFullColor = Color.green;

    [Tooltip("체력 0일 때 색 (빨강)")]
    [SerializeField] private Color healthEmptyColor = Color.red;

    [Header("피격 표시")]
    [Tooltip("머티리얼을 바꿀 렌더러. 비워두면 자식까지 자동으로 찾습니다.")]
    [SerializeField] private Renderer targetRenderer;

    [Tooltip("피격 시 잠깐 적용할 타격 머티리얼 (예: Red.mat)")]
    [SerializeField] private Material hitMaterial;

    [Tooltip("타격 머티리얼이 유지되는 시간(초)")]
    [SerializeField] private float flashDuration = 0.12f;

    [Header("피격 흔들림(좌우 까딱)")]
    [Tooltip("피격 시 좌우로 흔들리는 시간(초)")]
    [SerializeField] private float shakeDuration = 0.3f;

    [Tooltip("좌우로 기울어지는 최대 각도(도)")]
    [SerializeField] private float shakeAngle = 12f;

    [Tooltip("흔들림 동안 좌우로 까딱이는 횟수(진동수). 클수록 빠르게 떨림")]
    [SerializeField] private float shakeOscillations = 3f;

    [Tooltip("좌우로 기울이는 회전축(로컬). 보통 정면(Z) 축이 좌우로 까딱이게 됩니다.")]
    [SerializeField] private Vector3 shakeAxis = Vector3.forward;

    [Header("열림 / 흡수")]
    [Tooltip("열림 애니메이션을 재생할 Animator. 비우면 자동으로 찾습니다.")]
    [SerializeField] private Animator animator;

    [Tooltip("체력이 0이 되면 켜는 Animator Bool 파라미터 이름")]
    [SerializeField] private string openParameter = "isOpen";

    [Header("열림 정지 / 재개")]
    [Tooltip("열림 애니메이션 시작 후, 이 시간(초) 뒤에 애니메이션을 정지하고 열린 채 유지한다.")]
    [SerializeField] private float pauseOpenAfter = 2f;

    [Tooltip("정지 후 재개 신호(전리품 사라짐)가 없을 때 자동으로 재개되기까지의 최대 대기 시간(초). 전리품 수명보다 크게 두세요.")]
    [SerializeField] private float maxHoldOpen = 8f;

    [Tooltip("재개(닫힘) 애니메이션이 보이도록 기다린 뒤 흡수되기까지의 시간(초)")]
    [SerializeField] private float closeDuration = 1f;

    // 외부(Booty: 전리품 사라짐)에서 재개를 요청했는지
    private bool resumeRequested;

    [Header("획득 골드")]
    [Tooltip("흡수 시 지급할 골드를 더할 Coin. 비우면 씬에서 자동으로 찾습니다.")]
    [SerializeField] private Coin coin;

    [Tooltip("획득 골드 최저값 (이 값 이상)")]
    [Min(0)]
    [SerializeField] private int minGold = 5;

    [Tooltip("획득 골드 최고값 (이 값 이하). 최저~최고 사이에서 무작위로 지급됩니다.")]
    [Min(0)]
    [SerializeField] private int maxGold = 20;

    [Tooltip("흡수 시점부터 코인이 앵커로 날아가는 연출이 시작되기까지의 지연(초)")]
    [Min(0f)]
    [SerializeField] private float coinAnimDelay = 3f;

    // 처치(흡수)되는 순간 발생. GameFlow(흡수 카운트/사운드) / SpawnFlow(다음 스폰)가 구독한다.
    public event Action<ICombatant> Defeated;

    // ---- ICombatant 표시용 정보 ----
    public string DisplayName => displayName;
    public int CurrentHealth => Mathf.Max(currentHealth, 0);
    public int MaxHealth => maxHealth;
    public float HealthNormalized => maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
    public bool IsDead => dead;
    public Transform Transform => transform;
    // 상자는 흡수 연출(isOpen → 대기 → 파괴)을 스스로 처리한다. GameFlow 의 랜턴 흡수 궤도는 쓰지 않는다.
    public bool HandlesOwnDeath => true;
    public bool CountsAsKill => true;

    private GameUi gameUi;

    private int currentHealth;
    private bool dead;

    // 머티리얼 복원용
    private Material[] originalMaterials;
    private Coroutine flashRoutine;

    // 흔들림(좌우 까딱) 복원용
    private Quaternion homeLocalRotation;
    private Coroutine shakeRoutine;

    private int openParamHash;

    private void Awake()
    {
        currentHealth = maxHealth;
        homeLocalRotation = transform.localRotation;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        openParamHash = Animator.StringToHash(openParameter);

        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<Renderer>();
        if (targetRenderer != null)
            originalMaterials = targetRenderer.sharedMaterials;

        if (coin == null)
            coin = FindObjectOfType<Coin>();

        if (nameText != null)
            nameText.text = displayName;
        UpdateHealthUI();
    }

    // 체력 TMP 갱신: 현재/최대 표시 + 체력 비율에 따라 초록(가득)→빨강(0) 색 보간.
    private void UpdateHealthUI()
    {
        if (healthText == null)
            return;

        healthText.text = string.Format(healthFormat, Mathf.Max(currentHealth, 0), maxHealth);
        healthText.color = Color.Lerp(healthEmptyColor, healthFullColor, HealthNormalized);
    }

    // 상자는 공격하지 않으므로 전투 컨텍스트 중 UI(피격 카메라 흔들림)만 사용한다.
    public void Configure(Transform player, Guard guard, GameUi ui)
    {
        gameUi = ui;
    }

    // 상자는 공격 루프가 없다. (플레이어가 때리기 시작하면 그대로 피격만 받는다)
    public void StartCombat()
    {
    }

    // ---- 피격 처리 ----
    public void TakeDamage(int amount)
    {
        if (dead || currentHealth <= 0)
            return;

        currentHealth -= amount;
        UpdateHealthUI();

        Flash();
        Shake();
        if (gameUi != null)
            gameUi.ShakeHit();
        SoundManager.Instance?.PlayMonsterHit();

        if (currentHealth <= 0)
            Open();
    }

    // 체력이 0 → 열림 애니메이션 시작 → OpenSequence(정지 → 재개 → 닫힘 → 흡수)
    private void Open()
    {
        if (dead)
            return;
        dead = true;

        // 열리면(죽으면) 이름/체력 TMP 비활성화
        if (nameText != null)
            nameText.gameObject.SetActive(false);
        if (healthText != null)
            healthText.gameObject.SetActive(false);

        // 진행 중인 피격 연출 정리 (머티리얼/위치 원상복귀)
        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        if (shakeRoutine != null)
            StopCoroutine(shakeRoutine);
        if (targetRenderer != null && originalMaterials != null)
            targetRenderer.sharedMaterials = originalMaterials;
        transform.localRotation = homeLocalRotation;

        // 애니메이터 파라미터 isOpen 켜기 → 열리는 애니메이션 재생
        if (animator != null)
            animator.SetBool(openParamHash, true);

        StartCoroutine(OpenSequence());
    }

    // 외부(Booty)에서 호출: 정지된 열림 애니메이션을 재개시킨다. (전리품이 사라진 시점)
    public void ResumeOpen()
    {
        resumeRequested = true;
    }

    // 열림 → (2초 뒤) 정지 → (전리품 사라짐/최대 대기) 재개 → 닫힘 → 흡수
    private IEnumerator OpenSequence()
    {
        // 1) 열림 애니메이션 재생
        if (pauseOpenAfter > 0f)
            yield return new WaitForSeconds(pauseOpenAfter);

        // 2) 정지 (열린 채 유지)
        if (animator != null)
            animator.speed = 0f;

        // 3) 재개 신호(전리품 사라짐)를 기다린다. 신호가 없어도 maxHoldOpen 이 지나면 자동 재개.
        float waited = 0f;
        while (!resumeRequested && waited < maxHoldOpen)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        // 4) 애니메이션 재개 (닫힘)
        if (animator != null)
            animator.speed = 1f;

        // 5) 닫힘 애니메이션이 보이도록 대기 후 흡수
        if (closeDuration > 0f)
            yield return new WaitForSeconds(closeDuration);

        FinishAbsorb();
    }

    // 코인 연출이 끝난 뒤 호출: GameFlow(흡수 카운트/사운드) + SpawnFlow(다음 스폰)에 알리고 상자를 제거한다.
    // HandlesOwnDeath=true 이므로 GameFlow 는 랜턴 흡수 궤도를 돌리지 않고 카운트만 한다.
    private void FinishAbsorb()
    {
        Defeated?.Invoke(this);
        Destroy(gameObject);
    }

    // ---- 타격 머티리얼 번쩍 ----
    private void Flash()
    {
        if (targetRenderer == null || hitMaterial == null || originalMaterials == null)
            return;

        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        int count = originalMaterials.Length;
        Material[] hits = new Material[count];
        for (int i = 0; i < count; i++)
            hits[i] = hitMaterial;
        targetRenderer.sharedMaterials = hits;

        yield return new WaitForSeconds(flashDuration);

        targetRenderer.sharedMaterials = originalMaterials;
        flashRoutine = null;
    }

    // ---- 피격 흔들림 (좌우로 까딱이는 회전 방식) ----
    private void Shake()
    {
        if (shakeDuration <= 0f || shakeAngle <= 0f)
            return;

        if (shakeRoutine != null)
            StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(ShakeRoutine());
    }

    // 상자를 친 것처럼 좌우로 기울었다가 점점 잦아드는 감쇠 진동(damped oscillation)
    private IEnumerator ShakeRoutine()
    {
        Vector3 axis = shakeAxis.sqrMagnitude > 0.0001f ? shakeAxis.normalized : Vector3.forward;

        float elapsed = 0f;
        while (elapsed < shakeDuration)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / shakeDuration);
            float damper = 1f - k;                                  // 점점 잦아듦
            float angle = shakeAngle * damper * Mathf.Sin(k * shakeOscillations * Mathf.PI * 2f);
            transform.localRotation = homeLocalRotation * Quaternion.AngleAxis(angle, axis);
            yield return null;
        }
        transform.localRotation = homeLocalRotation;
        shakeRoutine = null;
    }
}
