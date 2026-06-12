using UnityEngine;
using TMPro;

// 전리품 프리팹에 붙이는 컴포넌트.
// 전리품이 등장(생성)하는 순간 n~m 사이의 코인을 무작위로 획득하고, 획득량을 TMP 로 표시한다.
public class LootCoin : MonoBehaviour
{
    [Header("코인 획득량")]
    [Tooltip("획득 최소 코인 (n)")]
    [Min(0)]
    [SerializeField] private int minCoins = 1;

    [Tooltip("획득 최대 코인 (m). n~m 사이에서 무작위로 지급됩니다.")]
    [Min(0)]
    [SerializeField] private int maxCoins = 5;

    [Tooltip("코인이 지갑으로 날아가는 연출 사용. 끄면 즉시 합산만 한다.")]
    [SerializeField] private bool useFlyEffect = true;

    [Header("획득 표시")]
    [Tooltip("획득 코인을 표시할 TMP 텍스트 (선택)")]
    [SerializeField] private TMP_Text coinText;

    [Tooltip("획득 코인 표시 형식. {0} 자리에 획득량이 들어간다.")]
    [SerializeField] private string coinFormat = "+ {0} coin";

    private void Start()
    {
        int lo = Mathf.Min(minCoins, maxCoins);
        int hi = Mathf.Max(minCoins, maxCoins);
        int amount = Random.Range(lo, hi + 1); // n~m 포함

        // 획득량 표시
        if (coinText != null)
            coinText.text = string.Format(coinFormat, amount);

        Coin coin = FindObjectOfType<Coin>();
        if (coin == null)
        {
            Debug.LogWarning($"[LootCoin] {name}: 씬에서 Coin 을 찾지 못해 코인을 지급하지 못했습니다.", this);
            return;
        }

        if (useFlyEffect)
            coin.AddAt(amount, transform.position); // 전리품 위치에서 코인이 날아가는 연출
        else
            coin.Add(amount); // 즉시 합산
    }
}
