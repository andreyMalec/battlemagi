using System;
using System.Collections;
using System.Collections.Generic;
using JetBrains.Annotations;
using UnityEngine;

[RequireComponent(typeof(Damageable))]
public class SpellCasterPlayer : SpellCaster {
    public Transform spawnPos;

    [SerializeField] public SpellDefinition spellR;
    [SerializeField] public PlayerSpellInput input = new();
    [SerializeField] private ManaModule mana = new();
    [SerializeField] private MonoBehaviour bridge;
    [SerializeField] private bool animateCast = true;
    [SerializeField] private bool animateHand = true;
    [SerializeField] private StatusEffectData primalManaStatus;

    [SerializeField] public bool isHuman = true;

    private ISpellCasterBridge _bridgeTyped;
    private Stats _stats;
    private Statusable _statusable;
    private Damageable _damageable;

    private SpellDefinition _spell;
    public SpellDefinition ActiveSpell => _spell;
    private SpellCasterPlayerPreview _preview;
    private SpellCasterPlayerAnimator _animator;

    private bool _manaInitialized;
    public bool Channeling { get; private set; }
    private float _channelingElapsed;
    private Coroutine _channelingRoutine;
    private SpellDefinition _channelingSpell;

    public bool Charging { get; private set; }
    private Coroutine _chargingRoutine;
    private SpellDefinition _chargingSpell;
    private float _chargingPercent = 1f;
    private bool _chargingUsedEcho;
    private bool _chargingFullReached;

    private int _echoRemaining;

    public int EchoCount {
        get {
            if (_spell != null && _spell.echoCount > 0 && _echoSpell == null) return _spell.echoCount + 1;
            return _echoRemaining;
        }
    }

    private SpellDefinition _echoSpell;

    private List<SpellDefinition> _availableSpells;
    public event Action<SpellDefinition, float, bool> OnResourceSpentServer;

    public ManaModule Mana => mana;

    public bool CastWaiting => _spell != null || _echoSpell != null;
    public bool CanSelectSpell => !CastWaiting && !Channeling && !Charging;
    public float ChargingProgress { get; private set; }
    public float ChannelingProgress { get; private set; }

    public override Vector3 Origin {
        get {
            try {
                return spawnPos.position;
            } catch (Exception) {
                return Vector3.zero;
            }
        }
    }

    public override Vector3 Direction {
        get {
            try {
                return spawnPos.forward;
            } catch (Exception) {
                return Vector3.zero;
            }
        }
    }

    public override bool IsPlayer => true;
    public override bool IsSpell => false;

    public override bool CanCast => Authority != null && Authority.IsOwner;

    public override bool IsDead => _damageable.IsDead;

    public void RestoreEcho(SpellDefinition spell, int amount = 1) {
        _bridgeTyped.RestoreEcho(spell, amount);
    }

    internal void ApplyRestoreEcho(SpellDefinition spell, int amount) {
        if (spell == null || spell.echoCount <= 0 || amount <= 0) return;

        if (_echoSpell != spell) {
            _echoSpell = spell;
            _echoRemaining = 0;
        }

        _echoRemaining = Mathf.Clamp(_echoRemaining + amount, 0, spell.echoCount);

        if (_echoRemaining > 0) {
            _spell = spell;

            if (animateHand) {
                _animator.CastWaitingAnim(true, spell.castWaitingIndex);
            }
        }
    }

    internal void ApplyRestoreEcho(string spellWords, int amount) {
        if (string.IsNullOrEmpty(spellWords) || amount <= 0) return;

        var spell = DefaultSpells.Resolve(spellWords);
        if (spell == null) return;
        ApplyRestoreEcho(spell, amount);
    }

    protected new void Awake() {
        base.Awake();
        _stats = GetComponent<Stats>();
        _statusable = GetComponent<Statusable>();
        _damageable = GetComponent<Damageable>();
        _preview = GetComponent<SpellCasterPlayerPreview>();

        if (animateCast || animateHand)
            _animator = GetComponent<SpellCasterPlayerAnimator>();

        if (bridge != null)
            _bridgeTyped = (ISpellCasterBridge)bridge;
        else
            _bridgeTyped = GetComponentInParent<ISpellCasterBridge>();

        if (_bridgeTyped != null)
            _bridgeTyped.Bind(this);
    }

    public void UpdateAvailableSpells(List<SpellDefinition> availableSpells) {
        _availableSpells = availableSpells;
    }

