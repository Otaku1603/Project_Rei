using System;
using System.Collections.Generic;

namespace ThatGameJam.Data
{
    /// <summary>
    /// 技能表中的运行时行为类型。数值仍保留在 PlayerSkillDefinition，
    /// 这样候选池、UI 和战斗触发共用同一份正式配置。
    /// </summary>
    public enum SkillBehavior
    {
        DodgeDamageReduction,
        RoomHeal,
        EmergencyShield,
        DodgeMoveSpeed,
        RangedComboDamage,
        RangedEcho,
        RangedSideNote,
        RangedPulse,
        EnemyVulnerability,
        RangedPierce,
        MeleeKnockback,
        MeleeKillAttackSpeed,
        MeleeComboDamage,
        EnemyDamageOverTime,
        MeleeKillMoveSpeed,
        MeleePulse,
        ModeAttackSpeed,
        AlternatingNextAttack,
        ModeMoveSpeed,
        SameTargetPulse,
        AlternatingDamage,
        MeleeRange,
        TotalHitAttackSpeed,
        CrowdDamage,
        HighHealthOverdrive,
        DodgePulse,
    }

    [Serializable]
    public sealed class PlayerSkillDefinition
    {
        public string Id;
        public string Name;
        public string EnglishName;
        public string Category;
        public string Role;
        public string Trigger;
        public string Condition;
        public string Description;
        public string Logic;
        public string IconPath;
        public string BuffId;
        public SkillBehavior Behavior;
        public int MaxLevel = 3;
        public int Weight = 1;
        public float Duration;
        public float InternalCooldown;
        public float Threshold;
        public float Window;
        public float TickInterval;
        public float Radius;
        public float SpreadAngle;
        public int Count;
        public int ExtraCount;
        public float[] LevelValues = Array.Empty<float>();
        public float[] SecondaryValues = Array.Empty<float>();
        public string[] LevelDescriptions = Array.Empty<string>();

        public float Value(int level)
        {
            return Value(LevelValues, level);
        }

        public float SecondaryValue(int level)
        {
            return Value(SecondaryValues, level);
        }

        public string DescriptionAt(int level)
        {
            int index = Math.Max(1, Math.Min(MaxLevel, level)) - 1;
            if (LevelDescriptions != null && index < LevelDescriptions.Length &&
                !string.IsNullOrEmpty(LevelDescriptions[index]))
            {
                return LevelDescriptions[index];
            }

            return Description;
        }

        private static float Value(float[] values, int level)
        {
            if (values == null || values.Length == 0) return 0f;
            int index = Math.Max(1, Math.Min(3, level)) - 1;
            return values[Math.Min(index, values.Length - 1)];
        }
    }

    [Serializable]
    public sealed class BuffDefinition
    {
        public string Id;
        public string Name;
        public string Category;
        public string DurationType;
        public string SourceSkillIds;
        public string Description;
        public string RemovalRule;
    }

    /// <summary>正式技能与 Buff 目录，来源为 Rei_技能与Buff配置表.xlsx。</summary>
    public static class SkillCatalog
    {
        private static readonly List<PlayerSkillDefinition> Skills = CreateSkills();
        private static readonly List<BuffDefinition> Buffs = CreateBuffs();

        public static IReadOnlyList<PlayerSkillDefinition> AllSkills => Skills;
        public static IReadOnlyList<BuffDefinition> AllBuffs => Buffs;

        public static PlayerSkillDefinition FindSkill(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Skills.Count; i++)
                if (Skills[i].Id == id) return Skills[i];
            return null;
        }

        public static string NameOf(string id)
        {
            PlayerSkillDefinition skill = FindSkill(id);
            return skill == null ? id : skill.Name;
        }

        public static string DescriptionOf(string id, int level = 1)
        {
            PlayerSkillDefinition skill = FindSkill(id);
            return skill == null ? id : skill.DescriptionAt(level);
        }

        public static string IconKeyOf(string id)
        {
            PlayerSkillDefinition skill = FindSkill(id);
            return skill == null ? string.Empty : skill.IconPath;
        }

