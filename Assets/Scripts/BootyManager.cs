using UnityEngine;

// 전리품 드랍을 한곳에서 관리하는 매니저.
// - 공용 드랍 앵커(전리품이 떨어질 위치)를 보유한다.
// - Booty 가 붙은 몹들을 배열로 관리하며, 시작 시 각자에게 드랍 앵커를 할당한다.
// - 개별 Booty 에 앵커가 비어 있으면 Booty 가 이 매니저의 DropAnchor 를 폴백으로 사용한다.
[DisallowMultipleComponent]
public class BootyManager : MonoBehaviour
{
    // Booty 가 앵커 폴백을 위해 참조하는 전역 인스턴스
    public static BootyManager Instance { get; private set; }

    [Header("드랍 앵커")]
    [Tooltip("몬스터 처치 전리품이 떨어질 공용 위치(앵커)")]
    [SerializeField] private Transform dropAnchor;

    [Tooltip("체스트 전리품이 떨어질 공용 위치(앵커)")]
    [SerializeField] private Transform chestDropAnchor;

    [Header("관리 대상")]
    [Tooltip("Booty 가 붙은 몹들. 시작 시 각자에게 드랍 앵커를 할당한다.")]
    [SerializeField] private Booty[] mobs;

    // Booty 가 폴백으로 읽는 공용 드랍 앵커
    public Transform DropAnchor => dropAnchor;
    public Transform ChestDropAnchor => chestDropAnchor;

    // 전리품이 현재 나와 있는지 / 전리품이 끝나면 실행할 대기 작업(다음 스폰 등)
    private bool bootyActive;
    private System.Action pendingOnDone;

    private void Awake()
    {
        Instance = this;
        AssignAnchors();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // 배열의 모든 Booty 에 드랍 앵커를 할당한다.
    private void AssignAnchors()
    {
        if (mobs == null)
            return;

        foreach (Booty booty in mobs)
        {
            if (booty != null)
            {
                booty.SetAnchor(dropAnchor);
                booty.SetChestAnchor(chestDropAnchor);
            }
        }
    }

    // 런타임에 스폰된 Booty 몹을 등록해 드랍 앵커를 할당한다. (선택)
    public void Register(Booty booty)
    {
        if (booty != null)
        {
            booty.SetAnchor(dropAnchor);
            booty.SetChestAnchor(chestDropAnchor);
        }
    }

    // ---- 전리품 진행 상태 코디네이션 ----

    // Booty 가 전리품을 생성했을 때 호출. 이후 WhenBootyDone 은 전리품이 사라질 때까지 대기한다.
    public void BootyStarted()
    {
        bootyActive = true;
    }

    // 전리품이 사라졌을 때(BootyItem 수명 종료) 호출. 대기 중인 작업이 있으면 실행한다.
    public void BootyEnded()
    {
        bootyActive = false;
        System.Action cb = pendingOnDone;
        pendingOnDone = null;
        cb?.Invoke();
    }

    // 전리품이 나와 있으면 사라질 때까지 기다렸다가, 아니면 즉시 action 을 실행한다.
    // (SpawnFlow 가 '전리품이 사라진 뒤 다음 몹으로 걷기'를 위해 사용)
    public void WhenBootyDone(System.Action action)
    {
        if (bootyActive)
            pendingOnDone = action;
        else
            action?.Invoke();
    }
}