    internal void InitializeServerMana() {
        if (_manaInitialized) return;
        _manaInitialized = true;
        mana.InitializeServer(_stats);
    }

    internal void TickServerMana(float dt) {
        if (!_manaInitialized) InitializeServerMana();
        if (Authority == null) return;
        if (!Authority.IsServer) return;
        mana.TickServer(dt);
        if (mana.PrimalMana > 0)
            _statusable.AddEffect(OwnerId, primalManaStatus);
    }

    void Update() {
        if (!CanCast) return;

        if (input.AlternativeSpawnPressedThisFrame() && isHuman) {
            alternativeSpawn = !alternativeSpawn;
        }

        if (Input.GetKeyDown(KeyCode.R) && isHuman) {
            SelectSpell(spellR);
        }

        var index = input.GetSpellIndexPressedThisFrame();
        if (isHuman && CanSelectSpell && index >= 0 && index < _availableSpells.Count) {
            var selected = _availableSpells[index];
            SelectSpell(selected);
        }

        if (isHuman && input.CancelPressedThisFrame()) {
            CancelCast();
        }

        if (isHuman && Charging && input.CastReleasedThisFrame()) {
            ReleaseCharged(_chargingSpell);
        }

        if (isHuman && !Channeling && !Charging && _spell != null) {
            if (_spell.charging) {
                if (input.CastHeld() && CanStartCast(_spell)) {
                    StartCharging(_spell);
                }
            } else if (input.CastPressedThisFrame()) {
                if (TryCastEcho(_spell)) {
                } else if (CanStartCast(_spell)) {
                    if (animateCast) {
                        _animator.AnimateCast(_spell);
                    } else
                        Cast(_spell);
                }
            }
        }

        _preview?.SetSpell(_spell);
        if (animateHand)
            _animator.preparedSpell = _spell;
    }

    public void SelectSpell([CanBeNull] SpellDefinition spell) {
        if (spell != _spell)
            ResetEcho();
        _spell = spell;

        SpellLog.Log($"{gameObject.name} Selected spell: " + spell?.spellName);
        if (animateHand)
            if (spell == null)
                _animator.CastWaitingAnim(false);
            else
                _animator.CastWaitingAnim(true, _spell.castWaitingIndex);
    }

    public enum BotCastResult {
        AlreadyCasting,
        NoResource,
        EchoUsed,
        StartEcho,
        StartCharging,
        Casted
    }

    public BotCastResult TryCastBot(SpellDefinition spell, ITarget target) {
        if (spell == null) return BotCastResult.AlreadyCasting;
        if (!CanCast || Channeling || Charging) return BotCastResult.AlreadyCasting;
        if (!CanStartCast(spell)) return BotCastResult.NoResource;

        _spell = spell;
        if (animateHand)
            _animator.CastWaitingAnim(false);

        if (spell.charging) {
            StartCharging(spell);
            return BotCastResult.StartCharging;
        }

        if (target == null)
            Cast(spell);
        else
            Cast(spell, target);

        return spell.echoCount > 0 ? BotCastResult.StartEcho : BotCastResult.Casted;
    }

    public override void Cast(SpellDefinition spell) {
        var usedEcho = spell.charging ? _chargingUsedEcho : ConsumeCostOrEcho(spell);
        _chargingUsedEcho = false;
        base.Cast(spell);

        if (spell.channeling) {
            _channelingRoutine = StartCoroutine(Channel(spell));
        }

        _spell = null;
        BeginEcho(spell, usedEcho);
    }

    /**
     * Каст по цели (наводка из бота)
     */
    public override void Cast(SpellDefinition spell, ITarget target) {
        var usedEcho = spell.charging ? _chargingUsedEcho : ConsumeCostOrEcho(spell);
        _chargingUsedEcho = false;
        base.Cast(spell, target);

        if (spell.channeling) {
            _channelingRoutine = StartCoroutine(Channel(spell));
        }

        _spell = null;
        BeginEcho(spell, usedEcho);
    }

    private bool ConsumeCostOrEcho(SpellDefinition spell) {
        if (_echoSpell == spell && _echoRemaining > 0) {
            _echoRemaining--;
            if (isHuman)
                PlayerAchievementsManager.Instance?.ReportEchoConsumedServer(Authority.OwnerId.Value);
            return true;
        }

        if (isHuman)
            PlayerAchievementsManager.Instance?.ReportEchoStartedServer(Authority.OwnerId.Value);

        SpendResourceServer(spell, mana.CostForCast(spell));
        return false;
    }

