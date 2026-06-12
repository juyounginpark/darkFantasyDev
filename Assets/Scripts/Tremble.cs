using UnityEngine;

// 무기를 사람이 손에 든 것처럼 미세하게 떨리게 한다.
// 끊기는 랜덤이 아니라 Perlin 노이즈로 부드럽게 흔들리며, 느린 흔들림 + 빠른 손떨림을 섞는다.
//
// Attack/Guard 가 매 프레임 무기 포즈를 덮어쓰는 같은 트랜스폼에 붙여도 동작한다:
// LateUpdate 에서 '그 프레임에 설정된 포즈' 위에 떨림 오프셋만 얹는 가산 방식이라 공격/가드 동작을 깨지 않는다.
// (아무도 포즈를 건드리지 않는 홀더 오브젝트에 붙여도 드리프트 없이 동작)
[DisallowMultipleComponent]
public class Tremble : MonoBehaviour
{
    [Header("위치 떨림")]
    [Tooltip("위치 떨림 세기(거리). 작을수록 미세하게 떨립니다.")]
    [SerializeField] private float positionAmplitude = 0.01f;

    [Tooltip("위치 떨림 속도(부드러운 흔들림)")]
    [SerializeField] private float positionFrequency = 1.5f;

    [Header("회전 떨림")]
    [Tooltip("회전 떨림 세기(도)")]
    [SerializeField] private float rotationAmplitude = 1.5f;

    [Tooltip("회전 떨림 속도(부드러운 흔들림)")]
    [SerializeField] private float rotationFrequency = 1.2f;

    [Header("미세 떨림(빠른 손떨림)")]
    [Tooltip("빠른 미세 떨림을 섞는 비율 (0 = 부드러운 흔들림만, 1 = 빠른 떨림만)")]
    [SerializeField, Range(0f, 1f)] private float jitter = 0.35f;

    [Tooltip("미세 떨림 속도")]
    [SerializeField] private float jitterFrequency = 9f;

    // 축마다 다른 노이즈를 쓰기 위한 시드(서로 동기화되지 않게)
    private float seedX;
    private float seedY;
    private float seedZ;

    // 직전 프레임에 우리가 적용한 결과/오프셋 (가산 기준 복원용)
    private Vector3 lastOutputPos;
    private Quaternion lastOutputRot;
    private Vector3 prevPosOffset;
    private Quaternion prevRotOffset = Quaternion.identity;

    private void Awake()
    {
        seedX = Random.value * 100f;
        seedY = Random.value * 100f;
        seedZ = Random.value * 100f;

        lastOutputPos = transform.localPosition;
        lastOutputRot = transform.localRotation;
    }

    private void LateUpdate()
    {
        Vector3 curPos = transform.localPosition;
        Quaternion curRot = transform.localRotation;

        // 이번 프레임 기준 포즈 결정:
        // - 다른 스크립트(Attack/Guard)가 포즈를 덮어썼으면 → 그 포즈가 곧 깨끗한 기준
        // - 아무도 안 건드렸으면 → 우리가 직전에 더한 오프셋을 빼서 원래 기준 복원
        bool posUntouched = (curPos - lastOutputPos).sqrMagnitude < 1e-8f;
        bool rotUntouched = Quaternion.Angle(curRot, lastOutputRot) < 0.01f;

        Vector3 basePos = posUntouched ? curPos - prevPosOffset : curPos;
        Quaternion baseRot = rotUntouched ? curRot * Quaternion.Inverse(prevRotOffset) : curRot;

        float t = Time.time;

        Vector3 posOffset = new Vector3(
            Noise(seedX, t, positionFrequency),
            Noise(seedY, t, positionFrequency),
            Noise(seedZ, t, positionFrequency)) * positionAmplitude;

        Quaternion rotOffset = Quaternion.Euler(
            Noise(seedX + 31.7f, t, rotationFrequency) * rotationAmplitude,
            Noise(seedY + 31.7f, t, rotationFrequency) * rotationAmplitude,
            Noise(seedZ + 31.7f, t, rotationFrequency) * rotationAmplitude);

        Vector3 outPos = basePos + posOffset;
        Quaternion outRot = baseRot * rotOffset;

        transform.localPosition = outPos;
        transform.localRotation = outRot;

        lastOutputPos = outPos;
        lastOutputRot = outRot;
        prevPosOffset = posOffset;
        prevRotOffset = rotOffset;
    }

    // -1~1 범위의 부드러운 Perlin 노이즈에, 선택적으로 빠른 미세 떨림을 섞는다.
    private float Noise(float seed, float t, float freq)
    {
        float smooth = Mathf.PerlinNoise(seed, t * freq) * 2f - 1f;
        if (jitter > 0f)
        {
            float fast = Mathf.PerlinNoise(seed + 57.3f, t * jitterFrequency) * 2f - 1f;
            smooth = Mathf.Lerp(smooth, fast, jitter);
        }
        return smooth;
    }
}
