using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

// 가드 버튼(UI)을 누르고 있는 동안, 무기가 endTransform(가드 자세)으로 올라가
// 그대로 유지되고, 버튼을 떼면 원래 자리로 되돌아오는 스크립트
public class Guard : MonoBehaviour
{
    [Header("가드 버튼 (UI Button)")]
    [Tooltip("가드에 사용할 UI 버튼을 할당하세요. (누르고 있는 동안 가드 유지)")]
    [SerializeField] private Button guardButton;

    [Header("무기 (Weapon)")]
    [Tooltip("움직일 무기 오브젝트의 Transform을 할당하세요.")]
    [SerializeField] private Transform weapon;

    [Tooltip("가드 자세 지점(End) Transform을 할당하세요. weapon과 같은 부모를 두는 것을 권장합니다.")]
    [SerializeField] private Transform endTransform;

    [Header("애니메이션 설정")]
    [Tooltip("가드 자세로 올라가는 시간(초)")]
    [SerializeField] private float guardDuration = 0.12f;

    [Tooltip("원래 자리로 내려오는 시간(초)")]
    [SerializeField] private float returnDuration = 0.18f;

    [Tooltip("게이지가 바닥에 가까워질수록 무기가 떨리는 세기(거리)")]
    [SerializeField] private float trembleMagnitude = 0.03f;

    [Tooltip("마우스 좌클릭(누르고 있는 동안)으로도 가드")]
    [SerializeField] private bool useMouseHold = true;

    [Header("가드 게이지")]
    [Tooltip("게이지를 표시할 TMP 텍스트")]
    [SerializeField] private TMP_Text guardGaugeText;

    [Tooltip("게이지 표시 형식. {0} 자리에 현재 게이지 값이 들어간다.")]
    [SerializeField] private string gaugeFormat = "{0}";

    [Tooltip("게이지 최대치")]
    [SerializeField] private float maxGauge = 100f;

    [Tooltip("가드를 들고 있는 동안 초당 닳는 게이지 양 (n)")]
    [SerializeField] private float gaugeDrainPerSecond = 20f;

    [Tooltip("가드가 내려가 있을 때 초당 차는 게이지 양 (m)")]
    [SerializeField] private float gaugeRefillPerSecond = 15f;

    [Tooltip("가드를 새로 들기 위해 필요한 최소 게이지")]
    [SerializeField] private float minGaugeToGuard = 10f;

    [Tooltip("가드 성공 시 한 번에 차는 게이지 양")]
    [SerializeField] private float guardSuccessGain = 10f;

    [Tooltip("적을 처치(흡수)할 때 한 번에 차는 게이지 양")]
    [SerializeField] private float killGaugeGain = 20f;

    [Tooltip("몬스터 타격 시 입힌 데미지의 이 비율만큼 게이지를 채운다 (0.1 = 10%)")]
    [SerializeField] private float hitGaugeGainRatio = 0.1f;

    [Header("게이지 부족 피드백")]
    [Tooltip("게이지가 부족해 가드 실패 시 텍스트가 잠깐 변하는 색")]
    [SerializeField] private Color gaugeFailColor = Color.red;

    [Tooltip("게이지 부족 피드백(무기 진동/빨간 텍스트) 지속 시간(초)")]
    [SerializeField] private float gaugeFailDuration = 0.3f;

    [Tooltip("게이지 부족 시 가드 무기가 떨리는 세기(거리)")]
    [SerializeField] private float gaugeFailShake = 0.04f;

    // 현재 게이지 / 가드가 실제로 올라가 있는 상태인지
    private float guardGauge;
    private bool guardActive;

    // 게이지 부족 피드백용: 텍스트 원래 색 + 남은 피드백 시간 + 직전 버튼 상태
    private Color gaugeTextBaseColor = Color.white;
    private float gaugeFailTimer;
    private bool prevButtonDown;