    public SpellCost CostForActiveSpell() {
        if (_spell == null) return new SpellCost();
        if (_echoSpell == _spell && _echoRemaining > 0) return new SpellCost();
        var cost = mana.CostForCast(_spell);
        if (_spell.charging)
            cost += mana.CostPerSecond(_spell) * _spell.chargeDuration;
        if (_spell.channeling)
            cost += mana.CostPerSecond(_spell);
        return new SpellCost {
            Health = _spell.bloodMagic ? cost : 0f,
            Mana = _spell.bloodMagic ? 0f : cost
        };
    }

    public bool CanStartCast(SpellDefinition spell) {
        if (spell == null) return false;
        if (spell.bloodMagic) {
            if (_echoSpell == spell && _echoRemaining > 0)
                return true;

            return _damageable.CanSpendHealthCost(mana.CostForCast(spell));
        }

        return !mana.IsPrimalManaLocked(spell, GetEchoBudget(spell));
    }

    private bool SpendResourceServer(SpellDefinition spell, float amount) {
        if (spell == null || amount <= 0f) return true;
        var spent = spell.bloodMagic
            ? _bridgeTyped.TrySpendHealth(amount)
            : _bridgeTyped.TrySpendMana(amount);
        if (spent)
            OnResourceSpentServer?.Invoke(spell, amount, spell.bloodMagic);
        return spent;
    }

    internal void StopChannelingFromBridge() {
        if (!Channeling) return;
        StopChanneling(false);
    }

    public bool TryCastEcho(SpellDefinition spell, ITarget target = null) {
        if (_echoSpell != spell) return false;
        if (_echoRemaining <= 0) return false;

        if (animateCast)
            _animator.AnimateCast(spell);
        else
            Cast(spell, target);

        return true;
    }

    public bool TryCastEchoBot(SpellDefinition spell, ITarget target = null) {
        if (_echoSpell != spell) return false;
        if (_echoRemaining <= 0) return false;

        Cast(spell, target);

        return true;
    }

    private void BeginEcho(SpellDefinition spell, bool usedEcho) {
        if (spell == null || spell.echoCount <= 0) {
            ResetEcho();
            return;
        }

        if (usedEcho) {
            if (_echoRemaining <= 0) {
                ResetEcho();
                if (animateCast || animateHand) {
                    _animator.CastWaitingAnim(false);
                }

                return;
            }

            if (animateHand) {
                _animator.CastWaitingAnim(true, spell.castWaitingIndex);
            }

            _spell = spell;
            return;
        }

        if (animateHand) {
            _animator.CastWaitingAnim(true, spell.castWaitingIndex);
        }

        _spell = spell;
        _echoSpell = spell;
        _echoRemaining = spell.echoCount;
    }

    private void ResetEcho() {
        _spell = null;
        _echoSpell = null;
        _echoRemaining = 0;
    }

    private int GetEchoBudget(SpellDefinition spell) {
        if (spell == null) return 0;
        if (_echoSpell == spell) return _echoRemaining;
        return spell.echoCount;
    }

    /**
     * Каст по команде тестового сценария: тот же путь, что и у ручного каста, но без ввода игрока.
     * Заряжаемое заклинание отпускается на полном заряде. target - цель наводки, только для ботов
     */
    public bool CastScripted(SpellDefinition spell, ITarget target = null) {
        if (!isHuman) {
            var result = TryCastEchoBot(spell, target) ? BotCastResult.EchoUsed : TryCastBot(spell, target);
            return result is not (BotCastResult.AlreadyCasting or BotCastResult.NoResource);
        }

        if (!enabled || !CanCast || Channeling || Charging) return false;

        SelectSpell(spell);
        if (TryCastEcho(spell)) return true;
        if (!CanStartCast(spell)) {
            CancelCast();
            return false;
        }

        if (spell.charging) {
            StartCharging(spell);
            StartCoroutine(ReleaseWhenCharged(spell));
        } else if (animateCast) {
            _animator.AnimateCast(spell);
        } else {
            Cast(spell);
        }

        return true;
    }

    private IEnumerator ReleaseWhenCharged(SpellDefinition spell) {
        while (Charging && !_chargingFullReached)
            yield return null;
        ReleaseCharged(spell);
    }

    public void CancelCast() {
        if (Charging) {
            return;
        }

        ForceCancelCast();
    }

