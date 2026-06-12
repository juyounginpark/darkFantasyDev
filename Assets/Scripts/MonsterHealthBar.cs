using UnityEngine;
using UnityEngine.UI;

// 몬스터 머리 위에 떠서 체력을 표시하는 월드 스페이스 HP 바.
// 몬스터(부모)의 체력 비율로 채움(fillAmount)을 갱신하고, 항상 카메라를 향하도록(billboard) 회전한다.
// [구성] 몬스터 프리팹 하위에 월드 스페이스 Canvas 를 머리 위로 배치하고,
//        배경 Image + 채움 Image(Image Type = Filled)를 둔 뒤 이 스크립트를 달아 fillImage 를 연결한다.
[DisallowMultipleComponent]
public class MonsterHealthBar : MonoBehaviour
{
    [Header("대상")]
    [Tooltip("체력을 읽어올 몬스터. 비우면 부모에서 자동으로 찾습니다.")]
    [SerializeField] private Monster monster;

    [Header("바")]
    [Tooltip("체력을 표시할 Filled 타입 Image (Image Type = Filled). fillAmount 로 채움을 조절합니다.")]
    [SerializeField] private Image fillImage;

    [Tooltip("숨김/표시를 토글할 바 전체 오브젝트(배경+채움 루트). 비우면 항상 표시됩니다.")]
    [SerializeField] private GameObject visualRoot;

    [Header("동작")]
    [Tooltip("카메라를 항상 바라보게 합니다.")]
    [SerializeField] private bool billboard = true;

    [Tooltip("체력이 가득일 때 숨길지 여부")]
    [SerializeField] private bool hideWhenFull = false;

    [Tooltip("처치되면(사망) 숨길지 여부")]
    [SerializeField] private bool hideWhenDead = true;

    [Tooltip("채움이 부드럽게 따라오는 속도(0이면 즉시)")]
    [SerializeField] private float smoothSpeed = 8f;

    private Transform cam;
    private float displayed = 1f;

    private void Awake()
    {
        if (monster == null)
            monster = GetComponentInParent<Monster>();
        if (Camera.main != null)
            cam = Camera.main.transform;

        displayed = monster != null ? monster.HealthNormalized : 1f;
        if (fillImage != null)
            fillImage.fillAmount = displayed;
    }

    private void LateUpdate()
    {
        if (cam == null && Camera.main != null)
            cam = Camera.main.transform;

        float target = monster != null ? monster.HealthNormalized : 0f;

        // 채움을 부드럽게 따라가기
        displayed = smoothSpeed > 0f
            ? Mathf.MoveTowards(displayed, target, smoothSpeed * Time.deltaTime)
            : target;
        if (fillImage != null)
            fillImage.fillAmount = displayed;

        // 표시/숨김 토글
        if (visualRoot != null)
        {
            bool hide = (hideWhenFull && target >= 0.999f)
                     || (hideWhenDead && monster != null && monster.IsDead);
            if (visualRoot.activeSelf == hide)
                visualRoot.SetActive(!hide);
        }

        // 카메라를 향하도록 회전
        if (billboard && cam != null)
            transform.rotation = Quaternion.LookRotation(cam.forward, cam.up);
    }
}