        private static PlayerSkillDefinition Skill(string id, string name, string en,
            string category, string role, string trigger, string condition,
            string description, string logic, string icon, string buff,
            SkillBehavior behavior, int weight, float[] values, float[] secondary,
            string[] levelDescriptions, float duration = 0f, float cooldown = 0f,
            float threshold = 0f, float window = 0f, float tick = 0f,
            float radius = 0f, float spread = 0f, int count = 0, int extra = 0)
        {
            return new PlayerSkillDefinition
            {
                Id = id,
                Name = name,
                EnglishName = en,
                Category = category,
                Role = role,
                Trigger = trigger,
                Condition = condition,
                Description = description,
                Logic = logic,
                IconPath = icon,
                BuffId = buff,
                Behavior = behavior,
                Weight = weight,
                Duration = duration,
                InternalCooldown = cooldown,
                Threshold = threshold,
                Window = window,
                TickInterval = tick,
                Radius = radius,
                SpreadAngle = spread,
                Count = count,
                ExtraCount = extra,
                LevelValues = values ?? Array.Empty<float>(),
                SecondaryValues = secondary ?? Array.Empty<float>(),
                LevelDescriptions = levelDescriptions ?? Array.Empty<string>(),
            };
        }

        private static List<PlayerSkillDefinition> CreateSkills()
        {
            return new List<PlayerSkillDefinition>
            {
                Skill("SKL-SUR-001", "闷音", "The Slip", "生存", "提高闪避后的容错",
                    "闪避成功触发", "闪避无敌帧成功规避一次敌方攻击后",
                    "成功闪避后，短时间降低受到的伤害。", "施加限时减伤 Buff。",
                    "Icon/Skill/skill_fade_to_black", "BUFF-SUR-001",
                    SkillBehavior.DodgeDamageReduction, 8,
                    new[] { 0.15f, 0.20f, 0.25f }, null,
                    new[] { "受到伤害降低 15%，持续 2.5 秒。", "受到伤害降低 20%，持续 2.5 秒。", "受到伤害降低 25%，持续 2.5 秒。" }, 2.5f),
                Skill("SKL-SUR-002", "调音", "Breathe Again", "生存", "提供房间间恢复",
                    "房间事件", "当前房间所有波次清理并进入强化选择时",
                    "清理房间后恢复一定比例的最大生命值。", "触发一次即时治疗。",
                    "Icon/Skill/skill_encore", string.Empty, SkillBehavior.RoomHeal, 9,
                    new[] { 0.08f, 0.12f, 0.16f }, null,
                    new[] { "恢复最大 HP 的 8%。", "恢复最大 HP 的 12%。", "恢复最大 HP 的 16%。" }),
                Skill("SKL-SUR-003", "黄金甲", "Skin o' My Teeth", "生存", "低生命值时提供一次防护",
                    "生命阈值触发", "玩家 HP 首次降至或低于 35% 最大 HP 时",
                    "陷入危急状态时获得一层临时护盾；每个房间最多触发一次。",
                    "施加护盾 Buff，每房间只触发一次。", "Icon/Skill/skill_second_wind", "BUFF-SUR-002",
                    SkillBehavior.EmergencyShield, 7, new[] { 20f, 30f, 40f }, null,
                    new[] { "获得 20 点护盾，最多持续 6 秒。", "获得 30 点护盾，最多持续 6 秒。", "获得 40 点护盾，最多持续 6 秒。" }, 6f, 0f, 0.35f),
                Skill("SKL-SUR-004", "飘移", "Escape Velocity", "生存", "提升闪避后的机动性",
                    "闪避触发", "闪避动作结束后", "闪避结束后短时间提高移动速度。",
                    "施加限时移速 Buff。", "Icon/Skill/skill_headroom", "BUFF-MOV-001",
                    SkillBehavior.DodgeMoveSpeed, 8, new[] { 0.12f, 0.16f, 0.20f }, null,
                    new[] { "移动速度提高 12%，持续 1.5 秒。", "移动速度提高 16%，持续 1.5 秒。", "移动速度提高 20%，持续 1.5 秒。" }, 1.5f),

                Skill("SKL-RNG-001", "渐强", "Four on the Floor", "远程", "奖励 Keytar 连续命中",
                    "连续命中触发", "远程攻击连续命中敌人达到 4 次；未命中则连击计数归零",
                    "连续远程命中后，短时间提高远程攻击伤害。", "连续命中达到门槛后施加远程伤害 Buff。",
                    "Icon/Skill/skill_feedback_loop", "BUFF-RNG-001", SkillBehavior.RangedComboDamage, 10,
                    new[] { 0.15f, 0.20f, 0.25f }, null,
                    new[] { "远程伤害提高 15%，持续 3 秒。", "远程伤害提高 20%，持续 3 秒。", "远程伤害提高 25%，持续 3 秒。" }, 3f, 0f, 0f, 0f, 0f, 0f, 0f, 4),
                Skill("SKL-RNG-002", "安可", "Encore", "远程", "增加远程命中收益",
                    "命中概率触发", "Keytar 投射物命中敌人时进行概率判定",
                    "远程命中有概率产生一次回声追加伤害。", "命中时按概率追加一次即时伤害。",
                    "Icon/Skill/skill_echo_chamber", string.Empty, SkillBehavior.RangedEcho, 8,
                    new[] { 0.18f, 0.22f, 0.26f }, new[] { 0.50f, 0.60f, 0.70f },
                    new[] { "18% 概率追加原命中伤害 50% 的回声伤害。", "22% 概率追加原命中伤害 60% 的回声伤害。", "26% 概率追加原命中伤害 70% 的回声伤害。" }),
                Skill("SKL-RNG-003", "切分音", "Grace Note", "远程", "改变远程弹道节奏与覆盖",
                    "攻击计数触发", "每第 4 次远程攻击发射时",
                    "每隔数次远程攻击，额外发射一枚侧向音符投射物。", "每第 4 发生成一枚侧向投射物。",
                    "Icon/Skill/skill_arpeggio", string.Empty, SkillBehavior.RangedSideNote, 8,
                    new[] { 0.60f, 0.70f, 0.80f }, null,
                    new[] { "每第 4 发额外发射 1 枚投射物，造成基础伤害的 60%。", "每第 4 发额外发射 1 枚投射物，造成基础伤害的 70%。", "每第 4 发额外发射 1 枚投射物，造成基础伤害的 80%。" }, 0f, 0f, 0f, 0f, 0f, 0f, 12f, 4, 1),
                Skill("SKL-RNG-004", "五指死拳", "T.N.T.", "远程", "强化群体清场能力",
                    "命中计数触发", "累计第 5 次远程命中时，在命中点触发脉冲",
                    "远程命中达到计数门槛后，在命中点产生一次范围脉冲。", "每第 5 次命中触发范围伤害。",
                    "Icon/Skill/skill_bass_drop", string.Empty, SkillBehavior.RangedPulse, 7,
                    new[] { 0.35f, 0.45f, 0.55f }, null,
                    new[] { "半径 1.5，造成远程基础伤害 35% 的范围伤害。", "半径 1.75，造成远程基础伤害 45% 的范围伤害。", "半径 2.0，造成远程基础伤害 55% 的范围伤害。" }, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 5),
                Skill("SKL-RNG-005", "软肋", "Weak", "远程", "为目标施加易伤标记",
                    "命中触发", "Keytar 投射物命中敌人时", "远程命中为目标施加短暂失谐标记，使其受到更多伤害。",
                    "对命中敌人施加易伤 Buff。", "Icon/Skill/skill_sidechain", "BUFF-ENM-001",
                    SkillBehavior.EnemyVulnerability, 9, new[] { 0.08f, 0.10f, 0.12f }, null,
                    new[] { "目标受到的所有伤害提高 8%，持续 2.5 秒。", "目标受到的所有伤害提高 10%，持续 2.5 秒。", "目标受到的所有伤害提高 12%，持续 2.5 秒。" }, 2.5f),
                Skill("SKL-RNG-006", "电磁炮", "Pierce the Veil", "远程", "提升远程穿透能力",
                    "攻击属性强化", "获得技能后持续生效", "Keytar 投射物可以穿透更多敌人。",
                    "修改远程投射物可命中的目标数量。", "Icon/Skill/skill_staccato", string.Empty,
                    SkillBehavior.RangedPierce, 7, new[] { 1f, 2f, 3f }, new[] { 0.80f, 0.85f, 0.90f },
                    new[] { "每枚投射物额外穿透 1 个目标；后续目标承受 80% 伤害。", "每枚投射物额外穿透 2 个目标；后续目标承受 85% 伤害。", "每枚投射物额外穿透 3 个目标；后续目标承受 90% 伤害。" }),

                Skill("SKL-MEL-001", "回踢", "Beat It", "近战", "增强近战打断与控场",
                    "近战命中触发", "电吉他挥砍命中可被击退的敌人时", "近战命中附带额外击退。",
                    "近战伤害结算后施加一次击退位移。", "Icon/Skill/skill_power_chord", string.Empty,
                    SkillBehavior.MeleeKnockback, 9, new[] { 0.8f, 1.0f, 1.2f }, null,
                    new[] { "击退距离提高至 0.8 单位。", "击退距离提高至 1.0 单位。", "击退距离提高至 1.2 单位。" }, 0.12f),
                Skill("SKL-MEL-002", "速弹", "Shred", "近战", "奖励近战击杀",
                    "近战击杀触发", "由电吉他近战攻击击杀敌人时", "近战击杀后，短时间提高近战攻击速度。",
                    "近战击杀时施加近战攻击间隔 Buff。", "Icon/Skill/skill_mosh_pit", "BUFF-MEL-001",
                    SkillBehavior.MeleeKillAttackSpeed, 9, new[] { 0.10f, 0.13f, 0.16f }, null,
                    new[] { "近战攻击间隔缩短 10%，持续 3 秒。", "近战攻击间隔缩短 13%，持续 3 秒。", "近战攻击间隔缩短 16%，持续 3 秒。" }, 3f),
                Skill("SKL-MEL-003", "重拍", "Rimshot", "近战", "奖励持续挥砍命中",
                    "命中计数触发", "每第 3 次成功命中的近战挥砍", "每第三次有效近战命中触发一次更重的追加伤害。",
                    "每第 3 次对本次命中目标追加伤害。", "Icon/Skill/skill_breakdown", string.Empty,
                    SkillBehavior.MeleeComboDamage, 8, new[] { 0.50f, 0.65f, 0.80f }, null,
                    new[] { "每第 3 次近战命中追加 50% 基础近战伤害。", "每第 3 次近战命中追加 65% 基础近战伤害。", "每第 3 次近战命中追加 80% 基础近战伤害。" }, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 3),
                Skill("SKL-MEL-004", "耳虫", "Decay", "近战", "为敌人附加持续伤害",
                    "近战命中触发", "电吉他挥砍命中敌人时", "近战命中使敌人受到持续噪声侵蚀伤害。",
                    "对命中敌人施加周期伤害 Buff。", "Icon/Skill/skill_noise_bleed", "BUFF-ENM-002",
                    SkillBehavior.EnemyDamageOverTime, 8, new[] { 4f, 6f, 8f }, null,
                    new[] { "2 秒内造成总计 4 点持续伤害。", "2 秒内造成总计 6 点持续伤害。", "2 秒内造成总计 8 点持续伤害。" }, 2f, 0f, 0f, 0f, 0.5f),
                Skill("SKL-MEL-005", "闪击", "Don't Stop Me Now", "近战", "奖励近战击杀后的走位",
                    "近战击杀触发", "由电吉他近战攻击击杀敌人时", "近战击杀后短时间提高移动速度，便于调整站位。",
                    "近战击杀时施加移动速度 Buff。", "Icon/Skill/skill_circle_pit", "BUFF-MOV-001",
                    SkillBehavior.MeleeKillMoveSpeed, 8, new[] { 0.10f, 0.14f, 0.18f }, null,
                    new[] { "移动速度提高 10%，持续 2.5 秒。", "移动速度提高 14%，持续 2.5 秒。", "移动速度提高 18%，持续 2.5 秒。" }, 2.5f),
                Skill("SKL-MEL-006", "雷霆万钧", "Thunderstruck", "近战", "增加近战群体伤害",
                    "概率触发", "近战挥砍命中至少一个敌人时进行概率判定", "近战命中有概率释放一次短距离反馈冲击。",
                    "近战命中时概率触发范围伤害。", "Icon/Skill/skill_feedback_scream", string.Empty,
                    SkillBehavior.MeleePulse, 7, new[] { 0.15f, 0.20f, 0.25f }, new[] { 0.30f, 0.40f, 0.50f },
                    new[] { "15% 概率触发半径 1.4 的冲击，造成 30% 基础近战伤害。", "20% 概率触发半径 1.6 的冲击，造成 40% 基础近战伤害。", "25% 概率触发半径 1.8 的冲击，造成 50% 基础近战伤害。" }, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0),

                Skill("SKL-SYN-001", "双踩", "Key Change", "双状态协同", "鼓励使用 Shift 主动切换",
                    "状态切换触发", "远程 / 近战状态成功切换时；技能自身触发间隔 3 秒",
                    "切换攻击状态后，短时间提高远程与近战攻击速度。", "施加双模式攻速 Buff。",
                    "Icon/Skill/skill_gear_shift", "BUFF-SYN-001", SkillBehavior.ModeAttackSpeed, 9,
                    new[] { 0.10f, 0.12f, 0.14f }, null,
                    new[] { "两种攻击间隔均缩短 10%，持续 2 秒。", "两种攻击间隔均缩短 12%，持续 2 秒。", "两种攻击间隔均缩短 14%，持续 2 秒。" }, 2f, 3f),
                Skill("SKL-SYN-002", "钟摆", "Pendulum", "双状态协同", "奖励远近战交替命中",
                    "交替命中触发", "在 4 秒窗口内先后以远程与近战攻击命中敌人",
                    "远近战交替命中后，下一次有效攻击获得伤害强化。", "施加一次性下一击 Buff。",
                    "Icon/Skill/skill_call_response", "BUFF-SYN-002", SkillBehavior.AlternatingNextAttack, 9,
                    new[] { 0.30f, 0.40f, 0.50f }, null,
                    new[] { "下一次攻击伤害提高 30%，最多保留 4 秒。", "下一次攻击伤害提高 40%，最多保留 4 秒。", "下一次攻击伤害提高 50%，最多保留 4 秒。" }, 4f, 0f, 0f, 4f),
                Skill("SKL-SYN-003", "转调", "Kickstart", "双状态协同", "提升切换后的机动性",
                    "状态切换触发", "远程 / 近战状态成功切换时；技能自身触发间隔 2 秒",
                    "切换攻击状态后短时间提高移动速度。", "施加移动速度 Buff。",
                    "Icon/Skill/skill_crossfade", "BUFF-MOV-001", SkillBehavior.ModeMoveSpeed, 8,
                    new[] { 0.12f, 0.16f, 0.20f }, null,
                    new[] { "移动速度提高 12%，持续 1.5 秒。", "移动速度提高 16%，持续 1.5 秒。", "移动速度提高 20%，持续 1.5 秒。" }, 1.5f, 2f),
                Skill("SKL-SYN-004", "混搭", "Mashup", "双状态协同", "奖励同一目标上的远近战衔接",
                    "交替攻击触发", "同一敌人在 3 秒内先后受到远程与近战攻击命中",
                    "对同一目标交替使用 Keytar 与电吉他，会引发一次混合回响伤害。", "同一目标交替命中触发范围伤害。",
                    "Icon/Skill/skill_remix", string.Empty, SkillBehavior.SameTargetPulse, 7,
                    new[] { 0.20f, 0.30f, 0.40f }, null,
                    new[] { "触发回响脉冲，造成基础攻击伤害 20% 的范围伤害。", "触发回响脉冲，造成基础攻击伤害 30% 的范围伤害。", "触发回响脉冲，造成基础攻击伤害 40% 的范围伤害。" }, 0f, 0f, 0f, 3f, 0f, 1.5f),
                Skill("SKL-SYN-005", "和声", "Harmony", "双状态协同", "奖励混合攻击模式的持续输出",
                    "交替命中触发", "4 秒内分别以远程与近战攻击成功命中至少一次",
                    "远近战交替命中后，短时间提高两种攻击的伤害。", "完成交替后施加双模式伤害 Buff。",
                    "Icon/Skill/skill_stereo_field", "BUFF-SYN-003", SkillBehavior.AlternatingDamage, 8,
                    new[] { 0.08f, 0.12f, 0.16f }, null,
                    new[] { "远程与近战伤害均提高 8%，持续 3 秒。", "远程与近战伤害均提高 12%，持续 3 秒。", "远程与近战伤害均提高 16%，持续 3 秒。" }, 3f, 0f, 0f, 4f),
                Skill("SKL-SYN-006", "扫弦", "Sweep", "双状态协同", "提升切入近战时的攻击覆盖",
                    "状态切换触发", "从远程状态切换至近战状态时",
                    "从 Keytar 切换为电吉他后，下一次挥砍获得更大的攻击范围。", "施加一次性近战范围 Buff。",
                    "Icon/Skill/skill_drop_d", "BUFF-MEL-002", SkillBehavior.MeleeRange, 7,
                    new[] { 0.10f, 0.15f, 0.20f }, null,
                    new[] { "下一次近战挥砍范围提高 10%，最多保留 3 秒。", "下一次近战挥砍范围提高 15%，最多保留 3 秒。", "下一次近战挥砍范围提高 20%，最多保留 3 秒。" }, 3f),

                Skill("SKL-UNI-001", "加力燃烧", "Presto", "通用", "提升连续输出效率",
                    "攻击计数触发", "任意攻击模式累计成功命中 5 次敌人时",
                    "连续命中达到次数后，两种攻击模式均短时间加快。", "累计命中达到门槛后施加双模式攻速 Buff。",
                    "Icon/Skill/skill_metronome", "BUFF-UNI-001", SkillBehavior.TotalHitAttackSpeed, 8,
                    new[] { 0.08f, 0.10f, 0.12f }, null,
                    new[] { "两种攻击间隔均缩短 8%，持续 3 秒。", "两种攻击间隔均缩短 10%，持续 3 秒。", "两种攻击间隔均缩短 12%，持续 3 秒。" }, 3f, 0f, 0f, 0f, 0f, 0f, 0f, 5),
                Skill("SKL-UNI-002", "十面埋伏", "Mob Rules", "通用", "鼓励在敌群中保持主动输出",
                    "范围条件触发", "玩家周围 4 单位范围内存在至少 3 名存活敌人时持续生效",
                    "被多个敌人包围时，玩家造成的伤害提高。", "满足范围条件时应用被动倍率。",
                    "Icon/Skill/skill_wall_of_sound", string.Empty, SkillBehavior.CrowdDamage, 7,
                    new[] { 0.08f, 0.12f, 0.16f }, null,
                    new[] { "范围内有至少 3 名敌人时，造成伤害提高 8%。", "范围内有至少 3 名敌人时，造成伤害提高 12%。", "范围内有至少 3 名敌人时，造成伤害提高 16%。" }, 0f, 0f, 0f, 0f, 0f, 4f, 0f, 3),
                Skill("SKL-UNI-003", "怒放", "Hurts So Good", "通用", "以承伤风险换取高输出",
                    "生命阈值条件触发", "玩家当前 HP 高于或等于最大 HP 的 70% 时生效",
                    "保持较高生命值时提升输出，但受到的伤害也会增加。", "满足生命阈值时应用复合倍率。",
                    "Icon/Skill/skill_overdrive", "BUFF-UNI-002", SkillBehavior.HighHealthOverdrive, 7,
                    new[] { 0.10f, 0.14f, 0.18f }, new[] { 0.05f, 0.07f, 0.09f },
                    new[] { "伤害提高 10%，受到的伤害提高 5%。", "伤害提高 14%，受到的伤害提高 7%。", "伤害提高 18%，受到的伤害提高 9%。" }, 0f, 0f, 0.70f),
                Skill("SKL-UNI-004", "俯冲轰炸", "Aftershock", "通用", "强化闪避的空间反击能力",
                    "闪避结束触发", "玩家完成一次闪避动作时", "闪避结束时释放一次近距离冲击波。",
                    "闪避结束时造成一次即时范围伤害。", "Icon/Skill/skill_sonic_boom", string.Empty,
                    SkillBehavior.DodgePulse, 8, new[] { 0.30f, 0.40f, 0.50f }, null,
                    new[] { "释放半径 1.5 的冲击波，造成基础近战伤害 30%。", "释放半径 1.8 的冲击波，造成基础近战伤害 40%。", "释放半径 2.1 的冲击波，造成基础近战伤害 50%。" }, 0f, 0f, 0f, 0f, 0f, 1.5f),
            };
        }