    /**
     * Прерывает каст, в том числе зарядку
     */
    public void ForceCancelCast() {
        ResetEcho();

        if (animateCast || animateHand) {
            _animator.CancelAnimate();
        }

        if (CastCoroutine != null) {
            StopCoroutine(CastCoroutine);
        }

        if (_chargingRoutine != null) {
            StopCoroutine(_chargingRoutine);
            _chargingRoutine = null;
        }

        Charging = false;
        _chargingUsedEcho = false;
        _chargingPercent = 1f;
        _chargingFullReached = false;
        ChargingProgress = 0f;

        StopChanneling(true);

        _spell = null;
    }

    private void StopChanneling(bool requestBridgeStop) {
        if (_channelingRoutine != null) {
            StopCoroutine(_channelingRoutine);
            _channelingRoutine = null;
        }

        if (_channelingSpell?.channeling != true) return;

        ResetEcho();

        if (animateCast || animateHand) {
            _animator.CancelAnimate();
        }

        if (requestBridgeStop)
            _bridgeTyped.RequestStopChanneling();

        Channeling = false;
        ChannelingProgress = 0f;
        _channelingSpell = null;
        _bridgeTyped.EndChanneling();
        _spell = null;
    }

    private void StartCharging(SpellDefinition spell) {
        if (_chargingRoutine != null) StopCoroutine(_chargingRoutine);
        _chargingUsedEcho = ConsumeCostOrEcho(spell);
        Charging = true;
        ChargingProgress = 0f;
        _chargingSpell = spell;
        _chargingPercent = 1f;
        _chargingFullReached = false;
        _preview.StartCharging();

        if (animateCast) {
            _animator.AnimateCast(spell);
        }

        _chargingRoutine = StartCoroutine(ChargingTick(spell));
    }

    private IEnumerator ChargingTick(SpellDefinition spell) {
        var duration = Mathf.Max(0f, spell.chargeDuration);
        var costPerSecond = mana.CostPerSecond(spell);

        var elapsed = 0f;
        while (Charging) {
            var dt = Time.deltaTime;
            if (elapsed / duration > GameModeRules.BotChargePercent() && !isHuman) {
                ReleaseCharged(spell);
                yield break;
            }

            if (elapsed < duration) {
                elapsed = Mathf.Min(duration, elapsed + dt);

                var cost = costPerSecond * dt;
                if (!SpendResourceServer(spell, cost)) {
                    ReleaseCharged(spell);
                    yield break;
                }
            }

            var t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            ChargingProgress = t;
            _chargingPercent = Mathf.Clamp01((float)Math.Pow(t, 2));

            if (!_chargingFullReached && t >= 1f) {
                _chargingFullReached = true;
                if (isHuman)
                    _preview.FullyCharged();
            }

            yield return null;
        }
    }

    private void ReleaseCharged(SpellDefinition spell) {
        if (!Charging) return;
        ResetEcho();
        if (animateCast || animateHand) {
            _animator.CancelAnimate();
        }

        if (_chargingRoutine != null) {
            StopCoroutine(_chargingRoutine);
            _chargingRoutine = null;
        }

        Charging = false;
        ChargingProgress = 0f;
        var toCast = spell;
        _chargingSpell = null;
        SpellLog.Log($"{gameObject.name} ReleaseCharged damageMultiplier={_chargingPercent}");

        Cast(toCast);

        _chargingPercent = 1f;
    }

    private IEnumerator Channel(SpellDefinition spell) {
        ResetEcho();
        _channelingSpell = spell;
        _channelingElapsed = 0;
        Channeling = true;
        ChannelingProgress = 0f;
        _bridgeTyped.BeginChanneling(spell);
        var stoppedByBridge = false;
        var costPerSecond = mana.CostPerSecond(spell);
        while (_channelingElapsed < spell.channelDuration) {
            if (!Channeling)
                break;

            if (_bridgeTyped.ShouldStopChanneling()) {
                stoppedByBridge = true;
                break;
            }

            var dt = Time.fixedDeltaTime;
            var costPerTick = costPerSecond * dt;
            if (!SpendResourceServer(spell, costPerTick)) {
                break;
            }

            _channelingElapsed += dt;
            ChannelingProgress = spell.channelDuration > 0f
                ? Mathf.Clamp01(_channelingElapsed / spell.channelDuration)
                : 1f;
            yield return new WaitForSeconds(dt);
        }

        StopChanneling(!stoppedByBridge);
    }

    public override SpawnContext CastContext(SpellDefinition spell) {
        var c = base.CastContext(spell);
        c.chargePercent = _chargingPercent;
        return c;
    }
}

public struct SpellCost {
    public float Health;
    public float Mana;
}