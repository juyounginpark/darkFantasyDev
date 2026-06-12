using System;
using System.Collections;
using UnityEngine;
using TMPro;

// 일정 간격마다 플레이어에게 돌진 타격하고, 공격에 맞으면 피격 연출(타격 머티리얼 + 몸체 떨림)을 보이는 몬스터.
// 전투 시작과 플레이어/가드/UI 배선은 GameFlow 가 담당한다 (Configure → StartCombat).
public class Monster : MonoBehaviour, ICombatant
{
    [Header("정보")]
    [Tooltip("InfoUI 에 표시할 몬스터 이름")]
    [SerializeField] private string displayName = "몬스터";

    [Tooltip("몬스터 이름을 표시할 TMP 텍스트 (선택)")]
    [SerializeField] private TMP_Text nameText;

    [Header("체력")]
    [SerializeField] private int maxHealth = 100;

    [Tooltip("몬스터 체력을 표시할 TMP 텍스트 (선택)")]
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

    [Header("몸체 떨림(Shake)")]
    [Tooltip("피격 시 떨리는 시간(초)")]
    [SerializeField] private float shakeDuration = 0.2f;

    [Tooltip("떨림의 세기(거리)")]
    [SerializeField] private float shakeMagnitude = 0.15f;

    [Header("공격")]
    [Tooltip("켜면 플레이어 쪽으로 돌진(대쉬)하며 공격. 끄면 제자리에서 공격(보스: 애니메이션으로 표현). Boss.cs 가 자동으로 끕니다.")]
    [SerializeField] private bool useLungeMovement = true;

    [Tooltip("공격 간격 최소(초)")]
    [SerializeField] private float minInterval = 2f;

    [Tooltip("공격 간격 최대(초)")]
    [SerializeField] private float maxInterval = 4f;

    [Tooltip("플레이어 쪽으로 돌진하는 거리")]
    [SerializeField] private float lungeDistance = 1.5f;

    [Tooltip("돌진(전진)에 걸리는 시간(초)")]
    [SerializeField] private float lungeDuration = 0.15f;

    [Tooltip("원래 자리로 복귀하는 시간(초)")]
    [SerializeField] private float lungeReturnDuration = 0.2f;

    [Tooltip("돌진 타격감(오버슈트) 강도")]
    [SerializeField, Range(0f, 4f)] private float lungeOvershoot = 2.2f;

    [Tooltip("공격 시 플레이어 Heart(HP)에 입히는 데미지")]
    [SerializeField] private int attackDamage = 10;

    [Header("공격 예고(텔레그래프)")]
    [Tooltip("공격 전 빨개지며 작아지는 데 걸리는 시간(초)")]
    [SerializeField] private float windupDuration = 0.6f;

    [Tooltip("예고 시 점점 물드는 색")]
    [SerializeField] private Color windupColor = Color.red;

    [Tooltip("예고 시 줄어드는 크기 비율 (0.15 = 15% 작아짐)")]
    [SerializeField, Range(0f, 0.5f)] private float windupShrink = 0.15f;

    [Header("처치 코인")]
    [Tooltip("처치 시 지급할 코인을 더할 Coin. 비우면 씬에서 자동으로 찾습니다.")]
    [SerializeField] private Coin coin;

    [Tooltip("처치 코인 최저값 (이 값 이상)")]
    [Min(0)]
    [SerializeField] private int minCoin = 3;

    [Tooltip("처치 코인 최고값 (이 값 이하). 최저~최고 사이에서 무작위로 지급됩니다.")]
    [Min(0)]
    [SerializeField] private int maxCoin = 10;

    // 처치되어 사라지는 순간 발생. GameFlow(처치 연출) / SpawnFlow(다음 스폰) 가 구독한다.
    public event Action<ICombatant> Defeated;

    // ---- 보스(Boss.cs) 등 애니메이션 연동용 이벤트 ----
    public event Action Attacking;        // 공격을 시작하는 순간 (attack 애니메이션 재생)
    public event Action Damaged;          // 피격 순간(치명타로 죽는 경우는 제외) (gethit 애니메이션 재생)
    public event Action Dying;            // 사망을 시작하는 순간 (death 애니메이션 재생)
    public event Action ReturnedToIdle;   // 공격 사이 대기로 돌아오는 순간 (idle 애니메이션 재생)

    // 체력바/InfoUI 등 외부 표시용
    public float HealthNormalized => maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
    public int CurrentHealth => Mathf.Max(currentHealth, 0);
    public int MaxHealth => maxHealth;
    public string DisplayName => displayName;
    public bool IsDead => dead;

