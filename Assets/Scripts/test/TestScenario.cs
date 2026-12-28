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

    /** Ничего не делает, выводит note в лог панели */
    Note = 10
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

    [Tooltip("Что должно быть видно после шага, выводится в лог панели")]
    public string note;
}

[CreateAssetMenu(fileName = "New Scenario", menuName = "Game/Test Scenario")]
public class TestScenario : ScriptableObject {
    public string title;
    [TextArea(2, 6)] public string description;

    [Tooltip("Расстояние между участниками, м")] [Range(2f, 50f)]
    public float distance = 10f;

    public List<TestStep> steps = new();
}
