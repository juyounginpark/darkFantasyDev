using System.Collections;
using UnityEngine;
using TMPro;

// 전투 중 화면에 표시되는 연출(가드 성공 텍스트, 피격 데미지 패널, 카메라 떨림)을 모아 관리한다.
// 씬에 하나 배치하고, Monster 가 이벤트 시점에 호출한다.
public class GameUi : MonoBehaviour
{
    [Header("가드 성공 텍스트")]
    [Tooltip("가드 성공 시 보여줄 TMP 텍스트. 기본 비활성 상태로 두면 가드 성공 시 잠깐 떴다 사라집니다.")]
    [SerializeField] private TMP_Text guardSuccessText;

    [Tooltip("가드 성공 텍스트 페이드 인 시간(초)")]
    [SerializeField] private float guardTextFadeIn = 0.15f;

    [Tooltip("가드 성공 텍스트 유지 시간(초)")]
    [SerializeField] private float guardTextHold = 0.4f;

    [Tooltip("가드 성공 텍스트 페이드 아웃 시간(초)")]
    [SerializeField] private float guardTextFadeOut = 0.4f;

    [Header("가드 성공 패널")]
    [Tooltip("가드 성공 시 페이드 인 시킬 패널 (GameObject). CanvasGroup이 없으면 자동으로 추가됩니다.")]
    [SerializeField] private GameObject guardSuccessPanel;

    [Tooltip("가드 성공 패널 최대 불투명도")]
    [SerializeField, Range(0f, 1f)] private float guardPanelMaxAlpha = 0.6f;

    [Tooltip("가드 성공 패널 페이드 인 시간(초)")]
    [SerializeField] private float guardPanelFadeIn = 0.08f;

    [Tooltip("가드 성공 패널 유지 시간(초)")]
    [SerializeField] private float guardPanelHold = 0.1f;

    [Tooltip("가드 성공 패널 페이드 아웃 시간(초)")]
    [SerializeField] private float guardPanelFadeOut = 0.4f;

    [Header("데미지 패널")]
    [Tooltip("피격 시 페이드 인 시킬 데미지 패널 (GameObject). CanvasGroup이 없으면 자동으로 추가됩니다.")]
    [SerializeField] private GameObject damagePanel;

    [Tooltip("데미지 패널 최대 불투명도")]
    [SerializeField, Range(0f, 1f)] private float damagePanelMaxAlpha = 0.6f;

    [Tooltip("데미지 패널 페이드 인 시간(초)")]
    [SerializeField] private float damagePanelFadeIn = 0.08f;

    [Tooltip("데미지 패널 유지 시간(초)")]
    [SerializeField] private float damagePanelHold = 0.1f;

    [Tooltip("데미지 패널 페이드 아웃 시간(초)")]
    [SerializeField] private float damagePanelFadeOut = 0.5f;

    [Header("카메라 떨림")]
    [Tooltip("떨릴 카메라. 비워두면 Camera.main 을 사용합니다.")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("몬스터 피격 시 떨림 세기/시간(약하게)")]
    [SerializeField] private float hitShakeMagnitude = 0.08f;
    [SerializeField] private float hitShakeDuration = 0.15f;

    [Tooltip("플레이어 피격 시 떨림 세기/시간(강하게)")]
    [SerializeField] private float damageShakeMagnitude = 0.3f;
    [SerializeField] private float damageShakeDuration = 0.3f;

    [Tooltip("가드 성공 시 떨림 세기/시간(살짝)")]
    [SerializeField] private float guardShakeMagnitude = 0.05f;
    [SerializeField] private float guardShakeDuration = 0.12f;

    [Header("걷기 흔들림 (몬스터 접근 = 플레이어 전진)")]
    [Tooltip("걸을 때 카메라 상하 출렁 세기")]
    [SerializeField] private float walkBobAmount = 0.06f;

