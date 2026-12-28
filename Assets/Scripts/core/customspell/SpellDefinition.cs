using System.Collections.Generic;
using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(fileName = "New Spell", menuName = "Spells/Spell Definition")]
public class SpellDefinition : ScriptableObject, IValidate {
    public string spellName;
    public string[] words;
    public string[] wordsRu;
    public SpellTag[] tags;
    public CoreType coreType;
    [Expandable] public SpawnDefinition spawn;

    [Expandable] public DamageDefinition damage;
    [Expandable] public KnockbackDefinition knockback;
    [Expandable] public List<EffectDefinition> effects;

    public float scale = 1;
    [ShowIf("charging")] public bool scaleWithCharge;
    public float lifetime = 5;
    public bool blinkAtLifetime;
    public LayerMask defaultRaycast = ~0;
    public bool dieWithCaster = false;

    public int castWaitingIndex = 0;
    public float invocationIndex = 0f;
    public float manaCost = 0f;
    public bool bloodMagic = false;
    public int echoCount = 0;
    public bool channeling = false;
    [ShowIf("channeling")] public float channelDuration = 0f;

    public bool charging = false;
    [ShowIf("charging")] public float chargeDuration = 0f;
    [ShowIf("_usesManaPerSecond")] public float manaPerSecond = 0f;

    [Header("Projectile")]
    [Expandable] [ShowIf("_typeProjectile")]
    public ProjectileDefinition projectile;

    [Header("Zone")]
    [Expandable] [ShowIf("_typeZone")] public ZoneDefinition zone;

    [Header("Beam")]
    [Expandable] [ShowIf("_typeBeam")] public BeamDefinition beam;

    [Header("Summon")]
    [Expandable] [ShowIf("_typeSummon")] public SummonDefinition summon;

    [Header("Self")]
    [Expandable] [ShowIf("_typeSelf")] public SelfDefinition self;

    /** Руны этого заклинания, ядро первым. Есть только у собранного из рун, нужны экрану редактора */
    [System.NonSerialized] public List<RuneGlyphDefinition> glyphs;

    private bool _typeProjectile = false;
    private bool _typeZone = false;
    private bool _typeBeam = false;
    private bool _typeSummon = false;
    private bool _typeSelf = false;
    private bool _usesManaPerSecond = false;

    public void Validate() {
        _typeProjectile = coreType is CoreType.Projectile;
        _typeZone = coreType is CoreType.Zone;
        _typeBeam = coreType is CoreType.Beam;
        _typeSummon = coreType is CoreType.Summon;
        _typeSelf = coreType is CoreType.Self;
        _usesManaPerSecond = channeling || charging;

        if (_typeProjectile) {
            zone = null;
            beam = null;
            summon = null;
            self = null;
        }

        if (_typeZone) {
            projectile = null;
            beam = null;
            summon = null;
            self = null;
        }

        if (_typeBeam) {
            projectile = null;
            zone = null;
            summon = null;
            self = null;
        }

        if (_typeSummon) {
            projectile = null;
            zone = null;
            beam = null;
            self = null;
        }

        if (_typeSelf) {
            projectile = null;
            zone = null;
            beam = null;
            summon = null;
        }

        if (spawn != null && spawn is IValidate v) v.Validate();
        if (damage != null && damage is IValidate dv) dv.Validate();
        if (knockback != null && knockback is IValidate kv) kv.Validate();
        if (projectile != null && projectile is IValidate pv) pv.Validate();
        if (zone != null && zone is IValidate zv) zv.Validate();
        if (beam != null && beam is IValidate bv) bv.Validate();
        if (summon != null && summon is IValidate sv) sv.Validate();
        if (self != null && self is IValidate se) se.Validate();
    }

    public SpellTagsArray TagsArray() {
        return new SpellTagsArray(tags);
    }

#if UNITY_EDITOR
    private void OnValidate() {
        Validate();
    }
#endif
}