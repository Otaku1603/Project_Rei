using System;
using System.Collections.Generic;
using UnityEngine;
using ThatGameJam.Core;
using ThatGameJam.Data;
using ThatGameJam.Enemy;
using ThatGameJam.Player;

namespace ThatGameJam.Game
{
    /// <summary>Derived player modifiers consumed by the ECS player systems.</summary>
    public struct SkillModifierSnapshot
    {
        public float RangedDamageMultiplier;
        public float MeleeDamageMultiplier;
        public float AllDamageMultiplier;
        public float MoveSpeedMultiplier;
        public float RangedIntervalMultiplier;
        public float MeleeIntervalMultiplier;
        public float DodgeCooldownMultiplier;
        public float IncomingDamageMultiplier;
        public float MeleeRangeMultiplier;
        public float NextAttackDamageMultiplier;
        public float RangedSubsequentDamageMultiplier;
        public int RangedAdditionalTargets;
        public float BonusMaximumHitPoints;

        public static SkillModifierSnapshot Default => new SkillModifierSnapshot
        {
            RangedDamageMultiplier = 1f,
            MeleeDamageMultiplier = 1f,
            AllDamageMultiplier = 1f,
            MoveSpeedMultiplier = 1f,
            RangedIntervalMultiplier = 1f,
            MeleeIntervalMultiplier = 1f,
            DodgeCooldownMultiplier = 1f,
            IncomingDamageMultiplier = 1f,
            MeleeRangeMultiplier = 1f,
            NextAttackDamageMultiplier = 1f,
            RangedSubsequentDamageMultiplier = 1f,
            RangedAdditionalTargets = 0,
            BonusMaximumHitPoints = 0f,
        };
    }

    /// <summary>
    /// Owns the formal 26-skill / 13-buff runtime. The class is intentionally
    /// event-driven: combat adapters report hits, kills, mode changes and dodge
    /// completion, while this class owns counters, durations and refresh rules.
    /// </summary>
    public sealed class SkillRuntime
    {
        private sealed class RuntimeBuff
        {
            public string Id;
            public float Magnitude;
            public float Secondary;
            public float Remaining;
            public float TickRemaining;
            public float Duration;
        }

        private sealed class TargetHitState
        {
            public EcsAttackMode Mode;
            public float Time;
        }

        private readonly IReadOnlyList<PlayerSkillDefinition> _skills;
        private readonly Dictionary<string, int> _levels =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, RuntimeBuff> _playerBuffs =
            new Dictionary<string, RuntimeBuff>(StringComparer.Ordinal);
        private readonly Dictionary<EnemyController, Dictionary<string, RuntimeBuff>> _enemyBuffs =
            new Dictionary<EnemyController, Dictionary<string, RuntimeBuff>>();
        private readonly Dictionary<EnemyController, TargetHitState> _targetHitStates =
            new Dictionary<EnemyController, TargetHitState>();
        private readonly Dictionary<string, float> _skillCooldowns =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private int _rangedConsecutiveHits;
        private int _rangedHitCount;
        private int _rangedShotCount;
        private int _meleeHitCount;
        private int _totalHitCount;
        private float _lastHitTime = -1000f;
        private EcsAttackMode _lastHitMode;
        private bool _hasLastHitMode;
        private bool _shieldTriggeredThisRoom;
        private bool _suppressSecondaryEffects;

        public EcsAttackMode LastAttackMode => _hasLastHitMode ? _lastHitMode : EcsAttackMode.Ranged;

        public SkillRuntime(IReadOnlyList<PlayerSkillDefinition> skills)
        {
            _skills = skills ?? SkillCatalog.AllSkills;
        }

        public void Reset()
        {
            _levels.Clear();
            _playerBuffs.Clear();
            _enemyBuffs.Clear();
            _targetHitStates.Clear();
            _skillCooldowns.Clear();
            _rangedConsecutiveHits = 0;
            _rangedHitCount = 0;
            _rangedShotCount = 0;
            _meleeHitCount = 0;
            _totalHitCount = 0;
            _lastHitTime = -1000f;
            _hasLastHitMode = false;
            _shieldTriggeredThisRoom = false;
            _suppressSecondaryEffects = false;
        }

