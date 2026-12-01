using UnityEngine;
using ThatGameJam.Data;

namespace ThatGameJam.Art
{
    /// <summary>
    /// Runtime art references shared by the dynamically-created player and enemies.
    /// The asset lives under Resources so tests and a normal scene start use the same
    /// art without requiring a scene-specific prefab reference.
    /// </summary>
    public sealed class GameArtLibrary : ScriptableObject
    {
        public Sprite PlayerIdle;
        public RuntimeAnimatorController CharacterAnimatorController;
        public AnimationClip RoleAttack;
        public AnimationClip RoleWalk;

        public Sprite ParentIdle;
        public AnimationClip ParentAttack;

        public Sprite BookIdle;
        public Sprite BookProjectile;
        public AnimationClip BookAttack;

        public Sprite StudentIdle;
        public AnimationClip StudentAttack;

        public Sprite TeacherIdle;
        public AnimationClip TeacherAttack;

        private static GameArtLibrary _cached;

        public static GameArtLibrary Load()
        {
            if (_cached == null)
            {
                _cached = Resources.Load<GameArtLibrary>("GameArtLibrary");
            }

            return _cached;
        }

        public Sprite GetEnemyIdle(EnemyType type)
        {
            switch (type)
            {
                case EnemyType.BookStationeryRanged:
                    return BookIdle;
                case EnemyType.TeacherElite:
                    return TeacherIdle;
                case EnemyType.ParentBoss:
                    return ParentIdle;
                default:
                    return StudentIdle;
            }
        }

        public AnimationClip GetEnemyAttack(EnemyType type)
        {
            switch (type)
            {
                case EnemyType.BookStationeryRanged:
                    return BookAttack;
                case EnemyType.TeacherElite:
                    return TeacherAttack;
                case EnemyType.ParentBoss:
                    return ParentAttack;
                default:
                    return StudentAttack;
            }
        }

        public string GetEnemyAttackState(EnemyType type)
        {
            switch (type)
            {
                case EnemyType.BookStationeryRanged:
                    return "ShuAttack";
                case EnemyType.TeacherElite:
                    return "teacherAttack";
                case EnemyType.ParentBoss:
                    return "Guai1attack";
                default:
                    return "StudentAttack";
            }
        }
    }
}
