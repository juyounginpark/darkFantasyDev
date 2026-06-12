using System;
using UnityEngine;

// 플레이어가 공격 대상으로 삼고 InfoUI 에 표시되며 처치 흐름(스폰/흡수)에 참여하는 전투 대상.
// Monster(공격하는 적)와 Chest(공격하지 않고 맞기만 하는 상자)가 공통으로 구현한다.
// Attack / Guard / GameFlow / SpawnFlow / InfoUI 는 이 인터페이스만 알면 둘 다 다룰 수 있다.
public interface ICombatant
{
    // GameFlow 가 전투에 필요한 참조(플레이어/가드/UI)를 주입한다. (공격하지 않는 대상은 비워둬도 됨)
    void Configure(Transform player, Guard guard, GameUi ui);

    // 전투(공격 루프 등)를 시작한다. 공격하지 않는 대상은 아무 것도 하지 않을 수 있다.
    void StartCombat();

    // 피격 처리. 체력이 0이 되면 각자의 처치 흐름으로 들어간다.
    void TakeDamage(int amount);

    // 처치되어 흡수되는 순간 발생. SpawnFlow(다음 스폰) / GameFlow(흡수 연출·카운트)가 구독한다.
    event Action<ICombatant> Defeated;

    // InfoUI 표시용 정보
    string DisplayName { get; }
    int CurrentHealth { get; }
    int MaxHealth { get; }
    float HealthNormalized { get; }
    bool IsDead { get; }

    // 위치 제어/연출용 Transform 접근
    Transform Transform { get; }

    // true면 처치 연출(랜턴 흡수 궤도)을 GameFlow 가 맡지 않고, 대상이 직접 처리한다.
    // 예) Chest 는 isOpen 애니메이션 후 스스로 흡수·파괴한다.
    bool HandlesOwnDeath { get; }

    // true면 '흡수한 적' 카운트(StatUI)와 흡수 사운드를 발생시킨다.
    // 예) Store(상점)는 처치 대상이 아니므로 false.
    bool CountsAsKill { get; }
}