        public int GetLevel(string skillId)
        {
            return skillId != null && _levels.TryGetValue(skillId, out int level)
                ? level : 0;
        }

        public PlayerSkillDefinition Find(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            for (int i = 0; i < _skills.Count; i++)
                if (_skills[i].Id == skillId) return _skills[i];
            return SkillCatalog.FindSkill(skillId);
        }

        public int AddSkill(string skillId)
        {
            PlayerSkillDefinition skill = Find(skillId);
            if (skill == null) return 0;
            int level = GetLevel(skillId);
            if (level >= skill.MaxLevel) return level;
            level++;
            _levels[skillId] = level;
            return level;
        }

        public KeyValuePair<string, int>[] Snapshot()
        {
            var result = new KeyValuePair<string, int>[_levels.Count];
            int index = 0;
            foreach (KeyValuePair<string, int> pair in _levels)
                result[index++] = pair;
            Array.Sort(result, (left, right) => string.CompareOrdinal(left.Key, right.Key));
            return result;
        }

        public string[] PickFour()
        {
            var pool = new List<PlayerSkillDefinition>();
            for (int i = 0; i < _skills.Count; i++)
            {
                PlayerSkillDefinition skill = _skills[i];
                if (GetLevel(skill.Id) < skill.MaxLevel)
                    pool.Add(skill);
            }

            var picks = new List<string>(4);
            while (picks.Count < 4 && pool.Count > 0)
            {
                int totalWeight = 0;
                for (int i = 0; i < pool.Count; i++)
                    totalWeight += Mathf.Max(1, pool[i].Weight);
                int roll = UnityEngine.Random.Range(0, Mathf.Max(1, totalWeight));
                int selected = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    roll -= Mathf.Max(1, pool[i].Weight);
                    if (roll < 0)
                    {
                        selected = i;
                        break;
                    }
                }

                picks.Add(pool[selected].Id);
                pool.RemoveAt(selected);
            }

            return picks.ToArray();
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            var expiredPlayerBuffs = new List<string>();
            foreach (KeyValuePair<string, RuntimeBuff> pair in _playerBuffs)
            {
                pair.Value.Remaining -= deltaTime;
                if (pair.Value.Remaining <= 0f)
                    expiredPlayerBuffs.Add(pair.Key);
            }
            for (int i = 0; i < expiredPlayerBuffs.Count; i++)
                _playerBuffs.Remove(expiredPlayerBuffs[i]);

            var deadEnemies = new List<EnemyController>();
            foreach (KeyValuePair<EnemyController, Dictionary<string, RuntimeBuff>> entry
                     in _enemyBuffs)
            {
                EnemyController enemy = entry.Key;
                if (enemy == null || enemy.Health == null || enemy.Health.IsDead)
                {
                    deadEnemies.Add(enemy);
                    continue;
                }

                var expired = new List<string>();
                foreach (KeyValuePair<string, RuntimeBuff> buffEntry in entry.Value)
                {
                    RuntimeBuff buff = buffEntry.Value;
                    buff.Remaining -= deltaTime;
                    if (buff.Id == "BUFF-ENM-002")
                    {
                        buff.TickRemaining -= deltaTime;
                        if (buff.TickRemaining <= 0f)
                        {
                            float tickDamage = buff.Magnitude /
                                Mathf.Max(1f, buff.Duration / Mathf.Max(0.01f, buff.Secondary));
                            buff.TickRemaining += Mathf.Max(0.01f, buff.Secondary);
                            _suppressSecondaryEffects = true;
                            enemy.Health.TakeDamage(tickDamage);
                            _suppressSecondaryEffects = false;
                        }
                    }
                    if (buff.Remaining <= 0f)
                        expired.Add(buffEntry.Key);
                }
                for (int i = 0; i < expired.Count; i++)
                    entry.Value.Remove(expired[i]);
            }
            for (int i = 0; i < deadEnemies.Count; i++)
            {
                if (deadEnemies[i] != null)
                    _enemyBuffs.Remove(deadEnemies[i]);
            }