    [Tooltip("걸을 때 카메라 좌우 스웨이 세기")]
    [SerializeField] private float walkSwayAmount = 0.04f;

    [Tooltip("걸음 속도(초당 발걸음 수)")]
    [SerializeField] private float walkStepsPerSecond = 1.5f;

    [Tooltip("걷기 흔들림 전체 속도 배수 (1 = 기본, 2 = 두 배 빠르게, 0.5 = 절반 느리게)")]
    [SerializeField] private float walkSpeed = 1f;

    [Tooltip("걸을 때 스카이박스가 회전하는 속도(도/초). 0이면 회전하지 않습니다.")]
    [SerializeField] private float skyboxRotateSpeed = 5f;

    [Tooltip("회전시킬 스카이박스 머티리얼. 비우면 씬의 스카이박스(RenderSettings.skybox)를 사용합니다.")]
    [SerializeField] private Material skyboxMaterial;

    [Tooltip("회전시킬 셰이더 속성 이름. X축은 'Skybox/SixSidedRotatable' 셰이더의 _RotationX 사용. 기본 6면 셰이더의 Y축은 _Rotation.")]
    [SerializeField] private string skyboxRotationProperty = "_RotationX";

    private CanvasGroup damagePanelGroup;
    private CanvasGroup guardSuccessPanelGroup;
    private Coroutine guardTextRoutine;
    private Coroutine damagePanelRoutine;
    private Coroutine guardSuccessPanelRoutine;
    private Coroutine cameraShakeRoutine;
    private Coroutine walkRoutine;

    // 카메라 누적 드리프트 방지: 고정 기준 위치 + 각 효과의 오프셋을 LateUpdate 에서 합산 적용.
    private Vector3 cameraRestPos;
    private Vector3 walkOffset;
    private Vector3 shakeOffset;

    // 스카이박스 회전용
    private float skyboxAngle;
    private bool skyboxRotatable;
    private int skyboxRotationID;

    private void Awake()
    {
        // 가드 성공 텍스트는 처음엔 숨김
        if (guardSuccessText != null)
        {
            guardSuccessText.alpha = 0f;
            guardSuccessText.gameObject.SetActive(false);
        }

        // 데미지 패널: CanvasGroup 확보 (없으면 자동 추가) 후 비활성
        if (damagePanel != null)
        {
            damagePanelGroup = damagePanel.GetComponent<CanvasGroup>();
            if (damagePanelGroup == null)
                damagePanelGroup = damagePanel.AddComponent<CanvasGroup>();
            damagePanelGroup.alpha = 0f;
            damagePanel.SetActive(false);
        }

        // 가드 성공 패널: CanvasGroup 확보 (없으면 자동 추가) 후 비활성
        if (guardSuccessPanel != null)
        {
            guardSuccessPanelGroup = guardSuccessPanel.GetComponent<CanvasGroup>();
            if (guardSuccessPanelGroup == null)
                guardSuccessPanelGroup = guardSuccessPanel.AddComponent<CanvasGroup>();
            guardSuccessPanelGroup.alpha = 0f;
            guardSuccessPanel.SetActive(false);
        }

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        // 카메라 기준(원위치)을 한 번만 저장. 모든 흔들림은 이 기준에서의 오프셋으로만 동작한다.
        if (cameraTransform != null)
            cameraRestPos = cameraTransform.localPosition;

        // 스카이박스 회전 준비 (지정 안 하면 씬의 스카이박스 사용)
        if (skyboxMaterial == null)
            skyboxMaterial = RenderSettings.skybox;

        if (string.IsNullOrEmpty(skyboxRotationProperty))
            skyboxRotationProperty = "_RotationX";

        skyboxRotationID = Shader.PropertyToID(skyboxRotationProperty);
        skyboxRotatable = skyboxMaterial != null && skyboxMaterial.HasProperty(skyboxRotationID);
        if (skyboxRotatable)
        {
            skyboxAngle = skyboxMaterial.GetFloat(skyboxRotationID);
        }
        else if (skyboxRotateSpeed != 0f)
        {
            // 회전이 안 되는 이유를 콘솔에 명확히 알린다.
            if (skyboxMaterial == null)
                Debug.LogWarning("[GameUi] 스카이박스 머티리얼을 찾지 못했습니다. Lighting > Skybox Material 을 설정하거나 GameUi 의 Skybox Material 슬롯에 할당하세요.", this);
            else
                Debug.LogWarning($"[GameUi] 스카이박스 머티리얼 '{skyboxMaterial.name}'(셰이더: {skyboxMaterial.shader.name}) 에 '{skyboxRotationProperty}' 속성이 없습니다. " +
                                 "머티리얼의 셰이더를 'Skybox/SixSidedRotatable' 로 바꾸거나, GameUi 의 Skybox Rotation Property 를 그 셰이더의 속성(_RotationX/_RotationY/_RotationZ)으로 맞추세요.", this);
        }
    }