    [Header("불 파티클 연출")]
    [Tooltip("가드 무기에 붙은 불 파티클 시스템. 평소엔 은은하게 타다가 가드 성공 시 확 타오른다.")]
    [SerializeField] private ParticleSystem fireParticles;

    [Tooltip("가드 성공 시 불꽃이 활활 타오르는 지속 시간(초)")]
    [SerializeField] private float fireFlareDuration = 0.5f;

    [Tooltip("가드 성공 순간 불 파티클 Transform 크기 배수 (1 = 변화 없음, 1.7 = 1.7배). 게이지 크기 위에 곱해진다.")]
    [SerializeField] private float fireFlareScale = 1.7f;

    [Tooltip("게이지가 0일 때 불 크기 배수 (게이지 가득=1배, 0=이 값). 게이지에 비례해 불 크기가 변한다.")]
    [SerializeField] private float fireGaugeMinScale = 0.3f;

    [Tooltip("가드 성공 순간 불 파티클 재생 속도 배수 (1 = 변화 없음, 2 = 2배 빠르게)")]
    [SerializeField] private float fireFlareSpeed = 2f;

    [Tooltip("가드 성공 순간 '펑' 하고 한 번에 터지는 파티클 개수 (0 = 버스트 없음)")]
    [SerializeField] private int fireBurstCount = 60;

    [Tooltip("가드 홀드 중 불 크기가 반복해서 줄어드는 최소 배수")]
    [SerializeField] private float fireHoldPulseMin = 0.7f;

    [Tooltip("가드 홀드 중 불 크기가 반복해서 커지는 최대 배수")]
    [SerializeField] private float fireHoldPulseMax = 1.5f;

    [Tooltip("가드 홀드 중 불 펄스 속도 (초당 박동 횟수)")]
    [SerializeField] private float fireHoldPulseSpeed = 1.5f;

    // 불 파티클의 평상시(기본) 값. Awake에서 1회 캡처.
    private Vector3 baseFireScale;
    private float baseSimulationSpeed;

    // 가드 홀드 중 펄스 위상 (홀드 안 하면 0으로 리셋)
    private float firePulsePhase;

    // 가드 성공 후 불꽃이 활활 타는 동안 남은 시간 (0이면 평상시)
    private float fireFlareTimer;

    [Header("가드 홀드 데미지")]
    [Tooltip("가드를 홀드하는 동안 대상 몬스터에게 주는 기본 초당 데미지")]
    [SerializeField] private float guardDamagePerSecond = 5f;

    [Tooltip("처치(흡수)한 적 1마리당 추가되는 초당 데미지")]
    [SerializeField] private float guardDamagePerKill = 1f;

    // 초당 데미지를 정수 단위로 누적해 적용하기 위한 누산기
    private float guardDamageAccumulator;

    // 가드 시작 효과음을 한 번만 내기 위한 직전 홀드 상태
    private bool prevGuardHeld;

    // 처치 수를 읽어올 StatUI (홀드 데미지 보너스용)
    private StatUI statUI;

    // 무기의 원래 위치/회전/크기 (로컬 기준)
    private Vector3 startPosition;
    private Quaternion startRotation;
    private Vector3 startScale;

    // 0 = 원위치, 1 = 가드 자세
    private float guardT;

    // 입력 상태
    private bool uiHeld;     // UI 버튼을 누르고 있는 중
    private bool mouseHeld;  // 마우스 좌클릭을 누르고 있는 중

    private Attack attack;

    // 가드 중이거나 전환 중이면 busy (Attack이 이걸 보고 중복 입력 차단)
    public bool IsBusy => guardT > 0.001f;

    // 실제로 가드 자세를 충분히 올린 상태인지 (몬스터가 가드 성공 판정에 사용)
    public bool IsGuarding => guardT > 0.5f;