    // ICombatant: 위치 제어용 Transform / 처치 연출은 GameFlow(랜턴 흡수)에 맡긴다.
    public Transform Transform => transform;
    public bool HandlesOwnDeath => false;
    public bool CountsAsKill => true;

    // GameFlow 가 주입하는 전투 컨텍스트
    private Transform player;
    private Guard playerGuard;
    private GameUi gameUi;

    // 플레이어 체력(하트). 피격 시 이 HP를 닳게 한다.
    private Heart playerHeart;

    private int currentHealth;
    private bool combatStarted;
    private bool dead;
    private Coroutine attackRoutine;

    // 최종 위치 = home + 돌진오프셋 + 떨림오프셋 (LateUpdate에서 합산 적용)
    private Vector3 homePosition;
    private Vector3 lungeOffset;
    private Vector3 shakeOffset;

    // 머티리얼/크기/색 복원용
    private Material[] originalMaterials;
    private Coroutine flashRoutine;
    private Coroutine shakeRoutine;
    private Vector3 homeScale;
    private Color originalColor = Color.white;
    private static readonly int ColorID = Shader.PropertyToID("_Color");
    private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        currentHealth = maxHealth;
        homePosition = transform.position;
        homeScale = transform.localScale;

        if (nameText != null)
            nameText.text = displayName;
        UpdateHealthUI();

        if (coin == null)
            coin = FindObjectOfType<Coin>();

        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<Renderer>();

