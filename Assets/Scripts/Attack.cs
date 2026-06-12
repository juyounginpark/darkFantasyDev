using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

// 어택 버튼(UI) 또는 우클릭을 '누르고 있으면' 무기가 점점 떨리며 차지되고,
// 손을 떼면 차지한 만큼 데미지가 들어가는 강한 차지 공격 스크립트.
public class Attack : MonoBehaviour
{
    [Header("어택 버튼 (UI Button)")]
    [Tooltip("공격에 사용할 UI 버튼을 할당하세요. (누르고 있는 동안 차지)")]
    [SerializeField] private Button attackButton;

    // 무기 한 세트: 이름 + 웨폰 / 미들 / 엔드 Transform
    [System.Serializable]
    public class WeaponSet
    {
        [Tooltip("무기 이름. Current Weapon Name 과 일치하면 이 무기가 선택(활성화)됩니다.")]
        public string name;

        [Tooltip("움직일 무기 오브젝트의 Transform.")]
        public Transform weapon;

        [Tooltip("엔드로 가기 전 거쳐가는 중간(Middle) 지점. 비우면 웨폰 → 엔드로 바로 이동합니다.")]
        public Transform middleTransform;

        [Tooltip("무기가 도착할 목표 지점(End) Transform. weapon과 같은 부모를 두는 것을 권장합니다.")]
        public Transform endTransform;

        [Tooltip("탭(0 차지) 시 데미지")]
        public int minDamage = 8;

        [Tooltip("풀 차지 시 데미지")]
        public int maxDamage = 40;
    }

    [Header("무기 (여러 개)")]
    [Tooltip("사용할 무기 후보들. 각 원소는 이름/웨폰/미들/엔드를 가집니다.")]
    [SerializeField] private WeaponSet[] weapons;

    [Tooltip("현재 사용할 무기 이름. 일치하는 무기만 활성화되고 나머지는 비활성화됩니다. 일치하는 이름이 없으면 모두 비활성(공격 불가).")]
    [SerializeField] private string currentWeaponName;

    [Header("애니메이션 설정")]
    [Tooltip("End까지 가는 데 걸리는 시간(초)")]
    [SerializeField] private float attackDuration = 0.12f;

    [Tooltip("원래 자리로 되돌아오는 데 걸리는 시간(초)")]
    [SerializeField] private float returnDuration = 0.18f;

    [Tooltip("웨폰 → 미들 → 엔드 중 '미들까지' 가는 데 쓰는 시간 비율 (나머지는 미들 → 엔드). Middle 지정 시에만 사용")]
    [SerializeField, Range(0f, 1f)] private float midpointRatio = 0.5f;

    [Tooltip("타격감(쥬스): 목표를 지나쳤다 되돌아오는 오버슈트 강도. 0이면 부드럽게만, 클수록 강한 반동")]
    [SerializeField, Range(0f, 4f)] private float overshoot = 2.2f;

    [Header("차지(홀드) 공격")]
    [Tooltip("최대 차지까지 누르고 있어야 하는 시간(초)")]
    [SerializeField] private float maxChargeTime = 1.2f;

    [Tooltip("차지 중 무기가 떨리는 최대 세기(거리). 차지가 찰수록 강하게 떨림")]
    [SerializeField] private float chargeTrembleMagnitude = 0.05f;

    [Tooltip("차지 중 무기가 커지는 비율 (풀 차지 기준, 0.15 = 15% 커짐)")]
    [SerializeField, Range(0f, 1f)] private float chargeScale = 0.15f;

    [Tooltip("풀 차지 시 타격에 추가되는 오버슈트(반동) 보너스 — 강한 액션")]
    [SerializeField] private float chargeOvershootBonus = 1.5f;

    [Tooltip("풀 차지 시 타격 순간 무기가 커지는 펀치 비율 (0.3 = 30% 더 큼)")]
    [SerializeField, Range(0f, 1f)] private float chargeScalePunch = 0.3f;

    [Header("데미지 텍스트 이펙트")]
    [Tooltip("데미지를 표시할 3D TMP 프리팹. 타격 시 몬스터 위치에 떠올랐다 사라진다.")]
    [SerializeField] private TMP_Text damageTextPrefab;

    [Tooltip("몬스터 기준 데미지 텍스트가 뜨는 위치 오프셋(월드)")]
    [SerializeField] private Vector3 damageTextOffset = new Vector3(0f, 1.5f, 0f);

    [Tooltip("데미지 텍스트가 위로 떠오르는 거리")]
    [SerializeField] private float damageTextRise = 1f;

    [Tooltip("데미지 텍스트가 떠 있는 시간(초). 이 시간 동안 떠오르며 사라진다.")]
    [SerializeField] private float damageTextLifetime = 0.8f;