    // 적을 처치(흡수)했을 때 호출. 게이지를 처치 보상만큼 채운다.
    public void NotifyEnemyKilled()
    {
        guardGauge = Mathf.Min(maxGauge, guardGauge + killGaugeGain);
        UpdateGaugeUI();
    }

    // 몬스터에게 데미지를 입혔을 때 호출. 데미지의 일정 비율만큼 게이지를 채운다.
    public void NotifyDamageDealt(int damage)
    {
        guardGauge = Mathf.Min(maxGauge, guardGauge + damage * hitGaugeGainRatio);
        UpdateGaugeUI();
    }

    // 가드 성공 시 호출. 게이지를 성공 보상만큼 채운다.
    public void NotifyGuardSuccess()
    {
        guardGauge = Mathf.Min(maxGauge, guardGauge + guardSuccessGain);
        UpdateGaugeUI();

        // 불꽃을 확 타오르게 트리거
        fireFlareTimer = fireFlareDuration;

        if (fireParticles != null)
        {
            // 시스템이 멈춰 있으면(지속 방출이 안 보이면) 켜준다
            if (!fireParticles.isPlaying)
                fireParticles.Play();

            // 성공 순간 즉시 절정값으로 점프 (Update의 감쇠가 이어서 처리)
            ApplyFireFlare(1f);

            // '펑' 하고 한 번에 파티클을 터뜨린다 (지속 방출과 별개)
            if (fireBurstCount > 0)
                fireParticles.Emit(fireBurstCount);
        }
    }

    private void Awake()
    {
        attack = GetComponent<Attack>();
        statUI = FindObjectOfType<StatUI>();

        // 게이지는 가득 찬 상태로 시작
        guardGauge = maxGauge;

        // 부족 피드백 복원용으로 텍스트 원래 색 기억
        if (guardGaugeText != null)
            gaugeTextBaseColor = guardGaugeText.color;

        UpdateGaugeUI();

        if (weapon != null)
        {
            startPosition = weapon.localPosition;
            startRotation = weapon.localRotation;
            startScale = weapon.localScale;
        }

        // 불 파티클의 평상시 방출량/속도를 기억해 둔다 (가드 성공 시 이 값을 기준으로 증폭)
        if (fireParticles != null)
        {
            baseFireScale = fireParticles.transform.localScale;
            baseSimulationSpeed = fireParticles.main.simulationSpeed;
        }

        SetupButtonHold();
    }

    // UI 버튼에 PointerDown/PointerUp/PointerExit 이벤트를 등록해 '누름' 상태를 추적
    private void SetupButtonHold()
    {
        if (guardButton == null)
            return;

        EventTrigger trigger = guardButton.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = guardButton.gameObject.AddComponent<EventTrigger>();

        AddEntry(trigger, EventTriggerType.PointerDown, _ => uiHeld = true);
        AddEntry(trigger, EventTriggerType.PointerUp, _ => uiHeld = false);
        AddEntry(trigger, EventTriggerType.PointerExit, _ => uiHeld = false);
    }

    private void AddEntry(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(action);
        trigger.triggers.Add(entry);
    }

