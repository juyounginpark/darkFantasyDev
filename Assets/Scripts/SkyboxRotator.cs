using UnityEngine;

// 씬의 스카이박스를 매 프레임 조금씩 회전시킨다.
// 스카이박스 머티리얼의 "_Rotation" 값을 시간에 따라 증가시키는 방식.
// (Skybox/Cubemap, Skybox/6 Sided 셰이더는 _Rotation 을 지원한다.)
public class SkyboxRotator : MonoBehaviour
{
    [Tooltip("초당 회전 각도(도). 작을수록 천천히 회전한다.")]
    [SerializeField] private float rotationSpeed = 1.5f;

    [Tooltip("스카이박스 머티리얼의 회전 프로퍼티 이름 (보통 _Rotation)")]
    [SerializeField] private string rotationProperty = "_Rotation";

    private int propId;
    private Material skybox;
    private float baseRotation;
    private float angle;
    private bool valid;

    private void OnEnable()
    {
        skybox = RenderSettings.skybox;
        propId = Shader.PropertyToID(rotationProperty);

        valid = skybox != null && skybox.HasProperty(propId);
        if (!valid)
        {
            Debug.LogWarning($"[SkyboxRotator] {name}: 스카이박스 머티리얼이 없거나 '{rotationProperty}' 프로퍼티가 없습니다. (Skybox/Cubemap 또는 6 Sided 셰이더 권장)", this);
            return;
        }

        // 원래 회전값을 기억해 두고(복원용) 누적 기준으로 삼는다.
        baseRotation = skybox.GetFloat(propId);
        angle = 0f;
    }

    private void Update()
    {
        if (!valid)
            return;

        angle += rotationSpeed * Time.deltaTime;
        skybox.SetFloat(propId, Mathf.Repeat(baseRotation + angle, 360f));
    }

    private void OnDisable()
    {
        // 종료 시 원래 회전값으로 되돌려 에셋이 영구 변경되지 않게 한다.
        if (valid && skybox != null)
            skybox.SetFloat(propId, baseRotation);
    }
}
