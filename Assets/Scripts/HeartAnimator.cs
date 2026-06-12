using UnityEngine;

// 하트 오브젝트를 제자리에서 자전시키고, 크기를 주기적으로 수축·팽창(펄스)시킨다.
// 각 하트 오브젝트(또는 프리팹)에 붙여서 사용한다.
// Heart 가 활성화한 하트만 Update 가 돌아 애니메이션되고, 비활성 하트는 멈춘다.
public class HeartAnimator : MonoBehaviour
{
    [Header("자전")]
    [Tooltip("자전 축 (월드/로컬 기준 회전 축). 기본 Z축.")]
    [SerializeField] private Vector3 rotationAxis = Vector3.forward;

    [Tooltip("자전 속도 (초당 회전 각도). 0이면 자전 안 함.")]
    [SerializeField] private float rotationSpeed = 90f;

    [Header("수축·팽창 (펄스)")]
    [Tooltip("크기 변화 폭 (0.1 = 원래 크기의 ±10%). 0이면 펄스 안 함.")]
    [SerializeField] private float pulseAmplitude = 0.1f;

    [Tooltip("초당 박동 횟수 (펄스 속도)")]
    [SerializeField] private float pulseFrequency = 1.5f;

    [Header("피격 펀치 (1회)")]
    [Tooltip("피격 시 순간적으로 커지는 비율 (0.3 = +30%)")]
    [SerializeField] private float punchStrength = 0.3f;

    [Tooltip("펀치가 원래 크기로 돌아오는 시간(초)")]
    [SerializeField] private float punchDuration = 0.18f;

    // 펄스/펀치의 기준이 되는 원래 크기
    private Vector3 baseScale;
    private bool captured;

    // 피격 펀치 남은 시간 (0이면 펀치 없음)
    private float punchTimer;

    private void Awake()
    {
        baseScale = transform.localScale;
        captured = true;
    }

    // 켜질 때 기준 크기로 복귀 (꺼질 때 중간 크기로 남는 것 방지)
    private void OnEnable()
    {
        punchTimer = 0f;
        if (captured)
            transform.localScale = baseScale;
    }

    // 피격 시 호출: 순간적으로 커졌다가 원래 크기로 돌아온다. (펄스와 동시에 적용됨)
    public void Punch()
    {
        punchTimer = punchDuration;
    }

    private void Update()
    {
        // 자전
        if (rotationSpeed != 0f && rotationAxis != Vector3.zero)
            transform.Rotate(rotationAxis.normalized, rotationSpeed * Time.deltaTime, Space.Self);

        // 수축·팽창 (사인파로 부드럽게 박동)
        float pulse = 1f + Mathf.Sin(Time.time * pulseFrequency * Mathf.PI * 2f) * pulseAmplitude;

        // 피격 펀치 (즉시 커졌다가 서서히 원래대로). 펄스와 곱해서 동시에 적용.
        float punch = 1f;
        if (punchTimer > 0f && punchDuration > 0f)
        {
            punchTimer = Mathf.Max(0f, punchTimer - Time.deltaTime);
            float k = punchTimer / punchDuration; // 1 → 0
            punch = 1f + punchStrength * Mathf.SmoothStep(0f, 1f, k);
        }

        transform.localScale = baseScale * (pulse * punch);
    }

    // 꺼질 때 원래 크기로 복원
    private void OnDisable()
    {
        if (captured)
            transform.localScale = baseScale;
    }
}