            var expiredCooldowns = new List<string>();
            foreach (KeyValuePair<string, float> pair in _skillCooldowns)
            {
                float remaining = pair.Value - deltaTime;
                if (remaining <= 0f) expiredCooldowns.Add(pair.Key);
                else _skillCooldowns[pair.Key] = remaining;
            }
            for (int i = 0; i < expiredCooldowns.Count; i++)
                _skillCooldowns.Remove(expiredCooldowns[i]);
        }

        public SkillModifierSnapshot BuildModifiers(GameManager game)
        {
            SkillModifierSnapshot snapshot = SkillModifierSnapshot.Default;

            foreach (RuntimeBuff buff in _playerBuffs.Values)
            {
                switch (buff.Id)
                {
                    case "BUFF-SUR-001":
                        snapshot.IncomingDamageMultiplier *= 1f - buff.Magnitude;
                        break;
                    case "BUFF-MOV-001":
                        snapshot.MoveSpeedMultiplier *= 1f + buff.Magnitude;
                        break;
                    case "BUFF-RNG-001":
                        snapshot.RangedDamageMultiplier *= 1f + buff.Magnitude;
                        break;
                    case "BUFF-MEL-001":
                        snapshot.MeleeIntervalMultiplier *= 1f - buff.Magnitude;
                        break;
                    case "BUFF-SYN-001":
                        snapshot.RangedIntervalMultiplier *= 1f - buff.Magnitude;
                        snapshot.MeleeIntervalMultiplier *= 1f - buff.Magnitude;
                        break;
                    case "BUFF-SYN-002":
                        snapshot.NextAttackDamageMultiplier *= 1f + buff.Magnitude;
                        break;
                    case "BUFF-SYN-003":
                        snapshot.AllDamageMultiplier *= 1f + buff.Magnitude;
                        break;
                    case "BUFF-MEL-002":
                        snapshot.MeleeRangeMultiplier *= 1f + buff.Magnitude;
                        break;
                    case "BUFF-UNI-001":
                        snapshot.RangedIntervalMultiplier *= 1f - buff.Magnitude;
                        snapshot.MeleeIntervalMultiplier *= 1f - buff.Magnitude;
                        break;
                }
            }

            PlayerController player = game == null ? null : game.Player;
            if (player != null && player.Health != null && !player.Health.IsDead)
            {
                PlayerSkillDefinition crowd = SkillFor(SkillBehavior.CrowdDamage);
                if (crowd != null && GetLevel(crowd.Id) > 0 &&
                    CountNearbyEnemies(player.transform.position, crowd.Radius) >= crowd.Count)
                {
                    snapshot.AllDamageMultiplier *= 1f + crowd.Value(GetLevel(crowd.Id));
                }

                PlayerSkillDefinition overdrive = SkillFor(SkillBehavior.HighHealthOverdrive);
                if (overdrive != null && GetLevel(overdrive.Id) > 0 &&
                    player.Health.Max > 0f &&
                    player.Health.Current / player.Health.Max >= overdrive.Threshold)
                {
                    snapshot.AllDamageMultiplier *= 1f + overdrive.Value(GetLevel(overdrive.Id));
                    snapshot.IncomingDamageMultiplier *= 1f +
                        overdrive.SecondaryValue(GetLevel(overdrive.Id));
                }
            }

            PlayerSkillDefinition pierce = SkillFor(SkillBehavior.RangedPierce);
            if (pierce != null && GetLevel(pierce.Id) > 0)
            {
                int level = GetLevel(pierce.Id);
                snapshot.RangedAdditionalTargets = Mathf.RoundToInt(pierce.Value(level));
                snapshot.RangedSubsequentDamageMultiplier = pierce.SecondaryValue(level);
            }

            return snapshot;
        }

        public float ModifyPlayerIncomingDamage(GameManager game, float amount)
        {
            if (amount <= 0f) return 0f;
            return amount * BuildModifiers(game).IncomingDamageMultiplier;
        }