    // 매 프레임 카메라 위치 = 고정 기준 + 걷기 오프셋 + 흔들림 오프셋. (각 효과가 직접 localPosition 을 건드리지 않아 누적 드리프트가 없다)
    private void LateUpdate()
    {
        if (cameraTransform != null)
            cameraTransform.localPosition = cameraRestPos + walkOffset + shakeOffset;
    }

    // ---- 가드 성공 텍스트 (페이드 인 → 유지 → 페이드 아웃) ----
    public void ShowGuardSuccess()
    {
        // 가드 성공 시 카메라를 살짝 떨어 타격감을 준다.
        ShakeCamera(guardShakeMagnitude, guardShakeDuration);

        // 데미지 받음처럼 가드 성공 패널을 켠다.
        ShowGuardSuccessPanel();

        if (guardSuccessText == null)
            return;

        if (guardTextRoutine != null)
            StopCoroutine(guardTextRoutine);
        guardTextRoutine = StartCoroutine(GuardSuccessRoutine());
    }

    // 가드 성공 패널을 띄운다 (데미지 패널과 동일한 페이드 인 → 유지 → 페이드 아웃). ShowGuardSuccess 와 함께 호출됨.
    private void ShowGuardSuccessPanel()
    {
        if (guardSuccessPanel == null || guardSuccessPanelGroup == null)
            return;

        if (guardSuccessPanelRoutine != null)
            StopCoroutine(guardSuccessPanelRoutine);
        guardSuccessPanelRoutine = StartCoroutine(GuardSuccessPanelRoutine());
    }

    private IEnumerator GuardSuccessPanelRoutine()
    {
        guardSuccessPanel.SetActive(true);
        guardSuccessPanelGroup.alpha = 0f;
        // 패널이 포인터(레이캐스트)를 가로채면 가드 버튼/마우스 홀드가 끊긴다.
        // 가드를 계속 유지할 수 있도록 패널은 입력을 막지 않게 한다.
        guardSuccessPanelGroup.blocksRaycasts = false;
        guardSuccessPanelGroup.interactable = false;

        yield return FadePanel(guardSuccessPanelGroup, 0f, guardPanelMaxAlpha, guardPanelFadeIn);
        if (guardPanelHold > 0f)
            yield return new WaitForSeconds(guardPanelHold);
        yield return FadePanel(guardSuccessPanelGroup, guardPanelMaxAlpha, 0f, guardPanelFadeOut);

        guardSuccessPanel.SetActive(false);
        guardSuccessPanelRoutine = null;
    }

    private IEnumerator GuardSuccessRoutine()
    {
        guardSuccessText.gameObject.SetActive(true);
        yield return FadeText(0f, 1f, guardTextFadeIn);
        if (guardTextHold > 0f)
            yield return new WaitForSeconds(guardTextHold);
        yield return FadeText(1f, 0f, guardTextFadeOut);
        guardSuccessText.gameObject.SetActive(false);
        guardTextRoutine = null;
    }

