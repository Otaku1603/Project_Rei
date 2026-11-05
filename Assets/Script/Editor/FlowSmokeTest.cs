#if UNITY_EDITOR
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ThatGameJam.Enemy;
using ThatGameJam.Game;
using ThatGameJam.Player;
using ThatGameJam.Rooms;
using ThatGameJam.UI;
using ThatGameJam.Data;

namespace ThatGameJam.EditorTools
{
    /// <summary>
    /// Deterministic smoke suite. It runs in a fresh scene and invokes the same
    /// state-machine methods as Play mode, including a real doorway crossing.
    /// </summary>
    public static class FlowSmokeTest
    {
        private const string ResultFile = "Logs/smoke_result.txt";

        [MenuItem("Tools/Rei/Run Flow Smoke Test")]
        public static void Run()
        {
            var failures = 0;
            var output = new System.Text.StringBuilder();
            output.AppendLine("=== FlowSmokeTest ===");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Time.timeScale = 1f;

            var gameObject = new GameObject("GameManager");
            var game = gameObject.AddComponent<GameManager>();
            game.InitializeRuntime();
            try
            {
                Check(game.State == GameManager.GameState.MainMenu, "初始为主菜单", output, ref failures);
                Check(game.Config != null, "配置已创建", output, ref failures);
                Check(game.UI != null, "UI 组件已挂载", output, ref failures);
                Check(Object.FindObjectOfType<Canvas>() != null, "UGUI Canvas 已生成",
                    output, ref failures);
                Check(GameObject.Find("Rei UI/Main Menu") != null, "开局入口可见",
                    output, ref failures);

                game.StartRun();
                game.UI.RefreshNow();
                Check(GameObject.Find("Rei UI/HUD") != null, "战斗 HUD 可见",
                    output, ref failures);
                CheckLayoutInsideCanvas(game.UI, output, ref failures);
                Check(game.State == GameManager.GameState.Playing, "进入战斗", output, ref failures);
                Check(game.Player != null && game.Player.Health != null, "玩家已生成",
                    output, ref failures);
                Check(game.ActiveRoom != null && game.ActiveRoom.Grid == Vector2Int.zero,
                    "初始房间生成", output, ref failures);
                Check(Object.FindObjectsOfType<RoomController>().Length == 1,
                    "仅生成当前房间", output, ref failures);
                Check(game.ActiveRoom.GetPathfinder().IsWalkable(game.Player.transform.position),
                    "玩家出生点可通行", output, ref failures);
                CheckEnemyPathfinding(game, output, ref failures);

                game.PauseGame();
                Check(game.State == GameManager.GameState.Paused && Time.timeScale == 0f,
                    "暂停冻结游戏", output, ref failures);
                game.ResumeGame();
                Check(game.State == GameManager.GameState.Playing && Time.timeScale == 1f,
                    "恢复回到战斗", output, ref failures);

                CheckRoomFlow(game, output, ref failures);
                Check(game.KillCount >= 2, "击杀数已统计", output, ref failures);

                game.Player.Health.Invincible = false;
                game.Player.Health.TakeDamage(99999f);
                game.UI.RefreshNow();
                Check(game.State == GameManager.GameState.GameOver, "死亡进入结算",
                    output, ref failures);
                Check(GameObject.Find("Rei UI/Game Over") != null, "结算界面可见",
                    output, ref failures);
                CheckGameOverLayout(game.UI, output, ref failures);
                game.ReturnToMainMenu();
                game.UI.RefreshNow();
                Check(game.State == GameManager.GameState.MainMenu, "回到主菜单",
                    output, ref failures);
                Check(Object.FindObjectsOfType<RoomController>().Length == 0, "房间已清理",
                    output, ref failures);
                Check(Object.FindObjectsOfType<EnemyController>().Length == 0, "敌人已清理",
                    output, ref failures);
                Check(Object.FindObjectsOfType<PlayerController>().Length == 0, "玩家已清理",
                    output, ref failures);
                Check(game.UI != null && Object.FindObjectOfType<Canvas>() != null,
                    "返回菜单后 UI 仍可用", output, ref failures);
            }
            catch (System.Exception exception)
            {
                output.AppendLine("异常: " + exception);
                failures++;
            }
            finally
            {
                Time.timeScale = 1f;
                if (failures == 0)
                    output.AppendLine("全部通过");
                else
                    output.AppendLine($"失败 {failures} 项");
                System.IO.File.WriteAllText(ResultFile, output.ToString());
                Debug.Log(output.ToString());
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity",
                    OpenSceneMode.Single);
            }
        }