        public float AbsorbPlayerDamage(float amount)
        {
            if (amount <= 0f || !_playerBuffs.TryGetValue("BUFF-SUR-002", out RuntimeBuff shield))
                return amount;

            float absorbed = Mathf.Min(amount, shield.Magnitude);
            shield.Magnitude -= absorbed;
            if (shield.Magnitude <= 0.001f)
                _playerBuffs.Remove("BUFF-SUR-002");
            return amount - absorbed;
        }

        public float ModifyEnemyIncomingDamage(EnemyController enemy, float amount)
        {
            if (enemy == null || amount <= 0f ||
                !_enemyBuffs.TryGetValue(enemy, out Dictionary<string, RuntimeBuff> buffs) ||
                !buffs.TryGetValue("BUFF-ENM-001", out RuntimeBuff vulnerable))
            {
                return amount;
            }

            return amount * (1f + vulnerable.Magnitude);
        }

        public void OnPlayerDamaged(GameManager game, float current, float maximum)
        {
            if (_shieldTriggeredThisRoom || maximum <= 0f) return;
            PlayerSkillDefinition skill = SkillFor(SkillBehavior.EmergencyShield);
            if (skill == null || GetLevel(skill.Id) <= 0 || current > maximum * skill.Threshold)
                return;

            _shieldTriggeredThisRoom = true;
            ApplyPlayerBuff("BUFF-SUR-002", skill.Value(GetLevel(skill.Id)), skill.Duration);
        }

        public void OnRoomCleared(PlayerController player)
        {
            _shieldTriggeredThisRoom = false;
            PlayerSkillDefinition heal = SkillFor(SkillBehavior.RoomHeal);
            if (heal != null && player != null && player.Health != null && GetLevel(heal.Id) > 0)
                player.Health.Heal(player.Health.Max * heal.Value(GetLevel(heal.Id)));
        }

        public void OnDodgeFinished(GameManager game, PlayerController player)
        {
            PlayerSkillDefinition reduction = SkillFor(SkillBehavior.DodgeDamageReduction);
            if (reduction != null && GetLevel(reduction.Id) > 0)
                ApplyPlayerBuff("BUFF-SUR-001", reduction.Value(GetLevel(reduction.Id)), reduction.Duration);

            PlayerSkillDefinition speed = SkillFor(SkillBehavior.DodgeMoveSpeed);
            if (speed != null && GetLevel(speed.Id) > 0)
                ApplyPlayerBuff("BUFF-MOV-001", speed.Value(GetLevel(speed.Id)), speed.Duration);

            PlayerSkillDefinition pulse = SkillFor(SkillBehavior.DodgePulse);
            if (pulse != null && GetLevel(pulse.Id) > 0 && player != null)
            {
                int level = GetLevel(pulse.Id);
                float radius = 1.5f + (level - 1) * 0.3f;
                game?.DamageEnemiesInRadius(player.transform.position, radius,
                    game.Config.MeleeDamage * pulse.Value(level), null);
            }
        }

        public void OnModeChanged(GameManager game, PlayerController player, EcsAttackMode mode,
            EcsAttackMode previousMode)
        {
            PlayerSkillDefinition attackSpeed = SkillFor(SkillBehavior.ModeAttackSpeed);
            if (attackSpeed != null && GetLevel(attackSpeed.Id) > 0 &&
                Ready(attackSpeed.Id))
            {
                _skillCooldowns[attackSpeed.Id] = attackSpeed.InternalCooldown;
                ApplyPlayerBuff("BUFF-SYN-001", attackSpeed.Value(GetLevel(attackSpeed.Id)),
                    attackSpeed.Duration);
            }

            PlayerSkillDefinition moveSpeed = SkillFor(SkillBehavior.ModeMoveSpeed);
            if (moveSpeed != null && GetLevel(moveSpeed.Id) > 0 && Ready(moveSpeed.Id))
            {
                _skillCooldowns[moveSpeed.Id] = moveSpeed.InternalCooldown;
                ApplyPlayerBuff("BUFF-MOV-001", moveSpeed.Value(GetLevel(moveSpeed.Id)),
                    moveSpeed.Duration);
            }

            PlayerSkillDefinition range = SkillFor(SkillBehavior.MeleeRange);
            if (range != null && GetLevel(range.Id) > 0 &&
                previousMode == EcsAttackMode.Ranged && mode == EcsAttackMode.Melee)
            {
                ApplyPlayerBuff("BUFF-MEL-002", range.Value(GetLevel(range.Id)), range.Duration);
            }
        }

