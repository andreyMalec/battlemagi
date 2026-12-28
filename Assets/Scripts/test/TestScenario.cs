using System;
using System.Collections.Generic;
using UnityEngine;

/**
 * Роль участника в сценарии.
 * A - игрок хоста, B - второй игрок (если его нет - первый бот)
 */
public enum TestRole {
    A = 0,
    B = 1
}

public enum TestAction {
    /** value - процент от максимума */
    SetHealth = 0,

    /** value - процент от максимума */
    SetArmor = 1,

    /** value - процент от максимума */
    SetMana = 2,

    /** value - количество первородной маны, обычная мана обнуляется */
    SetPrimalMana = 3,

    /** Накладывает effect на target от имени второго участника */
    ApplyEffect = 4,

    /** Накладывает effect на target от его же имени */
    ApplyEffectSelf = 5,

    /** value - урон по target от второго участника */
    Damage = 6,

    /** target применяет spell. Каст идет через владельца, как при обычной игре */
    Cast = 7,

    Kill = 8,
    ClearEffects = 9,

    /** Ничего не делает: выводит note и выполняет проверки шага */
    Note = 10,

    /** Сдвигает target вправо на value метров */
    Move = 11,

    /** Как Cast, но target стреляет в сторону и не попадает во второго участника */
    CastAway = 12
}

/**
 * Проверки сравнивают состояние на сервере с состоянием перед шагом.
 * Одни ждут события до конца окна шага, другие (см. TestCheck.MustHold) должны выполняться все окно
 */
public enum TestCheckKind {
    /** HP упало хотя бы на value */
    HealthDropped = 0,

    /** HP упало не больше чем на value */
    HealthDropAtMost = 1,

    /** HP не меньше value процентов */
    HealthAtLeast = 2,
    ArmorDropped = 3,
    ManaDropped = 4,

    /** Мана не тратилась */
    ManaKept = 5,
    PrimalManaAtLeast = 6,

    HasEffect = 10,
    NoEffect = 11,
    Frozen = 12,
    NotFrozen = 13,
    Rooted = 14,
    NotRooted = 15,

    /** Скорость стала ниже, чем до шага */
    Slowed = 16,
    ChillAtLeast = 17,
    DarknessAtLeast = 18,
    DarknessAtMost = 19,

    /** Множитель разброса прицела бота. Если участник - игрок, проверка пропускается */
    BotSpreadAtLeast = 50,
    BotSpreadAtMost = 51,

    Dead = 20,
    Alive = 21,

    /** Участник приблизился ко второму хотя бы на value метров */
    MovedCloser = 30,
    MovedAway = 31,

    /** Каст должен быть отклонен. Без этой проверки отклоненный каст - ошибка */
    CastRejected = 40,

    /** На сервере появилось заклинание spell этого участника. Быстрые снаряды живут меньше кадра, для них проверяйте урон */
    SpellSpawned = 41,

    /** Осталось ровно value зарядов эха. Заряды считает владелец, поэтому проверять можно только A или бота */
    EchoLeft = 42,

    /** За шаг появилось хотя бы value вложенных заклинаний этого участника, то есть сработал триггер */
    TriggerFired = 43,

    /** За шаг не появилось ни одного вложенного заклинания */
    TriggerNotFired = 44,

    /** Действуют все баффы каста на себя из рун rune. Броня накладывается сразу, для нее есть ArmorAtLeast */
    HasRuneBuffs = 45,
    ArmorAtLeast = 46,

    /** Скорость стала выше, чем до шага */
    SpedUp = 47
}

[Serializable]
public class TestCheck {
    public TestCheckKind kind;
    public TestRole role;
    public float value;
    public StatusEffectData effect;
    public SpellDefinition spell;

    [Tooltip("Имя заклинания из runes этого сценария")]
    public string rune;

    public bool MustHold => kind is TestCheckKind.HealthDropAtMost or TestCheckKind.ManaKept or TestCheckKind.NoEffect
        or TestCheckKind.NotFrozen or TestCheckKind.NotRooted or TestCheckKind.DarknessAtMost or TestCheckKind.BotSpreadAtMost
        or TestCheckKind.Alive or TestCheckKind.TriggerNotFired;

    public bool BotOnly => kind is TestCheckKind.BotSpreadAtLeast or TestCheckKind.BotSpreadAtMost;
}

[Serializable]
public class TestStep {
    [Tooltip("Пауза перед шагом, сек")] [Min(0f)]
    public float delay;

    public TestAction action;
    public TestRole target;
    public float value;
    public StatusEffectData effect;
    public SpellDefinition spell;

    [Tooltip("Имя заклинания из runes этого сценария, применяется вместо spell")]
    public string rune;

    [Tooltip("Что должно быть видно после шага, выводится в лог панели")]
    public string note;

    [Tooltip("Сколько секунд ждать выполнения проверок")] [Min(0f)]
    public float window;

    public List<TestCheck> checks = new();
}

[CreateAssetMenu(fileName = "New Scenario", menuName = "Game/Test Scenario")]
public class TestScenario : ScriptableObject {
    public string title;
    [TextArea(2, 6)] public string description;

    [Tooltip("Расстояние между участниками, м")] [Range(2f, 50f)]
    public float distance = 10f;

    [Tooltip("Участники не умирают, пока идет сценарий")]
    public bool immortal = true;

    [Tooltip("Заклинания из рун, которые нужны шагам. Имена не должны повторяться в разных сценариях")]
    public List<RuneSpellDraft> runes = new();

    public List<TestStep> steps = new();
}
