using UnityEngine;
using UnityEngine.UI;

namespace ThatGameJam.UI
{
    public enum GameLanguage
    {
        Chinese = 0,
        English = 1,
    }

    public static class GameLanguageSettings
    {
        private const string PreferenceKey = "ThatGameJam.Language";
        private static GameLanguage _cachedLanguage;
        private static GameLanguage _previousLanguage;
        private static bool _languageCached;
        private static bool _languageChangePending;

        private static readonly string[][] Phrases =
        {
            new[] { "受到的所有伤害提高", "damage taken from all sources increased" },
            new[] { "两种攻击间隔均缩短", "Both attack intervals reduced" },
            new[] { "半径", "Radius " },
            new[] { "成功闪避后", "After a successful dodge, " },
            new[] { "清理房间后", "After clearing a room, " },
            new[] { "下一次攻击伤害提高", "Next attack damage increased" },
            new[] { "移动速度提高", "Movement speed increased" },
            new[] { "攻击间隔缩短", "Attack interval reduced" },
            new[] { "受到伤害降低", "Damage taken reduced" },
            new[] { "基础攻击伤害", "base attack damage" },
            new[] { "基础远程伤害", "base ranged damage" },
            new[] { "基础近战伤害", "base melee damage" },
            new[] { "原命中伤害", "original hit damage" },
            new[] { "额外发射", "fires an extra" },
            new[] { "目标受到的", "Target's " },
            new[] { "提高至", "increased to" },
            new[] { "持续时间", "duration" },
            new[] { "最大生命值", "maximum health" },
            new[] { "生命值", "health" },
            new[] { "生命", "health" },
            new[] { "攻击速度", "attack speed" },
            new[] { "造成总计", "total damage" },
            new[] { "下一次", "Next " },
            new[] { "每第", "Every " },
            new[] { "命中后", "after a hit" },
            new[] { "的范围伤害", " area damage" },
            new[] { "闪避", "Dodge" },
            new[] { "闷音", "The Slip" },
            new[] { "调音", "Breathe Again" },
            new[] { "黄金甲", "Skin o' My Teeth" },
            new[] { "飘移", "Escape Velocity" },
            new[] { "渐强", "Four on the Floor" },
            new[] { "安可", "Encore" },
            new[] { "切分音", "Grace Note" },
            new[] { "五指死拳", "T.N.T." },
            new[] { "软肋", "Weak" },
            new[] { "电磁炮", "Pierce the Veil" },
            new[] { "回踢", "Beat It" },
            new[] { "速弹", "Shred" },
            new[] { "重拍", "Rimshot" },
            new[] { "耳虫", "Decay" },
            new[] { "闪击", "Don't Stop Me Now" },
            new[] { "雷霆万钧", "Thunderstruck" },
            new[] { "双踩", "Key Change" },
            new[] { "钟摆", "Pendulum" },
            new[] { "转调", "Kickstart" },
            new[] { "混搭", "Mashup" },
            new[] { "和声", "Harmony" },
            new[] { "扫弦", "Sweep" },
            new[] { "加力燃烧", "Presto" },
            new[] { "十面埋伏", "Mob Rules" },
            new[] { "怒放", "Hurts So Good" },
            new[] { "俯冲轰炸", "Aftershock" },
            new[] { "敌人类型与血量 · 暂无敌人", "Enemy type and HP · No enemies" },
            new[] { "Shift 切换 · 鼠标左键攻击", "Shift to switch · Left-click to attack" },
            new[] { "Esc 返回暂停菜单", "Esc: Return to pause menu" },
            new[] { "Esc 返回主菜单", "Esc: Return to main menu" },
            new[] { "Esc 返回游戏\n滚轮查看全部技能", "Esc: Resume\nScroll to view all skills" },
            new[] { "选择敌人类型与数量", "Choose enemy type and count" },
            new[] { "本局未获得技能", "No skills acquired this run" },
            new[] { "尚未获得技能", "No skill acquired yet" },
            new[] { "进入测试房间", "Enter Test Room" },
            new[] { "当前武器", "Current Weapon" },
            new[] { "音乐音量", "Music Volume" },
            new[] { "音效音量", "SFX Volume" },
            new[] { "键位绑定", "Key Bindings" },
            new[] { "键盘键位", "Keyboard" },
            new[] { "向前移动", "Move Forward" },
            new[] { "向后移动", "Move Backward" },
            new[] { "向左移动", "Move Left" },
            new[] { "向右移动", "Move Right" },
            new[] { "选择后进入下一房间。", "Choose to enter the next room." },
            new[] { "到达房间", "Room Reached" },
            new[] { "存活时间", "Time Survived" },
            new[] { "最后强化", "Last Upgrade" },
            new[] { "回到主菜单", "Main Menu" },
            new[] { "再来一局", "Play Again" },
            new[] { "下一房间 · 前往", "Next Room · Head " },
            new[] { "剩余敌人 ", "Enemies Remaining " },
            new[] { "敌人类型与血量", "Enemy Type and HP" },
            new[] { "房间 ", "Room " },
            new[] { "测试房间", "Test Room" },
            new[] { "书本文具", "Book & Stationery" },
            new[] { "学生近战", "Student (Melee)" },
            new[] { "老师精英", "Teacher Elite" },
            new[] { "家长BOSS", "Parent Boss" },
            new[] { "当前：", "Current: " },
            new[] { "分辨率", "Resolution" },
            new[] { "语言", "Language" },
            new[] { "确认", "Confirm" },
            new[] { "强化", "Upgrade" },
            new[] { "设置选项", "Settings" },
            new[] { "开始游戏", "Start Game" },
            new[] { "上次结算", "Last Result" },
            new[] { "退出游戏", "Quit Game" },
            new[] { "继续游戏", "Resume" },
            new[] { "返回主菜单", "Main Menu" },
            new[] { "重新开始", "Restart" },
            new[] { "游戏结束", "Game Over" },
            new[] { "持有技能", "Skills" },
            new[] { "空技能槽", "Empty Slot" },
            new[] { "暂无选项", "No Options" },
            new[] { "已选择", "Selected" },
            new[] { "暂无增益", "No Buffs" },
            new[] { "暂停中", "Paused" },
            new[] { "暂停", "Pause" },
            new[] { "效果", "Effects" },
            new[] { "闪避", "Dodge" },
            new[] { "电吉他", "Electric Guitar" },
            new[] { "远程形态", "Ranged Form" },
            new[] { "近战形态", "Melee Form" },
            new[] { "闪避中", "Dodging" },
            new[] { "就绪", "Ready" },
            new[] { "更多", "More" },
            new[] { "右侧", "Right" },
            new[] { "左侧", "Left" },
            new[] { "上方", "Above" },
            new[] { "下方", "Below" },
            new[] { "图标", "Icon" },
            new[] { "数量", "Count" },
            new[] { "波次 ", "Wave " },
            new[] { "关卡 ", "Stage " },
            new[] { "击杀数 ", "Kills " },
            new[] { "等级 ", "Lv " },
            new[] { "等级 —", "Lv —" },
            new[] { "类别  ", "Type  " },
            new[] { "攻击", "Attack" },
            new[] { "机动", "Mobility" },
            new[] { "生存", "Survival" },
            new[] { "属性", "Attribute" },
            new[] { "速度提高", "speed increased" },
            new[] { "间隔缩短", "interval reduced" },
            new[] { "伤害降低", "damage reduced" },
            new[] { "伤害提高", "damage increased" },
            new[] { "伤害", "damage" },
            new[] { "恢复", "Restore" },
            new[] { "提高", "increased" },
            new[] { "降低", "reduced" },
            new[] { "移动速度", "movement speed" },
            new[] { "远程", "ranged" },
            new[] { "近战", "melee" },
            new[] { "敌人", "enemy" },
            new[] { "目标", "target" },
            new[] { "攻击", "attack" },
            new[] { "持续", "for" },
            new[] { "秒", "sec" },
            new[] { "命中", "hit" },
            new[] { "概率", "chance" },
            new[] { "范围", "area" },
            new[] { "额外", "extra" },
            new[] { "投射物", "projectile" },
            new[] { "切换", "switch" },
            new[] { "状态", "mode" },
            new[] { "当前武器", "Current Weapon" },
            new[] { "鼠标左键", "left mouse button" },
            new[] { "最大 HP 的 ", "% of max HP " },
            new[] { "，", ", " },
            new[] { "。", "." },
            new[] { "；", "; " },
            new[] { "：", ": " },
            new[] { "（", "(" },
            new[] { "）", ")" },
        };