        public void OnAttackFired(GameManager game, PlayerController player, EcsAttackMode mode,
            Vector2 aimDirection, float damage)
        {
            _lastHitMode = mode;
            _hasLastHitMode = true;

            if (mode == EcsAttackMode.Ranged)
            {
                _rangedShotCount++;
                PlayerSkillDefinition sideNote = SkillFor(SkillBehavior.RangedSideNote);
                if (sideNote != null && GetLevel(sideNote.Id) > 0 &&
                    _rangedShotCount % Mathf.Max(1, sideNote.Count) == 0)
                {
                    int level = GetLevel(sideNote.Id);
                    float angle = sideNote.SpreadAngle;
                    Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
                    Quaternion opposite = Quaternion.Euler(0f, 0f, -angle);
                    player.SpawnSkillProjectile(rotation * aimDirection,
                        damage * sideNote.Value(level), 1, 1f);
                    if (sideNote.ExtraCount > 1)
                        player.SpawnSkillProjectile(opposite * aimDirection,
                            damage * sideNote.Value(level), 1, 1f);
                }
            }
        }

        public void OnAttackMiss(EcsAttackMode mode)
        {
            if (mode == EcsAttackMode.Ranged)
                _rangedConsecutiveHits = 0;
        }

        public void OnAttackHit(GameManager game, PlayerController player, EcsAttackMode mode,
            EnemyController enemy, float baseDamage, Vector2 hitPosition)
        {
            if (enemy == null || enemy.Health == null) return;
            bool hadNextAttackBuff = _playerBuffs.ContainsKey("BUFF-SYN-002");
            if (mode == EcsAttackMode.Ranged)
            {
                _rangedConsecutiveHits++;
                _rangedHitCount++;
                _totalHitCount++;
                TriggerRangedEffects(game, player, enemy, baseDamage, hitPosition);
            }
            else
            {
                _meleeHitCount++;
                _totalHitCount++;
                TriggerMeleeEffects(game, player, enemy, baseDamage, hitPosition);
            }

            TriggerAlternatingEffects(game, player, mode, enemy, baseDamage, hitPosition);
            TriggerTotalHitEffects();
            if (hadNextAttackBuff)
                ConsumeNextAttackBuff();
            _lastHitMode = mode;
            _hasLastHitMode = true;
            _lastHitTime = Time.time;
        }

        public void OnEnemyKilled(GameManager game, PlayerController player, EnemyController enemy)
        {
            if (_suppressSecondaryEffects) return;
            if (LastAttackMode != EcsAttackMode.Melee) return;

            PlayerSkillDefinition speed = SkillFor(SkillBehavior.MeleeKillAttackSpeed);
            if (speed != null && GetLevel(speed.Id) > 0)
                ApplyPlayerBuff("BUFF-MEL-001", speed.Value(GetLevel(speed.Id)), speed.Duration);

            PlayerSkillDefinition move = SkillFor(SkillBehavior.MeleeKillMoveSpeed);
            if (move != null && GetLevel(move.Id) > 0)
                ApplyPlayerBuff("BUFF-MOV-001", move.Value(GetLevel(move.Id)), move.Duration);
        }

        public void ConsumeNextAttackBuff()
        {
            _playerBuffs.Remove("BUFF-SYN-002");
        }

        public void ConsumeMeleeRangeBuff()
        {
            _playerBuffs.Remove("BUFF-MEL-002");
        }

