using UnityEngine;

// 게임의 모든 사운드를 한곳에서 관리하는 싱글톤.
// ● 짧은 타격음(피격/처치 등) → PlayOneShot (겹침 허용)
// ● 액션에 묶인 소리(차지/가드/돌진/스폰) → 전용 소스에서 재생, 액션 종료 시 즉시 컷
[DisallowMultipleComponent]
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("오디오 소스 (비우면 자동 생성)")]
    [Tooltip("효과음 재생용 소스 (PlayOneShot, 겹침 허용)")]
    [SerializeField] private AudioSource sfxSource;

    [Tooltip("배경음 재생용 소스 (루프)")]
    [SerializeField] private AudioSource bgmSource;

    [Tooltip("배경음2 재생용 소스 (루프, 겹침)")]
    [SerializeField] private AudioSource bgm2Source;

    [Header("전역 볼륨")]
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.6f;

    [Tooltip("씬이 바뀌어도 유지할지 여부")]
    [SerializeField] private bool persistAcrossScenes = false;

    [Header("배경음 (BGM)")]
    [Tooltip("게임 시작 시 자동 재생할 배경음 1")]
    [SerializeField] private AudioClip bgm;

    [Tooltip("게임 시작 시 자동 재생할 배경음 2 (겹침 재생)")]
    [SerializeField] private AudioClip bgm2;

    [SerializeField, Range(0f, 1f)] private float bgm2Volume = 0.6f;

    [Header("플레이어 - 공격")]
    [Tooltip("무기 휘두름(공격) 소리")]
    [SerializeField] private AudioClip attackSwing;

    [Tooltip("차지(홀드) 시작 소리")]
    [SerializeField] private AudioClip chargeStart;

    [Tooltip("차지 발동(강타) 소리")]
    [SerializeField] private AudioClip chargeRelease;

    [Header("플레이어 - 가드")]
    [Tooltip("가드 자세 올림 소리")]
    [SerializeField] private AudioClip guardUp;

    [Tooltip("가드 성공 소리")]
    [SerializeField] private AudioClip guardSuccess;

    [Tooltip("가드 홀드 데미지 틱 소리")]
    [SerializeField] private AudioClip guardHit;

    [Header("몬스터")]
    [Tooltip("몬스터 등장(스폰) 소리")]
    [SerializeField] private AudioClip monsterSpawn;

    [Tooltip("몬스터 공격(돌진) 소리")]
    [SerializeField] private AudioClip monsterAttack;

    [Tooltip("몬스터 피격 소리")]
    [SerializeField] private AudioClip monsterHit;

    [Tooltip("몬스터 처치(랜턴 흡수) 소리")]
    [SerializeField] private AudioClip monsterDefeat;

    [Header("기타")]
    [Tooltip("플레이어 피격 소리")]
    [SerializeField] private AudioClip playerHit;

    [Tooltip("적 흡수(카운트) 소리")]
    [SerializeField] private AudioClip absorb;

    [Tooltip("코인 획득 소리")]
    [SerializeField] private AudioClip coin;

    // 액션에 묶인 소리용 전용 소스 (액션 종료 시 즉시 Stop 가능)
    private AudioSource chargeSource;   // 차지 홀드
    private AudioSource guardSource;    // 가드 홀드
    private AudioSource monsterSource;  // 돌진 / 스폰

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (persistAcrossScenes)
            DontDestroyOnLoad(gameObject);

        // 공용 소스
        if (sfxSource == null)
            sfxSource = gameObject.AddComponent<AudioSource>();
        if (bgmSource == null)
            bgmSource = gameObject.AddComponent<AudioSource>();
        if (bgm2Source == null)
            bgm2Source = gameObject.AddComponent<AudioSource>();

        sfxSource.playOnAwake = false;
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
        bgm2Source.playOnAwake = false;
        bgm2Source.loop = true;

        // 액션 전용 소스 (각각 독립 → 서로 안 끊김)
        chargeSource = gameObject.AddComponent<AudioSource>();
        chargeSource.playOnAwake = false;
        guardSource = gameObject.AddComponent<AudioSource>();
        guardSource.playOnAwake = false;
        monsterSource = gameObject.AddComponent<AudioSource>();
        monsterSource.playOnAwake = false;

        PlayBgm();
    }

    // ---- 내부 헬퍼 ----
    // 겹침 허용 (짧은 타격음용)
    private void OneShot(AudioClip clip, float vol = 1f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, sfxVolume * Mathf.Clamp01(vol));
    }

    // 전용 소스에 재생 — 이전 재생은 자동으로 끊김
    private void PlayOn(AudioSource src, AudioClip clip, float vol = 1f)
    {
        if (clip == null || src == null) return;
        src.clip = clip;
        src.volume = sfxVolume * Mathf.Clamp01(vol);
        src.Play();
    }

    private void StopSource(AudioSource src)
    {
        if (src != null && src.isPlaying) src.Stop();
    }

    // ---- 액션 소리 중단 ----
    public void StopChargeSound()   => StopSource(chargeSource);
    public void StopGuardSound()    => StopSource(guardSource);
    public void StopMonsterAction() => StopSource(monsterSource);

    // 하위 호환
    public void StopPlayerAction()  => StopSource(chargeSource);
    public void StopSfx()           => StopSource(monsterSource);

    // ---- BGM ----
    public void PlayBgm()
    {
        if (bgm != null && bgmSource != null)
        {
            bgmSource.clip = bgm;
            bgmSource.volume = bgmVolume;
            bgmSource.Play();
        }
        if (bgm2 != null && bgm2Source != null)
        {
            bgm2Source.clip = bgm2;
            bgm2Source.volume = bgm2Volume;
            bgm2Source.Play();
        }
    }

    public void StopBgm()
    {
        if (bgmSource != null)  bgmSource.Stop();
        if (bgm2Source != null) bgm2Source.Stop();
    }

    // ---- 이벤트별 편의 메서드 ----

    // 짧은 타격음 (겹침 OK, 컷 불필요)
    public void PlayAttackSwing()    => OneShot(attackSwing);
    public void PlayChargeRelease()  => OneShot(chargeRelease);
    public void PlayGuardSuccess()   => OneShot(guardSuccess);
    public void PlayGuardHit()       => PlayOn(guardSource, guardHit);
    public void PlayMonsterHit()     => OneShot(monsterHit);
    public void PlayMonsterDefeat()  => OneShot(monsterDefeat);
    public void PlayPlayerHit()      => OneShot(playerHit);
    public void PlayAbsorb()         => OneShot(absorb);
    public void PlayCoin()           => OneShot(coin);

    // 액션에 묶인 소리 (액션 종료 시 Stop 으로 컷)
    public void PlayChargeStart()    => PlayOn(chargeSource, chargeStart);
    public void PlayGuardUp()        => PlayOn(guardSource, guardUp);
    public void PlayMonsterAttack()  => PlayOn(monsterSource, monsterAttack);
    public void PlayMonsterSpawn()   => PlayOn(monsterSource, monsterSpawn);
}
