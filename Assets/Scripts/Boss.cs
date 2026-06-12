using UnityEngine;

// Monster 와 함께 보스 프리팹에 붙여, 보스의 애니메이션을 구동한다.
// 보스는 대쉬(돌진)하지 않고(Monster.SetLungeMovement(false)) 제자리에서 공격 애니메이션으로 표현한다.
// Animator 에 파라미터 전이가 없어도 동작하도록 상태 이름으로 직접 재생(Animator.CrossFadeInFixedTime)한다.
// Monster 의 이벤트(공격/피격/사망/유휴)에 맞춰 해당 상태를 재생한다.
[RequireComponent(typeof(Monster))]
public class Boss : MonoBehaviour
{
    [Header("애니메이터")]
    [Tooltip("보스 애니메이터. 비우면 자식에서 자동으로 찾습니다.")]
    [SerializeField] private Animator animator;

    [Tooltip("상태 전환 블렌드 시간(초). 0이면 즉시 전환(Play).")]
    [SerializeField] private float crossFade = 0.1f;

    [Header("상태 이름 (Animator State)")]
    [Tooltip("대기 상태. 공격 사이에 무작위로 하나 재생.")]
    [SerializeField] private string[] idleStates = { "idle1" };

    [Tooltip("공격 상태. 공격할 때마다 무작위로 하나 재생.")]
    [SerializeField] private string[] attackStates = { "attack1", "attack2", "attack3", "attack4", "attack5" };

    [Tooltip("피격 상태. 맞을 때(생존 시) 무작위로 하나 재생.")]
    [SerializeField] private string[] getHitStates = { "gethit1", "gethit2", "gethit3", "gethit4" };

    [Tooltip("사망 상태. 죽을 때 무작위로 하나 재생.")]
    [SerializeField] private string[] deathStates = { "death1" };

    private Monster monster;

    private bool isAttacking; // 공격 중에는 gethit 등 다른 애니메이션을 막는다
    private bool isDead;      // 사망 후에는 death 외 다른 애니메이션을 막는다

    private void Awake()
    {
        monster = GetComponent<Monster>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        // 보스도 일반 몬스터처럼 대쉬(돌진)로 공격한다. (돌진과 함께 attack 애니메이션 재생)
    }

    private void OnEnable()
    {
        if (monster == null)
            monster = GetComponent<Monster>();

        monster.Attacking += OnAttacking;
        monster.Damaged += OnDamaged;
        monster.Dying += OnDying;
        monster.ReturnedToIdle += OnReturnedToIdle;
    }

    private void OnDisable()
    {
        if (monster == null)
            return;

        monster.Attacking -= OnAttacking;
        monster.Damaged -= OnDamaged;
        monster.Dying -= OnDying;
        monster.ReturnedToIdle -= OnReturnedToIdle;
    }

    // 공격 시작 → 공격 애니메이션 재생 + 공격 중 표시 (이때부터 다른 애니메이션 차단)
    private void OnAttacking()
    {
        if (isDead)
            return;
        isAttacking = true;
        PlayRandom(attackStates);
    }

    // 피격: 공격 중이거나 죽었으면 gethit 애니메이션을 재생하지 않는다 (공격 모션 보호)
    private void OnDamaged()
    {
        if (isAttacking || isDead)
            return;
        PlayRandom(getHitStates);
    }

    // 사망: death 애니메이션은 항상 우선. 이후 다른 애니메이션은 막는다.
    private void OnDying()
    {
        isDead = true;
        isAttacking = false;
        PlayRandom(deathStates);
    }

    // 공격이 끝나고 대기로 복귀 → 공격 중 해제 + idle 재생
    private void OnReturnedToIdle()
    {
        if (isDead)
            return;
        isAttacking = false;
        PlayRandom(idleStates);
    }

    // 주어진 상태 목록 중 하나를 무작위로 재생
    private void PlayRandom(string[] states)
    {
        if (animator == null || states == null || states.Length == 0)
            return;

        string state = states[Random.Range(0, states.Length)];
        if (string.IsNullOrEmpty(state))
            return;

        if (crossFade > 0f)
            animator.CrossFadeInFixedTime(state, crossFade);
        else
            animator.Play(state);
    }
}