        private static void CheckRoomFlow(GameManager game, System.Text.StringBuilder output,
            ref int failures)
        {
            for (int index = 0; index < 2; index++)
            {
                var oldRoom = game.ActiveRoom;
                int expectedWaves = oldRoom.TotalWaves;
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>())
                    if (enemy != null && enemy.Health != null)
                        enemy.Health.TakeDamage(99999f);

                for (int wave = 2; wave <= expectedWaves; wave++)
                {
                    if (game.State != GameManager.GameState.Playing) break;
                    oldRoom.StartWaveForTest(wave - 1);
                    foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>())
                        if (enemy != null && enemy.Health != null)
                            enemy.Health.TakeDamage(99999f);
                }

                Check(game.State == GameManager.GameState.UpgradeChoice,
                    "清空全部波次后进入四选一", output, ref failures);
                Check(game.PendingUpgrades != null && game.PendingUpgrades.Length == 4,
                    "显示四个强化", output, ref failures);

                if (game.State != GameManager.GameState.UpgradeChoice) return;
                game.UI.RefreshNow();
                Check(GameObject.Find("Rei UI/Upgrade") != null, "四选一界面可见",
                    output, ref failures);
                game.ChooseUpgrade(0);
                Check(game.State == GameManager.GameState.Playing, "选强化后回到战斗",
                    output, ref failures);
                Check(game.PendingRoom != null, "下一房间已预生成", output, ref failures);
                Check(game.ActiveRoom == oldRoom, "踏入前仍以旧房间为当前房",
                    output, ref failures);
                Check(Object.FindObjectsOfType<RoomController>().Length == 2,
                    "拼接时新旧房间共存", output, ref failures);

                RoomController nextRoom = game.PendingRoom;
                Check(Vector2Int.Distance(nextRoom.Grid, oldRoom.Grid) == 1f,
                    "下一房间与旧房间相邻", output, ref failures);

                Dir travelDirection = DirectionFromTo(oldRoom.Grid, nextRoom.Grid);
                Vector2 entry = oldRoom.GetSidePoint(travelDirection);
                Rigidbody2D body = game.Player.GetComponent<Rigidbody2D>();
                body.position = entry;
                game.Player.transform.position = entry;