    [Tooltip("데미지 텍스트가 항상 카메라를 바라보게 할지(빌보드)")]
    [SerializeField] private bool damageTextBillboard = true;

    [Tooltip("데미지 텍스트가 뜰 고정 앵커(Transform). 할당하면 몬스터 위치 대신 이 앵커 위치에 뜬다. 비우면 몬스터 위치.")]
    [SerializeField] private Transform damageAnchor;

    // 공격할 대상(몬스터/상자 등). GameFlow 가 런타임에 SetTarget 으로 지정한다.
    private ICombatant targetMonster;

    // 현재 선택된 무기의 Transform (SelectWeapon 으로 설정). 선택 안 되면 null → 공격 불가.
    private Transform weapon;
    private Transform middleTransform;
    private Transform endTransform;

    // 현재 선택된 무기의 데미지 (탭 / 풀 차지)
    private int minDamage;
    private int maxDamage;

    // 상점 파워업 등으로 누적되는 데미지 보너스 (무기와 무관하게 항상 더해짐)
    private int damageBonus;

    // 무기의 원래 위치/회전/크기 (로컬 기준)
    private Vector3 startPosition;
    private Quaternion startRotation;
    private Vector3 startScale;

    private bool isAttacking;
    private bool isCharging;
    private float chargeTimer;

    // 입력 상태
    private bool uiHeld;   // UI 버튼을 누르고 있는 중
    private bool wasHeld;  // 직전 프레임 누름 상태 (누르기 시작 엣지 검출용)

    // 같은 오브젝트의 Guard
    private Guard guard;

    // 다른 동작(Guard)이 이 상태를 보고 시작 여부를 판단 (차지 중에도 바쁨)
    public bool IsBusy => isAttacking || isCharging;

    // 현재 공격 대상 (Guard 의 홀드 데미지 등에서 사용)
    public ICombatant Target => targetMonster;

    private void Awake()
    {
        guard = GetComponent<Guard>();
        SelectWeapon(currentWeaponName);
        SetupButtonHold();
    }

    // 이름으로 무기를 선택한다. 일치하는 무기만 활성화하고 나머지는 비활성화한다.
    // 일치하는 이름이 없으면 모두 비활성화되고 공격이 불가능해진다. (상점/무기 교체 등에서 호출 가능)
    public void SelectWeapon(string weaponName)
    {
        currentWeaponName = weaponName;
        weapon = null;
        middleTransform = null;
        endTransform = null;

        if (weapons == null)
            return;

        foreach (WeaponSet set in weapons)
        {
            if (set == null || set.weapon == null)
                continue;

            bool selected = !string.IsNullOrEmpty(weaponName) && set.name == weaponName;
            set.weapon.gameObject.SetActive(selected); // 선택된 무기만 활성화, 나머지 비활성화

            if (selected)
            {
                weapon = set.weapon;
                middleTransform = set.middleTransform;
                endTransform = set.endTransform;
                minDamage = set.minDamage;
                maxDamage = set.maxDamage;
            }
        }

        // 선택된 무기의 원래 위치/회전/크기 저장 (공격 애니메이션 복원 기준)
        if (weapon != null)
        {
            startPosition = weapon.localPosition;
            startRotation = weapon.localRotation;
            startScale = weapon.localScale;
        }
        else if (!string.IsNullOrEmpty(weaponName))
        {
            // 이름은 들어왔는데 일치하는 무기를 못 찾음 → 등록된 이름들을 함께 알려 원인 파악을 돕는다.
            string available = "";
            if (weapons != null)
                foreach (WeaponSet s in weapons)
                    if (s != null)
                        available += $"'{s.name}'{(s.weapon == null ? "(weapon 비어있음)" : "")} ";
            Debug.LogWarning($"[Attack] {name}: '{weaponName}' 이름의 무기를 찾지 못했습니다. weapons 배열의 이름과 정확히 일치하는지 확인하세요. 등록된 무기: {available}", this);
        }
    }

    // 현재 선택된 무기 이름 (선택 안 됐으면 빈 문자열)
    public string CurrentWeaponName => weapon != null ? currentWeaponName : string.Empty;

    // UI 버튼에 PointerDown/Up/Exit 를 등록해 '누름' 상태를 추적
    private void SetupButtonHold()
    {
        if (attackButton == null)
            return;

        EventTrigger trigger = attackButton.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = attackButton.gameObject.AddComponent<EventTrigger>();

        AddEntry(trigger, EventTriggerType.PointerDown, _ => uiHeld = true);
        AddEntry(trigger, EventTriggerType.PointerUp, _ => uiHeld = false);
        AddEntry(trigger, EventTriggerType.PointerExit, _ => uiHeld = false);
    }

