using UnityEngine;

namespace ThatGameJam.Data
{
    /// <summary>
    /// 在内存中生成默认配置（含 5 张地图模板 MAP-01 至 MAP-05），
    /// 记录玩法数据，美术地图由场景提供。
    /// </summary>
    public static class DefaultGameConfig
    {
        public static GameConfig Create()
        {
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            cfg.Skills.AddRange(SkillCatalog.AllSkills);
            cfg.Buffs.AddRange(SkillCatalog.AllBuffs);

            cfg.Rooms.Add(new RoomLayout
            {
                Name = "MAP-01 开阔型",
                PlayerSpawn = new Vector2(0f, -4f),
                // 第一间保留原来的两只近战敌人，兼容现有流程测试。
                Wave1 = { EnemyType.StudentMelee, EnemyType.StudentMelee },
            });

            cfg.Rooms.Add(new RoomLayout
            {
                Name = "MAP-02 中央障碍型",
                PlayerSpawn = new Vector2(0f, -4f),
                Obstacles =
                {
                    new Obstacle { Center = Vector2.zero, Size = new Vector2(4f, 2.4f) },
                },
                Wave1 = { EnemyType.StudentMelee, EnemyType.StudentMelee },
                Wave2 = { EnemyType.BookStationeryRanged, EnemyType.TeacherElite },
            });

            cfg.Rooms.Add(new RoomLayout
            {
                Name = "MAP-03 通道分区型",
                PlayerSpawn = new Vector2(-6f, -4f),
                Obstacles =
                {
                    new Obstacle { Center = new Vector2(-3f, 0.5f), Size = new Vector2(1.2f, 7f) },
                    new Obstacle { Center = new Vector2(3f, -0.5f), Size = new Vector2(1.2f, 7f) },
                },
                Wave1 = { EnemyType.StudentMelee, EnemyType.BookStationeryRanged },
                Wave2 = { EnemyType.TeacherElite },
            });

            // 新增地图模板（复用同一套房间系统，只加数据）
            cfg.Rooms.Add(new RoomLayout
            {
                Name = "MAP-04 四角柱型",
                PlayerSpawn = new Vector2(0f, -4f),
                Obstacles =
                {
                    new Obstacle { Center = new Vector2(-5f, 3f), Size = new Vector2(2f, 2f) },
                    new Obstacle { Center = new Vector2(5f, 3f), Size = new Vector2(2f, 2f) },
                    new Obstacle { Center = new Vector2(-5f, -3f), Size = new Vector2(2f, 2f) },
                    new Obstacle { Center = new Vector2(5f, -3f), Size = new Vector2(2f, 2f) },
                },
                Wave1 = { EnemyType.StudentMelee, EnemyType.BookStationeryRanged,
                    EnemyType.TeacherElite },
            });

            cfg.Rooms.Add(new RoomLayout
            {
                Name = "MAP-05 迷宫回廊型",
                PlayerSpawn = new Vector2(0f, -4f),
                Obstacles =
                {
                    new Obstacle { Center = new Vector2(-4f, 1.5f), Size = new Vector2(1f, 5f) },
                    new Obstacle { Center = new Vector2(4f, -1.5f), Size = new Vector2(1f, 5f) },
                    new Obstacle { Center = new Vector2(-3.6f, -3.5f), Size = new Vector2(2.4f, 1f) },
                    new Obstacle { Center = new Vector2(3.6f, -3.5f), Size = new Vector2(2.4f, 1f) },
                },
                Wave1 = { EnemyType.StudentMelee, EnemyType.StudentMelee,
                    EnemyType.BookStationeryRanged },
                Wave2 = { EnemyType.TeacherElite, EnemyType.ParentBoss },
            });

            return cfg;
        }
    }
}