        private void TriggerRangedEffects(GameManager game, PlayerController player,
            EnemyController enemy, float baseDamage, Vector2 hitPosition)
        {
            PlayerSkillDefinition combo = SkillFor(SkillBehavior.RangedComboDamage);
            if (combo != null && GetLevel(combo.Id) > 0 &&
                _rangedConsecutiveHits >= combo.Count)
            {
                ApplyPlayerBuff("BUFF-RNG-001", combo.Value(GetLevel(combo.Id)), combo.Duration);
                _rangedConsecutiveHits = 0;
            }

            PlayerSkillDefinition echo = SkillFor(SkillBehavior.RangedEcho);
            if (echo != null && GetLevel(echo.Id) > 0 &&
                UnityEngine.Random.value <= echo.Value(GetLevel(echo.Id)))
            {
                DirectEnemyDamage(enemy, baseDamage * echo.SecondaryValue(GetLevel(echo.Id)));
            }

            PlayerSkillDefinition pulse = SkillFor(SkillBehavior.RangedPulse);
            if (pulse != null && GetLevel(pulse.Id) > 0 &&
                _rangedHitCount % Mathf.Max(1, pulse.Count) == 0)
            {
                int level = GetLevel(pulse.Id);
                float radius = 1.5f + (level - 1) * 0.25f;
                game?.DamageEnemiesInRadius(hitPosition, radius,
                    game.Config.RangedDamage * pulse.Value(level), enemy);
            }

            PlayerSkillDefinition vulnerable = SkillFor(SkillBehavior.EnemyVulnerability);
            if (vulnerable != null && GetLevel(vulnerable.Id) > 0)
                ApplyEnemyBuff(enemy, "BUFF-ENM-001", vulnerable.Value(GetLevel(vulnerable.Id)),
                    vulnerable.Duration, 0f);
        }

        private void TriggerMeleeEffects(GameManager game, PlayerController player,
            EnemyController enemy, float baseDamage, Vector2 hitPosition)
        {
            PlayerSkillDefinition knockback = SkillFor(SkillBehavior.MeleeKnockback);
            if (knockback != null && GetLevel(knockback.Id) > 0)
            {
                Vector2 direction = ((Vector2)enemy.transform.position - (Vector2)player.transform.position).normalized;
                enemy.ApplySkillKnockback(direction,
                    knockback.Value(GetLevel(knockback.Id)));
            }

            PlayerSkillDefinition combo = SkillFor(SkillBehavior.MeleeComboDamage);
            if (combo != null && GetLevel(combo.Id) > 0 &&
                _meleeHitCount % Mathf.Max(1, combo.Count) == 0)
            {
                DirectEnemyDamage(enemy, baseDamage * combo.Value(GetLevel(combo.Id)));
            }

            PlayerSkillDefinition dot = SkillFor(SkillBehavior.EnemyDamageOverTime);
            if (dot != null && GetLevel(dot.Id) > 0)
                ApplyEnemyBuff(enemy, "BUFF-ENM-002", dot.Value(GetLevel(dot.Id)),
                    dot.Duration, dot.TickInterval);

            PlayerSkillDefinition pulse = SkillFor(SkillBehavior.MeleePulse);
            if (pulse != null && GetLevel(pulse.Id) > 0 &&
                UnityEngine.Random.value <= pulse.Value(GetLevel(pulse.Id)))
            {
                int level = GetLevel(pulse.Id);
                float radius = 1.4f + (level - 1) * 0.2f;
                game?.DamageEnemiesInRadius(hitPosition, radius,
                    game.Config.MeleeDamage * pulse.SecondaryValue(level), enemy);
            }
        }

        private void TriggerAlternatingEffects(GameManager game, PlayerController player,
            EcsAttackMode mode, EnemyController enemy, float baseDamage, Vector2 hitPosition)
        {
            bool alternated = _hasLastHitMode && _lastHitMode != mode &&
                Time.time - _lastHitTime <= 4f;

            PlayerSkillDefinition next = SkillFor(SkillBehavior.AlternatingNextAttack);
            if (next != null && GetLevel(next.Id) > 0 && alternated)
                ApplyPlayerBuff("BUFF-SYN-002", next.Value(GetLevel(next.Id)), next.Duration);

            PlayerSkillDefinition damage = SkillFor(SkillBehavior.AlternatingDamage);
            if (damage != null && GetLevel(damage.Id) > 0 && alternated)
                ApplyPlayerBuff("BUFF-SYN-003", damage.Value(GetLevel(damage.Id)), damage.Duration);

            PlayerSkillDefinition mashup = SkillFor(SkillBehavior.SameTargetPulse);
            if (mashup != null && GetLevel(mashup.Id) > 0 &&
                enemy != null && _targetHitStates.TryGetValue(enemy, out TargetHitState previous) &&
                previous.Mode != mode && Time.time - previous.Time <= mashup.Window)
            {
                DirectAreaDamage(game, hitPosition, mashup.Radius,
                    baseDamage * mashup.Value(GetLevel(mashup.Id)), enemy);
            }

            if (enemy != null)
                _targetHitStates[enemy] = new TargetHitState { Mode = mode, Time = Time.time };
        }