    private IEnumerator FadeText(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            guardSuccessText.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            guardSuccessText.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        guardSuccessText.alpha = to;
    }

    // ---- 데미지 패널 (페이드 인 → 유지 → 페이드 아웃) + 강한 카메라 떨림 ----
    public void ShowDamage()
    {
        ShakeCamera(damageShakeMagnitude, damageShakeDuration);
        SoundManager.Instance?.PlayPlayerHit();

        if (damagePanel == null || damagePanelGroup == null)
            return;

        if (damagePanelRoutine != null)
            StopCoroutine(damagePanelRoutine);
        damagePanelRoutine = StartCoroutine(DamagePanelRoutine());
    }

    private IEnumerator DamagePanelRoutine()
    {
        damagePanel.SetActive(true);
        damagePanelGroup.alpha = 0f;

        yield return FadePanel(damagePanelGroup, 0f, damagePanelMaxAlpha, damagePanelFadeIn);
        if (damagePanelHold > 0f)
            yield return new WaitForSeconds(damagePanelHold);
        yield return FadePanel(damagePanelGroup, damagePanelMaxAlpha, 0f, damagePanelFadeOut);

        damagePanel.SetActive(false);
        damagePanelRoutine = null;
    }

    // 지정한 CanvasGroup 의 alpha 를 from→to 로 duration 동안 보간 (데미지/가드 패널 공용)
    private IEnumerator FadePanel(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null)
            yield break;

        if (duration <= 0f)
        {
            group.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        group.alpha = to;
    }

    // ---- 카메라 떨림 ----
    // 몬스터 피격 시 호출(약한 떨림)
    public void ShakeHit()
    {
        ShakeCamera(hitShakeMagnitude, hitShakeDuration);
    }

    private void ShakeCamera(float magnitude, float duration)
    {
        if (cameraTransform == null || duration <= 0f || magnitude <= 0f)
            return;

        if (cameraShakeRoutine != null)
            StopCoroutine(cameraShakeRoutine);
        cameraShakeRoutine = StartCoroutine(CameraShakeRoutine(magnitude, duration));
    }

    private IEnumerator CameraShakeRoutine(float magnitude, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            shakeOffset = Random.insideUnitSphere * magnitude * damper;
            yield return null;
        }
        shakeOffset = Vector3.zero;
        cameraShakeRoutine = null;
    }

    // ---- 걷기 흔들림 ----
    // 몬스터 접근(=플레이어 전진) 동안 호출. duration 동안 카메라가 걷는 것처럼 출렁인다.
    public void WalkBob(float duration)
    {
        if (cameraTransform == null || duration <= 0f)
            return;

        if (walkRoutine != null)
            StopCoroutine(walkRoutine);
        walkRoutine = StartCoroutine(WalkRoutine(duration));
    }

    private IEnumerator WalkRoutine(float duration)
    {
        float omega = walkStepsPerSecond * Mathf.Max(walkSpeed, 0f) * Mathf.PI * 2f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            // 시작/끝을 부드럽게 (0 → 1 → 0)
            float env = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI);
            float phase = elapsed * omega;
            float bob = Mathf.Sin(phase * 2f) * walkBobAmount;  // 수직: 한 걸음에 두 번 출렁
            float sway = Mathf.Cos(phase) * walkSwayAmount;     // 좌우: 한 걸음에 한 번
            walkOffset = new Vector3(sway, bob, 0f) * env;

            // 걷는 동안 스카이박스를 조금씩 회전 (시작/끝은 env 로 부드럽게)
            if (skyboxRotatable && skyboxRotateSpeed != 0f)
            {
                skyboxAngle += skyboxRotateSpeed * env * Time.deltaTime;
                skyboxMaterial.SetFloat(skyboxRotationID, skyboxAngle);
            }

            yield return null;
        }
        walkOffset = Vector3.zero;
        walkRoutine = null;
    }
}
