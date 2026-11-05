using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThatGameJam.Data
{
    /// <summary>
    /// 全局集中配置：所有可调数值只在这里修改，不散落硬编码。
    /// 数值来自 docs 数值设计 Sheet 的"建议初始值 / 待验证"。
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

        [Header("敌人")]
        public EnemyStats ChaserEnemy = new EnemyStats
        {
            DisplayName = "追击型",
            MaxHp = 36f,
            MoveSpeed = 3.2f,
            Damage = 12f,
            AttackRange = 1.1f,
            AttackInterval = 1.5f,
            AttackWindup = 0.45f,
            AttackRecover = 0.45f,
            PreferredMinRange = 0f,
            PreferredMaxRange = 1.1f,
            ProjectileSpeed = 0f,
        };

        public EnemyStats RangedEnemy = new EnemyStats
        {
            DisplayName = "远程压制型",
            MaxHp = 44f,
            MoveSpeed = 2.4f,
            Damage = 8f,
            AttackRange = 10f,
            AttackInterval = 1.8f,
            AttackWindup = 0.6f,
            AttackRecover = 0.6f,
            PreferredMinRange = 6f,
            PreferredMaxRange = 8f,
            ProjectileSpeed = 7.5f,
        };

        [Header("房间配置（MAP-01/02/03）")]
        public List<RoomLayout> Rooms = new List<RoomLayout>();
    }

    [Serializable]
    public struct EnemyStats
    {
        public string DisplayName;
        public float MaxHp;
        public float MoveSpeed;
        public float Damage;
        public float AttackRange;
        public float AttackInterval;
        public float AttackWindup;
        public float AttackRecover;
        public float PreferredMinRange;
        public float PreferredMaxRange;
        public float ProjectileSpeed;
    }

    public enum EnemyType { Chaser, Ranged }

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