    private void Update()
    {
        // 마우스 좌클릭 홀드 (UI 위가 아닐 때만)
        if (useMouseHold && Mouse.current != null)
        {
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            mouseHeld = Mouse.current.leftButton.isPressed && !overUI;
        }
        else
        {
            mouseHeld = false;
        }

        bool buttonDown = uiHeld || mouseHeld;
        bool blockedByAttack = attack != null && attack.IsBusy;

        // 가드 올림/내림 판정
        if (guardActive)
        {
            // 버튼을 떼거나, 공격에 막히거나, 게이지가 바닥나면 가드가 내려간다.
            if (!buttonDown || blockedByAttack || guardGauge <= 0f)
                guardActive = false;
        }
        else
        {
            // 게이지가 최소치 이상일 때만 새로 가드를 들 수 있다.
            if (buttonDown && !blockedByAttack && guardGauge >= minGaugeToGuard)
            {
                guardActive = true;
            }
            // 막 누른 순간(buttonDown 상승 엣지)인데 게이지가 부족하면 실패 피드백
            else if (buttonDown && !prevButtonDown && !blockedByAttack && guardGauge < minGaugeToGuard)
            {
                TriggerGaugeFail();
            }
        }
        prevButtonDown = buttonDown;

        bool held = guardActive;

        // 게이지 갱신: 들고 있으면 닳고(n), 내려가 있으면 찬다(m).
        if (held)
            guardGauge -= gaugeDrainPerSecond * Time.deltaTime;
        else
            guardGauge += gaugeRefillPerSecond * Time.deltaTime;
        guardGauge = Mathf.Clamp(guardGauge, 0f, maxGauge);
        UpdateGaugeUI();

        // 가드 홀드 중에는 대상 몬스터에게 초당 데미지
        if (held)
            ApplyGuardDamage();
        else
            guardDamageAccumulator = 0f;

        // 가드 시작(누르기 시작) 순간 효과음
        if (held && !prevGuardHeld)
            SoundManager.Instance?.PlayGuardUp();
        else if (!held && prevGuardHeld)
            SoundManager.Instance?.StopGuardSound();
        prevGuardHeld = held;

        // 목표(눌림=1, 뗌=0)로 일정 속도로 이동
        float duration = held ? guardDuration : returnDuration;
        float target = held ? 1f : 0f;
        if (duration > 0f)
            guardT = Mathf.MoveTowards(guardT, target, Time.deltaTime / duration);
        else
            guardT = target;

        // 게이지 부족 피드백 타이머 감소 → 끝나면 텍스트 색 복원
        if (gaugeFailTimer > 0f)
        {
            gaugeFailTimer = Mathf.Max(0f, gaugeFailTimer - Time.deltaTime);
            if (gaugeFailTimer <= 0f && guardGaugeText != null)
                guardGaugeText.color = gaugeTextBaseColor;
        }

        // 게이지가 바닥에 가까울수록 떨림 강해짐 (0~1)
        float progress = maxGauge > 0f ? Mathf.Clamp01(1f - guardGauge / maxGauge) : 0f;
        ApplyPose(guardT, progress);

        UpdateFireFlare();
    }

    // 게이지 값을 TMP 텍스트에 표시. {0} 자리에 정수 게이지 값이 들어간다.
    private void UpdateGaugeUI()
    {
        if (guardGaugeText == null)
            return;

        guardGaugeText.text = string.Format(gaugeFormat, Mathf.CeilToInt(guardGauge));
    }

    // 게이지가 부족해 가드를 들지 못했을 때: 무기를 잠깐 떨고 텍스트를 빨갛게 표시.
    private void TriggerGaugeFail()
    {
        gaugeFailTimer = gaugeFailDuration;
        if (guardGaugeText != null)
            guardGaugeText.color = gaugeFailColor;
    }

    // 매 프레임: 플레어 타이머를 줄이고, 홀드 중이면 펄스 위상을 진행시킨다.
    private void UpdateFireFlare()
    {
        if (fireParticles == null)
            return;

        // 남은 플레어 시간을 0으로 줄여간다.
        if (fireFlareTimer > 0f)
            fireFlareTimer = Mathf.Max(0f, fireFlareTimer - Time.deltaTime);

        // 가드 홀드 중에는 불 펄스 위상을 진행, 아니면 리셋
        if (guardActive)
            firePulsePhase += Time.deltaTime * fireHoldPulseSpeed;
        else
            firePulsePhase = 0f;

        // 플레어 비율(1=절정 → 0=평상시). 끝으로 갈수록 부드럽게 잦아든다.
        float flare01 = fireFlareDuration > 0f ? fireFlareTimer / fireFlareDuration : 0f;
        ApplyFireFlare(Mathf.SmoothStep(0f, 1f, flare01));
    }