    private void AddEntry(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(action);
        trigger.triggers.Add(entry);
    }

    // 공격 대상을 지정 (GameFlow 가 전투 시작 시 호출)
    public void SetTarget(ICombatant target)
    {
        targetMonster = target;
    }

    private void Update()
    {
        // 우클릭 홀드 (UI 위가 아닐 때만)
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool mouseHeld = Mouse.current != null && Mouse.current.rightButton.isPressed && !overUI;
        bool held = uiHeld || mouseHeld;

        if (isCharging)
        {
            if (held)
            {
                // 누르고 있는 동안 차지 + 점점 강하게 떨림
                chargeTimer = Mathf.Min(chargeTimer + Time.deltaTime, maxChargeTime);
                ApplyChargePose(ChargeRatio());
            }
            else
            {
                // 손을 떼면 차지한 만큼 공격
                ReleaseCharge();
            }
        }
        else if (held && !wasHeld && CanCharge())
        {
            // 누르기 시작 → 차지 시작
            isCharging = true;
            chargeTimer = 0f;
            SoundManager.Instance?.PlayChargeStart();
        }

        wasHeld = held;
    }

    private float ChargeRatio() => Mathf.Clamp01(chargeTimer / Mathf.Max(maxChargeTime, 0.0001f));

    private bool CanCharge()
    {
        return !isAttacking && weapon != null && endTransform != null && (guard == null || !guard.IsBusy);
    }

    // 차지 중 무기 포즈: 제자리에서 차지가 찰수록 강하게 떨리고 살짝 커진다.
    private void ApplyChargePose(float ratio)
    {
        Vector3 tremble = Random.insideUnitSphere * (chargeTrembleMagnitude * ratio);
        weapon.localPosition = startPosition + tremble;
        weapon.localRotation = startRotation;
        weapon.localScale = startScale * (1f + chargeScale * ratio);
    }

    private void ReleaseCharge()
    {
        isCharging = false;
        SoundManager.Instance?.StopChargeSound();
        float ratio = ChargeRatio();
        int dmg = Mathf.RoundToInt(Mathf.Lerp(minDamage, maxDamage, ratio)) + damageBonus;
        SoundManager.Instance?.PlayChargeRelease();
        StartCoroutine(AttackRoutine(ratio, dmg));
    }

    // 외부에서 즉발(0 차지) 공격을 트리거하고 싶을 때 사용
    public void DoAttack()
    {
        if (!CanCharge())
            return;
        StartCoroutine(AttackRoutine(0f, minDamage + damageBonus));
    }

    // 상점 파워업 등으로 모든 공격 데미지를 누적 증가시킨다. (탭/풀차지 모두에 더해짐)
    public void AddDamage(int amount)
    {
        damageBonus += amount;
    }

    public int DamageBonus => damageBonus;

    // 차지량(ratio)이 클수록 더 강한 액션: 오버슈트 보너스 + 타격 순간 스케일 펀치 + 큰 데미지
    private IEnumerator AttackRoutine(float chargeT, int dmg)
    {
        isAttacking = true;
        SoundManager.Instance?.PlayAttackSwing();

        Vector3 fromPos = startPosition;
        Quaternion fromRot = startRotation;
        Vector3 fromScale = startScale;

        Vector3 toPos = endTransform.localPosition;
        Quaternion toRot = endTransform.localRotation;
        Vector3 toScale = endTransform.localScale * (1f + chargeScalePunch * chargeT);

        float swingOvershoot = overshoot + chargeOvershootBonus * chargeT;

        // 1) 미들 지점이 있으면 웨폰 → 미들 → 엔드 순으로 휘두른다.
        if (middleTransform != null)
        {
            float midDuration = attackDuration * midpointRatio;
            float endDuration = attackDuration - midDuration;

            Vector3 midPos = middleTransform.localPosition;
            Quaternion midRot = middleTransform.localRotation;
            Vector3 midScale = middleTransform.localScale;

            // 웨폰 → 미들 (부드럽게 끌어올림)
            yield return Animate(fromPos, fromRot, fromScale, midPos, midRot, midScale, midDuration, false, 0f);

            // 미들 → 엔드 (강하게 내려침, 차지가 셀수록 반동 큼)
            yield return Animate(midPos, midRot, midScale, toPos, toRot, toScale, endDuration, true, swingOvershoot);
        }
        else
        {
            // 미들이 없으면 기존처럼 웨폰 → 엔드로 강하게 이동
            yield return Animate(fromPos, fromRot, fromScale, toPos, toRot, toScale, attackDuration, true, swingOvershoot);
        }

        // End 지점 도달 → 차지량만큼 데미지
        // 파괴된 Unity 객체는 인터페이스 참조의 == null 로 안 걸리므로, Object 캐스트로 파괴 여부까지 확인한다.
        UnityEngine.Object targetObj = targetMonster as UnityEngine.Object;
        if (targetMonster != null && targetObj != null && !targetMonster.IsDead && dmg > 0)
        {
            // 실제로 체력이 줄었을 때만(허공/이미 죽은 대상 제외) 이펙트/게이지 처리.
            int hpBefore = targetMonster.CurrentHealth;
            targetMonster.TakeDamage(dmg);
            int dealt = hpBefore - targetMonster.CurrentHealth;

            if (dealt > 0)
            {
                // 데미지 앵커가 할당돼 있으면 그 위치, 아니면 몬스터 위치에 띄운다.
                Vector3 textPos = damageAnchor != null
                    ? damageAnchor.position
                    : (targetMonster.Transform != null ? targetMonster.Transform.position : weapon.position);

                SpawnDamageText(dmg, textPos);

                // 입힌 데미지의 일정 비율만큼 가드 게이지 충전
                if (guard != null)
                    guard.NotifyDamageDealt(dmg);
            }
        }

        // 2) 원래 자리로 복귀
        yield return Animate(toPos, toRot, toScale, fromPos, fromRot, fromScale, returnDuration, false, 0f);

        // 오차 보정: 정확히 원래 자리로 스냅
        weapon.localPosition = startPosition;
        weapon.localRotation = startRotation;
        weapon.localScale = startScale;

        isAttacking = false;
    }

