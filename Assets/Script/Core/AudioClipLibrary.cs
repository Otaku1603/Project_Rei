using UnityEngine;

namespace ThatGameJam.Core
{
    /// <summary>
    /// Runtime audio references for the sound effects stored under Assets/AudioClip.
    /// The asset itself lives in Resources so dynamically created game objects can
    /// resolve the original clips in both the editor and player builds.
    /// </summary>
    public sealed class AudioClipLibrary : ScriptableObject
    {
        [Header("Player")]
        public AudioClip PlayerRangedAttack;
        public AudioClip PlayerMeleeAttack;
        public AudioClip PlayerDamaged;
        public AudioClip PlayerDodge;

        [Header("Enemy")]
        public AudioClip EnemyAttackWarning;
        public AudioClip EnemyDamaged;
        public AudioClip EnemyDeath;
        public AudioClip EnemyBookAttack;
        public AudioClip EnemyStudentAttack;
        public AudioClip EnemyTeacherAttack;
        public AudioClip EnemyParentBossAttack;

        public AudioClip GetPlayerAttack(EcsAttackMode mode)
        {
            return mode == EcsAttackMode.Melee
                ? PlayerMeleeAttack
                : PlayerRangedAttack;
        }

        public AudioClip GetEnemyAttack(EcsEnemyKind kind)
        {
            switch (kind)
            {
                case EcsEnemyKind.StudentMelee:
                    return EnemyStudentAttack;
                case EcsEnemyKind.TeacherElite:
                    return EnemyTeacherAttack;
                case EcsEnemyKind.ParentBoss:
                    return EnemyParentBossAttack;
                default:
                    return EnemyBookAttack;
            }
        }
    }
}
