using UnityEngine;

// 이 스크립트가 붙은 오브젝트를 Y축 기준으로 무한히 회전시킨다.
public class Turn : MonoBehaviour
{
    [Tooltip("초당 회전 속도(도/초). 음수면 반대 방향으로 회전합니다.")]
    [SerializeField] private float speed = 90f;

    [Tooltip("월드 기준으로 회전할지 여부. 끄면 자기 자신의 로컬 Y축 기준으로 회전합니다.")]
    [SerializeField] private bool useWorldSpace = true;

    private void Update()
    {
        transform.Rotate(Vector3.up, speed * Time.deltaTime, useWorldSpace ? Space.World : Space.Self);
    }
}