        public static GameLanguage CurrentLanguage
        {
            get
            {
                if (!_languageCached)
                {
                    int value = PlayerPrefs.GetInt(PreferenceKey, (int)GameLanguage.Chinese);
                    _cachedLanguage = value == (int)GameLanguage.English
                        ? GameLanguage.English : GameLanguage.Chinese;
                    _languageCached = true;
                }
                return _cachedLanguage;
            }
        }

        public static string LanguageName => CurrentLanguage == GameLanguage.English
            ? "English" : "中文";

        public static void Cycle(int delta)
        {
            int next = ((int)CurrentLanguage + delta) % 2;
            if (next < 0) next += 2;
            SetLanguage((GameLanguage)next);
        }

        public static void SetLanguage(GameLanguage language)
        {
            GameLanguage next = language == GameLanguage.English
                ? GameLanguage.English : GameLanguage.Chinese;
            GameLanguage current = CurrentLanguage;
            if (next != current)
            {
                if (_languageChangePending && next == _previousLanguage)
                    _languageChangePending = false;
                else
                {
                    _previousLanguage = current;
                    _languageChangePending = true;
                }
                _cachedLanguage = next;
            }
            PlayerPrefs.SetInt(PreferenceKey, (int)next);
            PlayerPrefs.Save();
        }

        public static string Translate(string value)
        {
            return TranslateBetween(value, GameLanguage.Chinese, CurrentLanguage);
        }

        private static string TranslateBetween(string value, GameLanguage sourceLanguage,
            GameLanguage targetLanguage)
        {
            if (string.IsNullOrEmpty(value) || sourceLanguage == targetLanguage) return value;
            bool english = targetLanguage == GameLanguage.English;
            for (int i = 0; i < Phrases.Length; i++)
            {
                string source = Phrases[i][english ? 0 : 1];
                string target = Phrases[i][english ? 1 : 0];
                if (!english && IsPunctuation(source)) continue;
                if (value.Contains(source)) value = value.Replace(source, target);
            }
            return value;
        }

        private static bool IsPunctuation(string value)
        {
            return value == ", " || value == "." || value == "; " ||
                value == ": " || value == "(" || value == ")";
        }

        public static void ApplyTo(Transform root)
        {
            if (root == null || !_languageChangePending) return;
            Text[] labels = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < labels.Length; i++)
                labels[i].text = TranslateBetween(labels[i].text,
                    _previousLanguage, CurrentLanguage);
            _languageChangePending = false;
        }
    }
}
