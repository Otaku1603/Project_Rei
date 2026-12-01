using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThatGameJam.Data
{
    /// <summary>
    /// 全局集中配置：所有可调数值只在这里修改，不散落硬编码。
    /// 玩家数值沿用数值设计 Sheet；敌人原型和攻击档案对齐策划案中的
    /// EnemyConfig / EnemyAttackConfig 配置表，仍然保留为灰盒可调初始值。
    /// </summary>
    [CreateAssetMenu(menuName = "Rei/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("玩家 NUM-PL")]
        public float PlayerMaxHp = 100f;
        public float PlayerMoveSpeed = 5f;

        [Header("远程攻击 NUM-AT-R")]
        public float RangedDamage = 10f;
        public float RangedAttackInterval = 0.4f;
        public float ProjectileSpeed = 12f;
        public float ProjectileLifetime = 1.25f;

        [Header("近战攻击 NUM-AT-M")]
        public float MeleeDamage = 22f;
        public float MeleeAttackInterval = 0.8f;
        public float MeleeRange = 1.7f;
        public float MeleeArcDegrees = 110f;

        [Header("闪避 NUM-DG")]
        public float DodgeDistance = 2.8f;
        public float DodgeDuration = 0.28f;
        public float DodgeIFramesStart = 0.05f;
        public float DodgeIFramesEnd = 0.21f;
        public float DodgeCooldown = 1f;

        [Header("地图 NUM-MAP")]
        public Vector2 RoomSize = new Vector2(18f, 12f);
        public float SpawnSafeDistance = 5f;

        [Header("敌人配置（EnemyConfig）")]
        [Tooltip("ENM-02：学生近战小怪。保留 ChaserEnemy 字段名，兼容原有场景和测试。")]
        public EnemyStats ChaserEnemy = EnemyStats.CreateStudentMelee();

        [Tooltip("ENM-01：书本文具远程小怪。保留 RangedEnemy 字段名，兼容原有场景和测试。")]
        public EnemyStats RangedEnemy = EnemyStats.CreateBookStationeryRanged();

        [Tooltip("ENM-03：老师精英混合攻击。")]
        public EnemyStats TeacherEnemy = EnemyStats.CreateTeacherElite();

        [Tooltip("ENM-04：家长多阶段 BOSS。")]
        public EnemyStats ParentBossEnemy = EnemyStats.CreateParentBoss();

        [Header("房间配置（MAP-01/02/03）")]
        public List<RoomLayout> Rooms = new List<RoomLayout>();

        [Header("技能与 Buff（Rei 技能与 Buff 配置表）")]
        public List<PlayerSkillDefinition> Skills = new List<PlayerSkillDefinition>();
        public List<BuffDefinition> Buffs = new List<BuffDefinition>();
    }

    [Serializable]
    public struct EnemyStats
    {
        /// <summary>策划表中的 EnemyConfig.enemy_id。</summary>
        public string EnemyId;

        public string DisplayName;
        public int Tier;
        public float MaxHp;
        public float MoveSpeed;
        public float CollisionRadius;
        public int EarliestRoom;
        public int SpawnWeight;

        /// <summary>
        /// 旧版兼容字段。新逻辑优先读取 PrimaryAttack，保留这些字段是为了
        /// 让已有场景脚本和旧配置仍然能够创建敌人。
        /// </summary>
        public float Damage;
        public float AttackRange;
        public float AttackInterval;
        public float AttackWindup;
        public float AttackRecover;
        public float PreferredMinRange;
        public float PreferredMaxRange;
        public float ProjectileSpeed;

        /// <summary>近身攻击命中时的击退距离；0 表示不击退。</summary>
        public float KnockbackDistance;

        /// <summary>敌人的主要攻击，来自 EnemyAttackConfig 配置区。</summary>
        public EnemyAttackConfig PrimaryAttack;

        /// <summary>
        /// 可选的第二攻击。老师用它承载近身威压，BOSS 用它承载第二阶段招式。
        /// </summary>
        public EnemyAttackConfig SecondaryAttack;

        /// <summary>BOSS 第三阶段招式，普通敌人保持未配置。</summary>
        public EnemyAttackConfig TertiaryAttack;

        public static EnemyStats CreateBookStationeryRanged()
        {
            EnemyAttackConfig attack = EnemyAttackConfig.Create(
                "ENMATK-001", "ENM-01", EnemyAttackType.DirectProjectile,
                EnemyTargetRule.PlayerCurrentPosition, EnemyWarningType.FlashPoint,
                8f, 6f, 1.6f, 0.45f, 0.3f, 0.5f,
                projectileSpeed: 12f, projectileRadius: 0.14f,
                projectileLifetime: 0.9f);

            return new EnemyStats
            {
                EnemyId = "ENM-01",
                DisplayName = "书本文具·远程小怪",
                Tier = 1,
                MaxHp = 24f,
                // ENM-01 is deliberately faster than a student. Its floating
                // orbit keeps the player moving instead of parking at one point.
                MoveSpeed = 3.6f,
                CollisionRadius = 0.3f,
                EarliestRoom = 1,
                SpawnWeight = 8,
                Damage = attack.Damage,
                AttackRange = attack.EffectiveRange,
                AttackInterval = attack.AttackInterval,
                AttackWindup = attack.TelegraphDuration,
                AttackRecover = attack.RecoveryDuration,
                PreferredMinRange = 4.5f,
                PreferredMaxRange = 7f,
                ProjectileSpeed = attack.ProjectileSpeed,
                PrimaryAttack = attack,
            };
        }

        public static EnemyStats CreateStudentMelee()
        {
            EnemyAttackConfig attack = EnemyAttackConfig.Create(
                "ENMATK-002", "ENM-02", EnemyAttackType.MeleeRange,
                EnemyTargetRule.PlayerCurrentPosition, EnemyWarningType.MeleeCircle,
                1.1f, 12f, 1.5f, 0.45f, 0.2f, 0.5f);

            return new EnemyStats
            {
                EnemyId = "ENM-02",
                DisplayName = "学生·近战小怪",
                Tier = 2,
                MaxHp = 36f,
                MoveSpeed = 3.2f,
                CollisionRadius = 0.35f,
                EarliestRoom = 1,
                SpawnWeight = 10,
                Damage = attack.Damage,
                AttackRange = attack.EffectiveRange,
                AttackInterval = attack.AttackInterval,
                AttackWindup = attack.TelegraphDuration,
                AttackRecover = attack.RecoveryDuration,
                PreferredMinRange = 0f,
                PreferredMaxRange = attack.EffectiveRange,
                ProjectileSpeed = 0f,
                PrimaryAttack = attack,
            };
        }

        public static EnemyStats CreateTeacherElite()
        {
            EnemyAttackConfig piercingAttack = EnemyAttackConfig.Create(
                "ENMATK-003", "ENM-03", EnemyAttackType.PiercingLine,
                EnemyTargetRule.PlayerLockedPosition, EnemyWarningType.DirectionLine,
                10f, 18f, 2.2f, 0.6f, 0.2f, 0.8f,
                projectileSpeed: 16f, projectileRadius: 0.18f,
                projectileLifetime: 0.75f);

            // 策划表把老师定义为“远程穿刺 + 近身威压”混合敌人。
            // 近身档案沿用同一套伤害节奏，只改变判定形状，便于后续单独调参。
            EnemyAttackConfig pressureAttack = EnemyAttackConfig.Create(
                "ENMATK-003-CLOSE", "ENM-03", EnemyAttackType.MeleeRange,
                EnemyTargetRule.PlayerCurrentPosition, EnemyWarningType.MeleeCircle,
                1.65f, 18f, 2.2f, 0.35f, 0.2f, 0.6f);

            return new EnemyStats
            {
                EnemyId = "ENM-03",
                DisplayName = "老师·精英混合型",
                Tier = 3,
                MaxHp = 160f,
                MoveSpeed = 2f,
                CollisionRadius = 0.5f,
                EarliestRoom = 2,
                SpawnWeight = 6,
                KnockbackDistance = 1.8f,
                Damage = piercingAttack.Damage,
                AttackRange = piercingAttack.EffectiveRange,
                AttackInterval = piercingAttack.AttackInterval,
                AttackWindup = piercingAttack.TelegraphDuration,
                AttackRecover = piercingAttack.RecoveryDuration,
                PreferredMinRange = 3.5f,
                PreferredMaxRange = 8f,
                ProjectileSpeed = piercingAttack.ProjectileSpeed,
                PrimaryAttack = piercingAttack,
                SecondaryAttack = pressureAttack,
            };
        }

        public static EnemyStats CreateParentBoss()
        {
            EnemyAttackConfig shadowWaveAttack = EnemyAttackConfig.Create(
                "ENMATK-004", "ENM-04", EnemyAttackType.BossShadowWave,
                EnemyTargetRule.PlayerCurrentPosition, EnemyWarningType.FullArena,
                12f, 25f, 3f, 0.9f, 0.3f, 1.2f);
            EnemyAttackConfig piercingAttack = EnemyAttackConfig.Create(
                "ENMATK-004-PHASE2", "ENM-04", EnemyAttackType.BossPiercingLine,
                EnemyTargetRule.PlayerLockedPosition, EnemyWarningType.MultiLine,
                12f, 25f, 3f, 0.9f, 0.3f, 1.2f,
                projectileSpeed: 14f, projectileRadius: 0.22f,
                projectileLifetime: 1f);
            EnemyAttackConfig homingFireAttack = EnemyAttackConfig.Create(
                "ENMATK-004-PHASE3", "ENM-04", EnemyAttackType.BossHomingFire,
                EnemyTargetRule.PlayerCurrentPosition, EnemyWarningType.FlashPoint,
                12f, 25f, 3f, 0.9f, 0.3f, 1.2f,
                projectileSpeed: 4.2f, projectileRadius: 0.3f,
                projectileLifetime: 4f);

            return new EnemyStats
            {
                EnemyId = "ENM-04",
                DisplayName = "家长·BOSS",
                Tier = 4,
                MaxHp = 600f,
                MoveSpeed = 1.6f,
                CollisionRadius = 0.9f,
                EarliestRoom = 3,
                SpawnWeight = 3,
                KnockbackDistance = 2.2f,
                Damage = shadowWaveAttack.Damage,
                AttackRange = shadowWaveAttack.EffectiveRange,
                AttackInterval = shadowWaveAttack.AttackInterval,
                AttackWindup = shadowWaveAttack.TelegraphDuration,
                AttackRecover = shadowWaveAttack.RecoveryDuration,
                PreferredMinRange = 3f,
                PreferredMaxRange = 8f,
                ProjectileSpeed = homingFireAttack.ProjectileSpeed,
                PrimaryAttack = shadowWaveAttack,
                SecondaryAttack = piercingAttack,
                TertiaryAttack = homingFireAttack,
            };
        }
    }

    /// <summary>
    /// 房间波次使用的敌人原型。Chaser/Ranged 是旧 API 别名，分别对应
    /// ENM-02 学生和 ENM-01 书本文具，保留它们可以兼容已有场景配置。
    /// </summary>
    public enum EnemyType
    {
        BookStationeryRanged = 0,
        StudentMelee = 1,
        TeacherElite = 2,
        ParentBoss = 3,

        Ranged = BookStationeryRanged,
        Chaser = StudentMelee,
    }

    public enum EnemyAttackType
    {
        DirectProjectile,
        MeleeRange,
        PiercingLine,
        BossShadowWave,
        BossPiercingLine,
        BossHomingFire,
    }

    public enum EnemyTargetRule
    {
        PlayerCurrentPosition,
        PlayerLockedPosition,
    }

    public enum EnemyWarningType
    {
        FlashPoint,
        MeleeCircle,
        DirectionLine,
        FullArena,
        MultiLine,
    }

    /// <summary>
    /// 敌人攻击配置，对齐策划表 EnemyAttackConfig 的一行。
    /// 所有时间都使用秒；ActiveDuration 用于保证有效判定和后摇有明确边界。
    /// </summary>
    [Serializable]
    public struct EnemyAttackConfig
    {
        public string AttackConfigId;
        public string EnemyId;
        public EnemyAttackType AttackType;
        public EnemyTargetRule TargetRule;
        public EnemyWarningType WarningType;
        public float EffectiveRange;
        public float Damage;
        public float AttackInterval;
        public float TelegraphDuration;
        public float ActiveDuration;
        public float RecoveryDuration;
        public float ProjectileSpeed;
        public float ProjectileRadius;
        public float ProjectileLifetime;

        public bool IsConfigured => !string.IsNullOrEmpty(AttackConfigId);

        public static EnemyAttackConfig Create(string attackConfigId, string enemyId,
            EnemyAttackType attackType, EnemyTargetRule targetRule,
            EnemyWarningType warningType, float effectiveRange, float damage,
            float attackInterval, float telegraphDuration, float activeDuration,
            float recoveryDuration, float projectileSpeed = 0f,
            float projectileRadius = 0.15f, float projectileLifetime = 1f)
        {
            return new EnemyAttackConfig
            {
                AttackConfigId = attackConfigId,
                EnemyId = enemyId,
                AttackType = attackType,
                TargetRule = targetRule,
                WarningType = warningType,
                EffectiveRange = effectiveRange,
                Damage = damage,
                AttackInterval = attackInterval,
                TelegraphDuration = telegraphDuration,
                ActiveDuration = activeDuration,
                RecoveryDuration = recoveryDuration,
                ProjectileSpeed = projectileSpeed,
                ProjectileRadius = projectileRadius,
                ProjectileLifetime = projectileLifetime,
            };
        }
    }

    public static class EnemyConfigCatalog
    {
        public static EnemyStats Get(GameConfig config, EnemyType type)
        {
            if (config == null)
            {
                return default;
            }

            switch (type)
            {
                case EnemyType.BookStationeryRanged:
                    return config.RangedEnemy;
                case EnemyType.TeacherElite:
                    return config.TeacherEnemy;
                case EnemyType.ParentBoss:
                    return config.ParentBossEnemy;
                default:
                    return config.ChaserEnemy;
            }
        }
    }

    /// <summary>矩形障碍（中心 + 尺寸），世界坐标。</summary>
    [Serializable]
    public struct Obstacle
    {
        public Vector2 Center;
        public Vector2 Size;
    }

    /// <summary>一张房间布局数据：障碍、玩家出生点、各波次敌人。</summary>
    [Serializable]
    public sealed class RoomLayout
    {
        public string Name = "Room";
        public Vector2 PlayerSpawn; // 房间局部坐标（中心为原点）
        public List<Obstacle> Obstacles = new List<Obstacle>();
        public List<EnemyType> Wave1 = new List<EnemyType>();
        public List<EnemyType> Wave2 = new List<EnemyType>();
    }
}