        private static List<BuffDefinition> CreateBuffs()
        {
            return new List<BuffDefinition>
            {
                new BuffDefinition { Id = "BUFF-SUR-001", Name = "闪避减伤", Category = "防护状态", DurationType = "限时", SourceSkillIds = "SKL-SUR-001", Description = "受到伤害乘算降低", RemovalRule = "持续时间结束 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-SUR-002", Name = "应急护盾", Category = "防护状态", DurationType = "限时 / 护盾值耗尽", SourceSkillIds = "SKL-SUR-003", Description = "吸收即将受到的伤害", RemovalRule = "护盾耗尽 / 超时 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-MOV-001", Name = "移动加速", Category = "属性增益", DurationType = "限时", SourceSkillIds = "SKL-SUR-004; SKL-MEL-005; SKL-SYN-003", Description = "移动速度乘算提高", RemovalRule = "持续时间结束 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-RNG-001", Name = "远程伤害提升", Category = "属性增益", DurationType = "限时", SourceSkillIds = "SKL-RNG-001", Description = "远程攻击伤害乘算提高", RemovalRule = "持续时间结束 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-MEL-001", Name = "近战攻速提升", Category = "属性增益", DurationType = "限时", SourceSkillIds = "SKL-MEL-002", Description = "近战攻击间隔缩短", RemovalRule = "持续时间结束 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-SYN-001", Name = "双模式攻速提升", Category = "属性增益", DurationType = "限时", SourceSkillIds = "SKL-SYN-001", Description = "远程与近战攻击间隔缩短", RemovalRule = "持续时间结束 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-SYN-002", Name = "下一击伤害强化", Category = "攻击增益", DurationType = "一次性 / 限时", SourceSkillIds = "SKL-SYN-002", Description = "下一次有效攻击伤害提高", RemovalRule = "下一次攻击 / 超时 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-ENM-001", Name = "易伤标记", Category = "敌方减益", DurationType = "限时", SourceSkillIds = "SKL-RNG-005", Description = "目标受到所有伤害提高", RemovalRule = "持续时间结束 / 敌人死亡" },
                new BuffDefinition { Id = "BUFF-ENM-002", Name = "噪声持续伤害", Category = "敌方减益", DurationType = "周期结算 / 限时", SourceSkillIds = "SKL-MEL-004", Description = "目标周期受到固定伤害", RemovalRule = "持续时间结束 / 敌人死亡" },
                new BuffDefinition { Id = "BUFF-SYN-003", Name = "双模式伤害提升", Category = "攻击增益", DurationType = "限时", SourceSkillIds = "SKL-SYN-005", Description = "远程与近战伤害提高", RemovalRule = "持续时间结束 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-MEL-002", Name = "近战范围强化", Category = "攻击增益", DurationType = "一次性 / 限时", SourceSkillIds = "SKL-SYN-006", Description = "下一次近战攻击范围提高", RemovalRule = "下一次近战攻击 / 超时 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-UNI-001", Name = "连续命中加速", Category = "属性增益", DurationType = "限时", SourceSkillIds = "SKL-UNI-001", Description = "远程与近战攻击间隔缩短", RemovalRule = "持续时间结束 / 玩家死亡" },
                new BuffDefinition { Id = "BUFF-UNI-002", Name = "高生命过载", Category = "复合状态", DurationType = "条件维持", SourceSkillIds = "SKL-UNI-003", Description = "高生命时提高输出并增加承伤", RemovalRule = "生命低于阈值 / 玩家死亡" },
            };
        }
    }
}