                Invoke(game, "CheckRoomTransition");
                Check(game.ActiveRoom == nextRoom && game.PendingRoom == null,
                    "跨门后切换当前房", output, ref failures);
                Check(!nextRoom.HasOpening(RoomController.Opposite(travelDirection)),
                    "入房后入口门已封闭", output, ref failures);
                Check(nextRoom.OpeningCount == 0,
                    "入房后房间边缘全部封闭", output, ref failures);
                Check(Vector2.Distance(game.Player.transform.position, nextRoom.Center) > 2f,
                    "跨门后不强制回到房间中心", output, ref failures);
                Check(!oldRoom || !oldRoom.gameObject.activeInHierarchy,
                    "旧房不再参与运行", output, ref failures);
                Check(nextRoom.IsActive, "新房间战斗已激活", output, ref failures);
            }
        }

        private static void Invoke(object target, string method)
        {
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new System.MissingMethodException(target.GetType().Name, method);
            info.Invoke(target, null);
        }

        private static void CheckGameOverLayout(GameUI ui,
            System.Text.StringBuilder output, ref int failures)
        {
            GameObject screen = GameObject.Find("Rei UI/Game Over");
            Transform panel = screen == null ? null : screen.transform.Find("Result");
            Check(panel != null, "结算面板存在", output, ref failures);
            if (panel == null) return;

            RectTransform panelRect = (RectTransform)panel;
            RectTransform canvasRect = ui.GetCanvasTransform();
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform child in panel.GetComponentsInChildren<RectTransform>(true))
            {
                if (child == panelRect || !child.gameObject.activeInHierarchy) continue;
                Vector3[] corners = new Vector3[4];
                child.GetWorldCorners(corners);
                foreach (Vector3 corner in corners)
                {
                    Vector2 local = panelRect.InverseTransformPoint(corner);
                    if (local.x < panelRect.rect.xMin - 1f ||
                        local.x > panelRect.rect.xMax + 1f ||
                        local.y < panelRect.rect.yMin - 1f ||
                        local.y > panelRect.rect.yMax + 1f)
                    {
                        output.AppendLine($"  结算越界: {child.name} local={local}");
                        Check(false, "结算面板控件不越界", output, ref failures);
                        return;
                    }
                }
            }
            Check(true, "结算面板控件不越界", output, ref failures);
        }

        private static void CheckEnemyPathfinding(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            RoomController room = game.ActiveRoom;
            EnemyController enemy = room.GetEnemiesForTest().FirstOrDefault();
            Check(enemy != null, "寻路测试敌人存在", output, ref failures);

            RoomLayout central = game.Config.Rooms[1];
            Pathfinder centralFinder = new Pathfinder(room.Center, game.Config.RoomSize,
                central.Obstacles);
            Vector2 left = room.Center + new Vector2(-4f, 0f);
            Vector2 right = room.Center + new Vector2(4f, 0f);
            Check(!centralFinder.HasLineOfSight(left, right),
                "中央障碍模板拒绝穿墙直追", output, ref failures);
            System.Collections.Generic.List<Vector2> path = centralFinder.Find(left, right);
            Check(path.Count > 0, "中央障碍两侧 A* 可生成绕行路径", output, ref failures);
            Check(path.Count > 0 && centralFinder.HasLineOfSight(left, path[0]),
                "绕行路径首段不穿墙", output, ref failures);

            EnemyController.PathProbe centralProbe = EnemyController.Probe(
                centralFinder, left, right);
            Check(centralProbe.HasPath, "敌人控制器实际持有 A* 路径",
                output, ref failures);
            Check(!centralProbe.DirectLineClear, "敌人不会穿过中央障碍直线追击",
                output, ref failures);

            Check(EnemyAvoidsObstacleInSimulation(game),
                "敌人实际移动绕过中央障碍", output, ref failures);
        }

        private static bool EnemyAvoidsObstacleInSimulation(GameManager game)
        {
            RoomLayout central = game.Config.Rooms[1];
            Vector2 center = game.ActiveRoom.Center;
            Pathfinder finder = new Pathfinder(center, game.Config.RoomSize,
                central.Obstacles);

            EnemyController enemy = EnemyController.Create(EnemyType.Chaser,
                game.Config.ChaserEnemy, center + new Vector2(-4.5f, 0f),
                game.Player.transform);
            enemy.SetPathfinder(finder);
            enemy.SetSimulationTargetForTest(center + new Vector2(4.5f, 0f));
            Vector2 previous = enemy.transform.position;
            bool crossedObstacle = false;

            for (int i = 0; i < 420; i++)
            {
                enemy.SimulateStepForTest(1f / 60f);
                Vector2 current = _rbPosition(enemy);
                if (finder.SegmentCrossesObstacle(previous, current))
                {
                    crossedObstacle = true;
                    break;
                }
                previous = current;
            }

            Vector2 end = _rbPosition(enemy);
            Object.DestroyImmediate(enemy.gameObject);
            return !crossedObstacle &&
                   Vector2.Distance(end, center + new Vector2(4.5f, 0f)) < 0.7f;
        }

        private static Vector2 _rbPosition(EnemyController enemy) =>
            enemy.transform.position;

        private static void CheckLayoutInsideCanvas(GameUI ui,
            System.Text.StringBuilder output, ref int failures)
        {
            Rect canvas = ui.GetCanvasRect();
            RectTransform hud = ui.GetHudTransform();
            RectTransform canvasTransform = ui.GetCanvasTransform();
            bool inside = hud != null && canvasTransform != null;
            string offender = hud == null ? "HUD missing" :
                canvasTransform == null ? "Canvas missing" : "none";
            if (inside)
            {
                Canvas.ForceUpdateCanvases();
                Vector2 canvasSize = canvasTransform.rect.size;
                if (canvasSize.x <= 0f || canvasSize.y <= 0f)
                    canvasSize = new Vector2(Screen.width, Screen.height);
                Rect canvasBounds = new Rect(-canvasSize.x * 0.5f,
                    -canvasSize.y * 0.5f, canvasSize.x, canvasSize.y);
                foreach (RectTransform rect in hud.GetComponentsInChildren<RectTransform>(true))
                {
                    if (rect == null) continue;
                    if (!rect.gameObject.activeInHierarchy) continue;
                    if (rect == hud || rect.name == "Text" || rect.name == "Fill" ||
                        rect.name == "Accent") continue;
                    Vector3[] corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    foreach (Vector3 corner in corners)
                    {
                        Vector2 local = canvasTransform.InverseTransformPoint(corner);
                        if (local.x < canvasBounds.xMin - 1f ||
                            local.x > canvasBounds.xMax + 1f ||
                            local.y < canvasBounds.yMin - 1f ||
                            local.y > canvasBounds.yMax + 1f)
                        {
                            inside = false;
                            offender = $"{rect.name} world={corner} canvas={canvas}";
                            break;
                        }
                    }
                    if (!inside) break;
                }
            }
            if (!inside) output.AppendLine("  UI 越界: " + offender);
            Check(inside, "HUD 内容完全位于 Canvas 内", output, ref failures);
        }

        private static Dir DirectionFromTo(Vector2Int from, Vector2Int to)
        {
            Vector2Int delta = to - from;
            if (delta.x > 0) return Dir.Right;
            if (delta.x < 0) return Dir.Left;
            if (delta.y > 0) return Dir.Up;
            return Dir.Down;
        }

        private static void Check(bool condition, string label,
            System.Text.StringBuilder output, ref int failures)
        {
            if (condition) output.AppendLine("通过: " + label);
            else
            {
                failures++;
                output.AppendLine("失败: " + label);
            }
        }
    }
}
#endif