        if (targetRenderer != null)
        {
            originalMaterials = targetRenderer.sharedMaterials;

            // 원래 색 보관 (URP=_BaseColor, 빌트인=_Color)
            Material m = targetRenderer.sharedMaterial;
            if (m != null)
            {
                if (m.HasProperty(BaseColorID)) originalColor = m.GetColor(BaseColorID);
                else if (m.HasProperty(ColorID)) originalColor = m.GetColor(ColorID);
            }
        }
    }

    // GameFlow 가 전투에 필요한 참조(플레이어/가드/UI)를 주입한다.
    public void Configure(Transform target, Guard guard, GameUi ui)
    {
        player = target;
        playerGuard = guard;
        gameUi = ui;

        // 플레이어의 Heart(체력) 컴포넌트를 찾아둔다.
        playerHeart = target != null ? target.GetComponentInChildren<Heart>() : null;
    }

    // 전투(돌진 공격 루프)를 시작. 중복 호출은 무시.
    public void StartCombat()
    {
        if (combatStarted)
            return;

        if (player == null)
        {
            Debug.LogError($"[Monster] {name}: 플레이어가 주입되지 않아 전투를 시작할 수 없습니다. GameFlow.StartBattle() 로 시작하세요.", this);
            return;
        }

        // 시작 시점의 현재 위치를 home 으로 잡는다 (스폰 이동 후 대기 장소가 기준이 되도록).
        homePosition = transform.position;
        combatStarted = true;
        attackRoutine = StartCoroutine(AttackLoop());
    }

    private void LateUpdate()
    {
        // 전투 시작 전(스폰 → 대기 이동 중)이나 처치 연출 중(dead)에는 위치를 잡지 않는다.
        // (이동은 SpawnFlow / GameFlow 의 처치 연출이 직접 제어)
        if (!combatStarted || dead)
            return;

        transform.position = homePosition + lungeOffset + shakeOffset;
    }

    // 보스 등에서 대쉬(돌진) 대신 제자리 애니메이션 공격을 쓰도록 끌 수 있다. (Boss.cs 가 호출)
    public void SetLungeMovement(bool enabled)
    {
        useLungeMovement = enabled;
    }

    // ---- 플레이어 공격 루프 ----
    private IEnumerator AttackLoop()
    {
        while (true)
        {
            // 공격 사이 대기 = 유휴 상태 (보스: idle 애니메이션)
            ReturnedToIdle?.Invoke();

            yield return new WaitForSeconds(UnityEngine.Random.Range(minInterval, maxInterval));

            if (currentHealth <= 0)
                yield break;

            yield return useLungeMovement ? LungeAtPlayer() : AnimatedAttack();
        }
    }

    // 대쉬(돌진) 공격: 플레이어 쪽으로 짧게 돌진했다 복귀
    private IEnumerator LungeAtPlayer()
    {
        // 플레이어 방향(수평) 계산
        Vector3 dir = player.position - homePosition;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            dir = transform.forward;
        dir.Normalize();

        Vector3 target = dir * lungeDistance;

        Attacking?.Invoke(); // 공격 시작 알림 (애니메이션 연동용)

        // 0) 공격 예고: 점점 빨개지며 살짝 작아짐
        yield return Windup();

        // 예고 해제: 색/크기 원상복귀
        SetTint(originalColor);
        transform.localScale = homeScale;
        SoundManager.Instance?.PlayMonsterAttack();

        // 1) 플레이어 쪽으로 돌진 (오버슈트)
        yield return AnimateLunge(Vector3.zero, target, lungeDuration, true);

        ApplyAttackOutcome();

        // 2) 원래 자리로 복귀
        yield return AnimateLunge(target, Vector3.zero, lungeReturnDuration, false);
        lungeOffset = Vector3.zero;
        SoundManager.Instance?.StopMonsterAction();
    }

    // 제자리 애니메이션 공격(보스): 이동 없음.
    // 순서) 1.공격 예고로 점점 작아짐(아직 idle) → 2.공격! attack 애니메이션 + 원래 크기로 커지며 내려침 → 3.타격 → 4.마무리
    private IEnumerator AnimatedAttack()
    {
        // 1) 공격 예고: windupDuration 동안 점점 작아진다. (아직 attack 애니메이션 아님 = 플레이어가 예측 가능)
        yield return ScaleWindup();

        // 2) 공격 시작: attack 애니메이션 재생 + lungeDuration 동안 원래 크기로 '커지며' 내려침
        Attacking?.Invoke();
        SoundManager.Instance?.PlayMonsterAttack();
        yield return ScaleTo(homeScale, lungeDuration);

        // 3) 내려친 순간 타격 (가드/데미지)
        ApplyAttackOutcome();

        // 4) 공격 모션 마무리 시간
        if (lungeReturnDuration > 0f)
            yield return new WaitForSeconds(lungeReturnDuration);

        SoundManager.Instance?.StopMonsterAction();
    }

    // 크기만 줄이는 공격 예고(보스용). windupDuration 동안 homeScale → homeScale*(1-windupShrink) 로 작아진다.
    private IEnumerator ScaleWindup()
    {
        if (windupDuration <= 0f)
        {
            transform.localScale = homeScale * (1f - windupShrink);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < windupDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / windupDuration);
            transform.localScale = homeScale * (1f - windupShrink * t);
            yield return null;
        }
        transform.localScale = homeScale * (1f - windupShrink);
    }

    // 현재 크기에서 target 크기로 duration 동안 보간 (보스 공격 시 '커지며' 내려치는 연출)
    private IEnumerator ScaleTo(Vector3 target, float duration)
    {
        if (duration <= 0f)
        {
            transform.localScale = target;
            yield break;
        }

        Vector3 from = transform.localScale;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(from, target, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        transform.localScale = target;
    }

    // 가드 성공 여부에 따라 플레이어에게 데미지/가드연출 적용
    private void ApplyAttackOutcome()
    {
        bool guarded = playerGuard != null && playerGuard.IsGuarding;
        if (guarded)
        {
            // 가드 성공 시 홀드 타이머를 리셋해 가드가 끊기지 않고 계속 유지되도록 한다.
            playerGuard.NotifyGuardSuccess();

            if (gameUi != null)
                gameUi.ShowGuardSuccess();
            SoundManager.Instance?.PlayGuardSuccess();
        }
        else
        {
            if (gameUi != null)
                gameUi.ShowDamage();

            // 피격: 플레이어 Heart 의 HP를 공격 데미지만큼 닳게 한다.
            if (playerHeart != null)
                playerHeart.TakeDamage(attackDamage);
        }
    }

    // 공격 예고: windupDuration 동안 점점 빨개지며 살짝 작아짐
    private IEnumerator Windup()
    {
        if (windupDuration <= 0f)
            yield break;

        float elapsed = 0f;
        while (elapsed < windupDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / windupDuration);
            SetTint(Color.Lerp(originalColor, windupColor, t));
            transform.localScale = homeScale * (1f - windupShrink * t);
            yield return null;
        }
    }

    // 렌더러 머티리얼 색을 직접 지정 (점진 변화를 위해 인스턴스 머티리얼 사용)
    private void SetTint(Color c)
    {
        if (targetRenderer == null)
            return;

        Material m = targetRenderer.material; // 인스턴스
        if (m.HasProperty(BaseColorID)) m.SetColor(BaseColorID, c);
        if (m.HasProperty(ColorID)) m.SetColor(ColorID, c);
    }

    private IEnumerator AnimateLunge(Vector3 from, Vector3 to, float duration, bool useOvershoot)
    {
        if (duration <= 0f)
        {
            lungeOffset = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float raw = Mathf.Clamp01(elapsed / duration);
            float t = useOvershoot ? EaseOutBack(raw, lungeOvershoot) : EaseOutCubic(raw);
            lungeOffset = Vector3.LerpUnclamped(from, to, t);
            yield return null;
        }
        lungeOffset = to;
    }

    // 체력 TMP 갱신: 현재/최대 표시 + 체력 비율에 따라 초록(가득)→빨강(0) 색 보간.
    // 체력이 0 이하가 되면(사망) 이름/체력 TMP를 즉시 비활성화한다.
    private void UpdateHealthUI()
    {
        if (currentHealth <= 0)
        {
            if (nameText != null)
                nameText.gameObject.SetActive(false);
            if (healthText != null)
                healthText.gameObject.SetActive(false);
            return;
        }

        if (healthText == null)
            return;

        healthText.text = string.Format(healthFormat, Mathf.Max(currentHealth, 0), maxHealth);
        healthText.color = Color.Lerp(healthEmptyColor, healthFullColor, HealthNormalized);
    }

    // ---- 피격 처리 ----
    public void TakeDamage(int amount)
    {
        if (currentHealth <= 0)
            return;

        currentHealth -= amount;
        UpdateHealthUI();

        Flash();
        Shake();
        if (gameUi != null)
            gameUi.ShakeHit();
        SoundManager.Instance?.PlayMonsterHit();

        if (currentHealth <= 0)
            Die();
        else
            Damaged?.Invoke(); // 피격(생존) 알림 (보스: gethit 애니메이션)
    }

    // ---- 타격 머티리얼 번쩍 ----
    private void Flash()
    {
        if (targetRenderer == null || hitMaterial == null)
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

    // ---- 몸체 떨림 (오프셋 방식) ----
    private void Shake()
    {
        if (shakeDuration <= 0f || shakeMagnitude <= 0f)
            return;

        if (shakeRoutine != null)
            StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(ShakeRoutine());
    }

    private IEnumerator ShakeRoutine()
    {
        float elapsed = 0f;
        while (elapsed < shakeDuration)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / shakeDuration);
            shakeOffset = UnityEngine.Random.insideUnitSphere * shakeMagnitude * damper;
            yield return null;
        }
        shakeOffset = Vector3.zero;
        shakeRoutine = null;
    }

    // ---- 이징 헬퍼 ----
    // 목표를 지나쳤다 되돌아오는 반동 곡선 (s가 클수록 반동 강함)
    private static float EaseOutBack(float x, float s)
    {
        float c1 = s;
        float c3 = c1 + 1f;
        float xm1 = x - 1f;
        return 1f + c3 * xm1 * xm1 * xm1 + c1 * xm1 * xm1;
    }

    // 빠르게 시작해 부드럽게 멈추는 곡선
    private static float EaseOutCubic(float x)
    {
        float xm1 = 1f - x;
        return 1f - xm1 * xm1 * xm1;
    }

    private void Die()
    {
        if (dead)
            return;
        dead = true;

        // 죽으면 이름/체력 TMP 비활성화
        if (nameText != null)
            nameText.gameObject.SetActive(false);
        if (healthText != null)
            healthText.gameObject.SetActive(false);

        SoundManager.Instance?.StopMonsterAction();
        SoundManager.Instance?.PlayMonsterDefeat();

        Dying?.Invoke(); // 사망 시작 알림 (보스: death 애니메이션)

        // 진행 중이던 공격 루프(돌진 포함)와 타격 번쩍을 멈추고 처치 연출로 전환
        if (attackRoutine != null)
            StopCoroutine(attackRoutine);
        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        if (targetRenderer != null && originalMaterials != null)
            targetRenderer.sharedMaterials = originalMaterials;
        lungeOffset = Vector3.zero;
        transform.localScale = homeScale; // 공격 예고 중(작아진 상태) 죽어도 원래 크기로 복귀

        // 처치 코인 자동 지급은 제거됨(전리품 시스템으로 대체). 곧바로 랜턴 흡수를 시작한다.
        RaiseDefeated();
    }

    // 처치 알림. 게임 진행(SpawnFlow: 다음 스폰)과 처치 연출(GameFlow: 랜턴 흡수)이 각각 받아 처리한다.
    // dead 상태이므로 LateUpdate 가 위치를 잡지 않아, GameFlow 가 이 몬스터의 위치를 직접 제어할 수 있다.
    private void RaiseDefeated()
    {
        Defeated?.Invoke(this);
    }
}
