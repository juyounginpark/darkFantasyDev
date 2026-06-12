using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 상점 패널의 UI/구매 로직. (씬에 지속되는 오브젝트에 두어 가격 상태가 유지되게 하세요)
// - 파워업 버튼: 구매 시 코인 차감(기본 10), 재구매할 때마다 가격 +5, 데미지 +1.
// - 검 버튼: 기본 300코인, 구매 시 현재 무기가 '검'으로 바뀜.
// - 나가기 버튼: 패널을 닫고 다음 진행(Store 가 다음 스폰).
// Store(상점)가 대기 지점 도착 시 Open(this) 으로 이 패널을 연다.
public class StoreUI : MonoBehaviour
{
    [Header("참조 (비우면 자동 검색)")]
    [SerializeField] private Coin coin;
    [SerializeField] private Attack attack;

    [Header("상점 창")]
    [Tooltip("열고 닫을 상점 패널. 보통 이 StoreUI 가 붙은 오브젝트의 자식 창을 넣습니다.")]
    [SerializeField] private GameObject panel;

    [Header("파워업 버튼")]
    [SerializeField] private Button powerUpButton;
    [Tooltip("파워업 버튼에 표시할 텍스트 (가격 표시)")]
    [SerializeField] private TMP_Text powerUpButtonText;
    [Tooltip("파워업 기본 가격")]
    [SerializeField] private int powerUpBasePrice = 10;
    [Tooltip("재구매 시 가격 증가량")]
    [SerializeField] private int powerUpPriceStep = 5;
    [Tooltip("구매당 데미지 증가량")]
    [SerializeField] private int powerUpDamage = 1;
    [Tooltip("파워업 버튼 텍스트 양식. {0} = 현재 가격")]
    [SerializeField] private string powerUpFormat = "파워업\n{0}";

    [Header("검 버튼")]
    [SerializeField] private Button swordButton;
    [SerializeField] private TMP_Text swordButtonText;
    [Tooltip("검 가격")]
    [SerializeField] private int swordPrice = 300;
    [Tooltip("구매 시 선택될 무기 이름 (Attack 의 WeaponSet 이름과 일치해야 함)")]
    [SerializeField] private string swordWeaponName = "검";
    [Tooltip("검 버튼 텍스트 양식. {0} = 가격")]
    [SerializeField] private string swordFormat = "검\n{0}";

    [Header("나가기 버튼")]
    [SerializeField] private Button exitButton;

    private int powerUpPrice;   // 현재 파워업 가격 (구매할수록 증가, 상점을 닫아도 유지)
    private Store currentStore; // 현재 열린 상점 (나갈 때 다음 진행 알림)
    private bool initialized;
    private bool swordPurchased; // 검 구매 완료 (한 번 사면 버튼 비활성, 재방문해도 유지)

    private void Awake()
    {
        EnsureInit();
    }

    // 참조 검색 / 버튼 배선 / 가격 초기화를 한 번만 수행. (패널이 비활성으로 시작해 Awake 가 안 돌아도 Open 에서 보장)
    private void EnsureInit()
    {
        if (initialized)
            return;
        initialized = true;

        if (coin == null) coin = FindObjectOfType<Coin>();
        if (attack == null) attack = FindObjectOfType<Attack>();

        // 패널을 지정 안 했으면 이 StoreUI 가 붙은 오브젝트를 패널로 사용.
        // (매니저에 StoreUI 를 붙인 경우엔 매니저가 패널이 되어 버리므로 반드시 자식 창을 panel 에 할당해야 한다.)
        if (panel == null)
        {
            panel = gameObject;
            Debug.LogWarning($"[StoreUI] {name}: Panel 이 비어 있어 이 오브젝트를 패널로 사용합니다. " +
                             "매니저에 StoreUI 를 붙였다면 여닫을 자식 창을 Panel 슬롯에 할당하세요.", this);
        }

        powerUpPrice = powerUpBasePrice;

        if (powerUpButton != null) powerUpButton.onClick.AddListener(BuyPowerUp);
        if (swordButton != null) swordButton.onClick.AddListener(BuySword);
        if (exitButton != null) exitButton.onClick.AddListener(Exit);

        // [진단] 버튼 슬롯이 제대로 할당됐는지 확인 (null 이면 클릭이 코드로 전달 안 됨)
        Debug.Log($"[StoreUI] 초기화: powerUpButton={(powerUpButton != null)}, swordButton={(swordButton != null)}, exitButton={(exitButton != null)}, coin={(coin != null)}, attack={(attack != null)}", this);

        RefreshTexts();
        UpdateSwordButton();
    }

    // 상점 열기 (Store 가 대기 지점 도착 시 호출) → 패널 활성화
    public void Open(Store store)
    {
        EnsureInit();
        currentStore = store;
        if (panel != null)
            panel.SetActive(true);

        RefreshTexts();
        UpdateSwordButton(); // 이미 검을 샀으면 버튼 비활성 유지
    }

    // 나가기: 패널을 닫고 상점을 종료해 다음 스폰으로 진행. (나가기 버튼 OnClick)
    public void Exit()
    {
        Debug.Log("[StoreUI] Exit() 호출됨 (나가기) — 파워업/검 버튼인데 이게 뜨면 버튼이 Exit 로 잘못 배선된 것", this);

        if (panel != null)
            panel.SetActive(false);

        if (currentStore != null)
        {
            Store s = currentStore;
            currentStore = null;
            s.Close(); // 다음 몬스터 스폰
        }
    }

    // 파워업 구매: 코인이 충분하면 차감 → 데미지 +powerUpDamage → 가격 +powerUpPriceStep
    public void BuyPowerUp()
    {
        Debug.Log($"[StoreUI] BuyPowerUp() 호출됨. coin={(coin != null)}, attack={(attack != null)}, price={powerUpPrice}, 코인보유={(coin != null ? coin.Count : -1)}", this);

        if (coin == null || attack == null)
            return;
        if (!coin.TrySpend(powerUpPrice)) // 코인 부족이면 아무 일도 없음
            return;

        attack.AddDamage(powerUpDamage);
        powerUpPrice += powerUpPriceStep;
        RefreshTexts();
    }

    // 검 구매: 코인이 충분하면 차감 → 현재 무기를 '검'으로 변경 → 검 버튼 비활성화
    public void BuySword()
    {
        Debug.Log($"[StoreUI] BuySword() 호출됨. coin={(coin != null)}, attack={(attack != null)}, price={swordPrice}, 코인보유={(coin != null ? coin.Count : -1)}, 이미구매={swordPurchased}", this);

        if (coin == null || attack == null)
            return;
        if (swordPurchased) // 이미 구매했으면 무시
            return;
        if (!coin.TrySpend(swordPrice))
            return;

        attack.SelectWeapon(swordWeaponName);
        swordPurchased = true;
        UpdateSwordButton();
        RefreshTexts();
    }

    // 검을 샀으면 검 버튼을 비활성화한다.
    private void UpdateSwordButton()
    {
        if (swordButton != null)
            swordButton.interactable = !swordPurchased;
    }

    private void RefreshTexts()
    {
        if (powerUpButtonText != null)
            powerUpButtonText.text = string.Format(powerUpFormat, powerUpPrice);
        if (swordButtonText != null)
            swordButtonText.text = string.Format(swordFormat, swordPrice);
    }
}