        private void TriggerTotalHitEffects()
        {
            PlayerSkillDefinition skill = SkillFor(SkillBehavior.TotalHitAttackSpeed);
            if (skill != null && GetLevel(skill.Id) > 0 &&
                _totalHitCount % Mathf.Max(1, skill.Count) == 0)
            {
                ApplyPlayerBuff("BUFF-UNI-001", skill.Value(GetLevel(skill.Id)), skill.Duration);
            }
        }

        private void DirectEnemyDamage(EnemyController enemy, float damage)
        {
            if (enemy == null || enemy.Health == null || enemy.Health.IsDead || damage <= 0f)
                return;
            _suppressSecondaryEffects = true;
            enemy.Health.TakeDamage(damage);
            _suppressSecondaryEffects = false;
        }

        private void DirectAreaDamage(GameManager game, Vector2 center, float radius,
            float damage, EnemyController excluded)
        {
            game?.DamageEnemiesInRadius(center, radius, damage, excluded);
        }

        private void ApplyPlayerBuff(string id, float magnitude, float duration,
            float secondary = 0f)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!_playerBuffs.TryGetValue(id, out RuntimeBuff buff))
            {
                buff = new RuntimeBuff { Id = id };
                _playerBuffs[id] = buff;
            }
            buff.Magnitude = magnitude;
            buff.Secondary = secondary;
            buff.Duration = Mathf.Max(0.01f, duration);
            buff.Remaining = buff.Duration;
            buff.TickRemaining = Mathf.Max(0.01f, secondary);
        }

        private void ApplyEnemyBuff(EnemyController enemy, string id, float magnitude,
            float duration, float tickInterval)
        {
            if (enemy == null || string.IsNullOrEmpty(id)) return;
            if (!_enemyBuffs.TryGetValue(enemy, out Dictionary<string, RuntimeBuff> buffs))
            {
                buffs = new Dictionary<string, RuntimeBuff>(StringComparer.Ordinal);
                _enemyBuffs[enemy] = buffs;
            }
            if (!buffs.TryGetValue(id, out RuntimeBuff buff))
            {
                buff = new RuntimeBuff { Id = id };
                buffs[id] = buff;
            }
            buff.Magnitude = magnitude;
            buff.Duration = Mathf.Max(0.01f, duration);
            buff.Remaining = buff.Duration;
            buff.Secondary = Mathf.Max(0.01f, tickInterval);
            buff.TickRemaining = buff.Secondary;
        }

        private PlayerSkillDefinition SkillFor(SkillBehavior behavior)
        {
            for (int i = 0; i < _skills.Count; i++)
                if (_skills[i].Behavior == behavior) return _skills[i];
            return null;
        }

        private bool Ready(string skillId)
        {
            return !_skillCooldowns.TryGetValue(skillId, out float remaining) || remaining <= 0f;
        }

        private static int CountNearbyEnemies(Vector2 center, float radius)
        {
            int count = 0;
            float sqrRadius = radius * radius;
            EnemyController[] enemies = UnityEngine.Object.FindObjectsOfType<EnemyController>();
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyController enemy = enemies[i];
                if (enemy != null && enemy.Health != null && !enemy.Health.IsDead &&
                    ((Vector2)enemy.transform.position - center).sqrMagnitude <= sqrRadius)
                    count++;
            }
            return count;
        }
    }
}