    // 몬스터 위치(worldPos)에 데미지 숫자 텍스트를 띄운다.
    private void SpawnDamageText(int dmg, Vector3 worldPos)
    {
        if (damageTextPrefab == null)
            return;

        Vector3 spawnPos = worldPos + damageTextOffset;
        TMP_Text instance = Instantiate(damageTextPrefab, spawnPos, damageTextPrefab.transform.rotation);
        instance.text = dmg.ToString();

        StartCoroutine(AnimateDamageText(instance, spawnPos));
    }

    // 데미지 텍스트를 위로 떠오르게 하며 서서히 사라지게 한 뒤 제거.
    private IEnumerator AnimateDamageText(TMP_Text instance, Vector3 startPos)
    {
        Transform tr = instance.transform;
        Color baseColor = instance.color;
        Camera cam = Camera.main;

        float elapsed = 0f;
        float life = Mathf.Max(damageTextLifetime, 0.0001f);
        while (elapsed < life)
        {
            elapsed += Time.deltaTime;
            float k = elapsed / life;

            // 위로 떠오름
            tr.position = startPos + Vector3.up * (damageTextRise * k);

            // 후반부로 갈수록 투명해짐
            Color c = baseColor;
            c.a = baseColor.a * (1f - k);
            instance.color = c;

            // 카메라를 바라보게(빌보드)
            if (damageTextBillboard && cam != null)
                tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position);

            yield return null;
        }

        Destroy(instance.gameObject);
    }

    // 위치/회전/크기를 from -> to 로 duration 동안 보간
    // useOvershoot = true 이면 overshootStrength 만큼 목표를 지나쳤다 되돌아오는 쥬스 적용
    private IEnumerator Animate(
        Vector3 fromPos, Quaternion fromRot, Vector3 fromScale,
        Vector3 toPos, Quaternion toRot, Vector3 toScale,
        float duration, bool useOvershoot, float overshootStrength)
    {
        if (duration <= 0f)
        {
            weapon.localPosition = toPos;
            weapon.localRotation = toRot;
            weapon.localScale = toScale;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float raw = Mathf.Clamp01(elapsed / duration);
            float t = useOvershoot ? EaseOutBack(raw, overshootStrength) : EaseOutCubic(raw);

            // 오버슈트(t>1)를 살리기 위해 Unclamped 사용
            weapon.localPosition = Vector3.LerpUnclamped(fromPos, toPos, t);
            weapon.localRotation = Quaternion.SlerpUnclamped(fromRot, toRot, t);
            weapon.localScale = Vector3.LerpUnclamped(fromScale, toScale, t);
            yield return null;
        }
    }

    // 목표를 지나쳤다 되돌아오는 반동 곡선 (s가 클수록 반동 강함)
    private static float EaseOutBack(float x, float s)
    {
        float c1 = s;
        float c3 = c1 + 1f;
        float xm1 = x - 1f;
        return 1f + c3 * xm1 * xm1 * xm1 + c1 * xm1 * xm1;
    }

    // 빠르게 시작해 부드럽게 멈추는 곡선
    private static float EaseOutCubic(float x)
    {
        float xm1 = 1f - x;
        return 1f - xm1 * xm1 * xm1;
    }
}