    // flare01: 0=평상시, 1=절정.
    // 불 크기 = 기본 크기 × (홀드 펄스 또는 게이지비례) × 성공플레어. 재생 속도는 플레어에만 반응.
    private void ApplyFireFlare(float flare01)
    {
        if (fireParticles == null)
            return;

        float baseFactor;
        if (guardActive)
        {
            // 가드 홀드 중: 디폴트 상태로 0.7 ↔ 1.5 반복 (펄스)
            float t = (Mathf.Sin(firePulsePhase * Mathf.PI * 2f) + 1f) * 0.5f; // 0~1
            baseFactor = Mathf.Lerp(fireHoldPulseMin, fireHoldPulseMax, t);
        }
        else
        {
            // 홀드 안 할 때: 게이지에 비례한 크기 (가득=1배, 비었으면 fireGaugeMinScale)
            float gauge01 = maxGauge > 0f ? Mathf.Clamp01(guardGauge / maxGauge) : 0f;
            baseFactor = Mathf.Lerp(fireGaugeMinScale, 1f, gauge01);
        }

        float flareScale = Mathf.Lerp(1f, fireFlareScale, flare01);
        float speed = Mathf.Lerp(1f, fireFlareSpeed, flare01);

        fireParticles.transform.localScale = baseFireScale * (baseFactor * flareScale);

        ParticleSystem.MainModule main = fireParticles.main;
        main.simulationSpeed = baseSimulationSpeed * speed;
    }

    // 가드 홀드 중 대상 몬스터에게 초당 데미지를 적용.
    // 초당 데미지를 누적해 정수가 될 때마다 TakeDamage 로 전달한다.
    private void ApplyGuardDamage()
    {
        if (attack == null)
            return;

        ICombatant target = attack.Target;
        // 파괴된 Unity 객체는 인터페이스 == null 로 안 걸리므로 Object 캐스트로 파괴 여부까지 확인.
        UnityEngine.Object targetObj = target as UnityEngine.Object;
        if (target == null || targetObj == null || target.IsDead)
            return;

        // 기본 초당 데미지 + 처치한 적 수 × 적당 보너스
        int kills = statUI != null ? statUI.KillCount : 0;
        float dps = guardDamagePerSecond + kills * guardDamagePerKill;

        guardDamageAccumulator += dps * Time.deltaTime;
        int whole = Mathf.FloorToInt(guardDamageAccumulator);
        if (whole > 0)
        {
            target.TakeDamage(whole);
            guardDamageAccumulator -= whole;
            SoundManager.Instance?.PlayGuardHit();
        }
    }

    // guardT(0~1)에 따라 무기 자세를 보간 적용, progress(0~1)에 따라 떨림 추가
    private void ApplyPose(float t, float progress)
    {
        if (weapon == null || endTransform == null)
            return;

        // 부드러운 가감속
        float e = Mathf.SmoothStep(0f, 1f, t);

        Vector3 pos = Vector3.Lerp(startPosition, endTransform.localPosition, e);

        // 가드 자세일수록(e), 맥스에 가까울수록(progress) 더 떨림
        float tremble = trembleMagnitude * progress * e;
        if (tremble > 0f)
            pos += Random.insideUnitSphere * tremble;

        // 게이지 부족 실패 시 무기를 잠깐 떨게 한다 (시간이 갈수록 잦아듦, 가드 자세와 무관)
        if (gaugeFailTimer > 0f && gaugeFailDuration > 0f)
        {
            float failShake = gaugeFailShake * (gaugeFailTimer / gaugeFailDuration);
            pos += Random.insideUnitSphere * failShake;
        }

        weapon.localPosition = pos;
        weapon.localRotation = Quaternion.Slerp(startRotation, endTransform.localRotation, e);
        weapon.localScale = Vector3.Lerp(startScale, endTransform.localScale, e);
    }
}
