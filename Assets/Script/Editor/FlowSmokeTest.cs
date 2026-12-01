#if UNITY_EDITOR
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ThatGameJam.Combat;
using ThatGameJam.Enemy;
using ThatGameJam.Game;
using ThatGameJam.Player;
using ThatGameJam.Rooms;
using ThatGameJam.UI;
using ThatGameJam.Data;
using ThatGameJam.Core;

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
            GameLanguage previousLanguage = GameLanguageSettings.CurrentLanguage;
            GameLanguageSettings.SetLanguage(GameLanguage.Chinese);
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
                CheckMainMenu(game, output, ref failures);
                CheckSettingsScreen(game, output, ref failures);

                game.StartRun();
                game.UI.RefreshNow();
                Check(GameObject.Find("Rei UI/HUD") != null, "战斗 HUD 可见",
                    output, ref failures);
                CheckLayoutInsideCanvas(game.UI, output, ref failures);
                CheckHealthTextLayout(game.UI, output, ref failures);
                CheckBattleHud(game, output, ref failures);
                Check(game.State == GameManager.GameState.Playing, "进入战斗", output, ref failures);
                Check(game.Player != null && game.Player.Health != null, "玩家已生成",
                    output, ref failures);
                Check(game.Player != null && game.Player.WeaponPlaceholder != null &&
                    game.Player.WeaponPlaceholder.Renderer != null &&
                    game.Player.WeaponPlaceholder.Renderer.sprite != null,
                    "玩家武器 Sprite 已设置", output, ref failures);
                if (game.Player != null && game.Player.WeaponPlaceholder != null)
                {
                    SpriteRenderer bodyRenderer = game.Player.GetComponent<SpriteRenderer>();
                    SpriteRenderer weaponRenderer = game.Player.WeaponPlaceholder.Renderer;
                    Check(bodyRenderer != null && weaponRenderer != null &&
                        game.Player.WeaponPlaceholder.transform.parent == game.Player.transform &&
                        weaponRenderer.sortingOrder > bodyRenderer.sortingOrder &&
                        weaponRenderer.transform ==
                            game.Player.WeaponPlaceholder.transform &&
                        weaponRenderer.gameObject.activeSelf,
                        "玩家武器使用独立渲染对象", output, ref failures);
                }
                if (game.Player != null && game.Player.WeaponPlaceholder != null)
                {
                    game.Player.WeaponPlaceholder.SetAimDirection(Vector2.up);
                    Check(game.Player.WeaponPlaceholder.transform.localPosition.y > 0.4f,
                        "玩家武器占位色块可跟随瞄准方向", output, ref failures);
                    game.Player.WeaponPlaceholder.SetAimDirection(Vector2.right);
                }
                Check(game.EcsRuntime != null, "ECS World 已创建", output, ref failures);
                if (game.EcsRuntime != null)
                {
                    // MAP-01 初始波次包含两个敌人，因此此时应有玩家 + 2 个敌人实体。
                    Check(game.EcsRuntime.AliveEntityCount == 3,
                        "玩家与初始敌人已注册到 ECS", output, ref failures);
                    Check(game.EcsRuntime.World.TryGet(game.Player.EcsEntity,
                            out EcsHealthComponent playerHealth) &&
                        Mathf.Approximately(playerHealth.CurrentHitPoints,
                            game.Player.Health.Current),
                        "ECS 生命组件与玩家视图同步", output, ref failures);
                    Check(game.EcsRuntime.World.Has<EcsPlayerStatsComponent>(game.Player.EcsEntity) &&
                        game.EcsRuntime.World.Has<EcsPlayerInputComponent>(game.Player.EcsEntity) &&
                        game.EcsRuntime.World.Has<EcsPlayerStateComponent>(game.Player.EcsEntity),
                        "玩家配置、输入和状态已写入 ECS 组件", output, ref failures);

                    var enemyEntities = new System.Collections.Generic.List<Entity>();
                    game.EcsRuntime.CollectEntities(EcsActorKind.Enemy, enemyEntities);
                    bool enemyComponentsBound = enemyEntities.Count > 0;
                    for (int index = 0; index < enemyEntities.Count; index++)
                    {
                        Entity enemyEntity = enemyEntities[index];
                        enemyComponentsBound &=
                            game.EcsRuntime.World.Has<EcsHealthComponent>(enemyEntity) &&
                            game.EcsRuntime.World.Has<EcsEnemyStatsComponent>(enemyEntity) &&
                            game.EcsRuntime.World.Has<EcsEnemyStateComponent>(enemyEntity);
                    }
                    Check(enemyComponentsBound, "敌人参数和状态已写入 ECS 组件", output,
                        ref failures);
                    CheckEnemyConfigurationCatalog(game.Config, output, ref failures);
                    CheckEnemyBehaviorProfiles(game, output, ref failures);
                    CheckEliteAndBossBehavior(game.Config, output, ref failures);
                    CheckBossAreaWarning(game, output, ref failures);
                    CheckCornerKnockback(game, output, ref failures);
                    CheckUniqueUpgradeAttributes(output, ref failures);
                    CheckWallAdjacentRangedAttack(game, output, ref failures);

                    Projectile probe = Projectile.Spawn(Projectile.OwnerSide.Player,
                        (Vector2)game.Player.transform.position + Vector2.up * 2f,
                        Vector2.right,
                        5f, 0f, 1f, Color.clear);
                    Vector2 probeStart = probe.transform.position;
                    game.EcsRuntime.Update(0.1f);
                    Check(Vector2.Distance(probeStart, probe.transform.position) > 0.4f,
                        "投射物由 ECS 系统推进", output, ref failures);
                    Object.DestroyImmediate(probe.gameObject);
                }
                Check(game.ActiveRoom != null && game.ActiveRoom.Grid == Vector2Int.zero,
                    "初始房间生成", output, ref failures);
                Check(Object.FindObjectsOfType<RoomController>().Length == 1,
                    "仅生成当前房间", output, ref failures);
                Check(game.ActiveRoom.GetPathfinder().IsWalkable(game.Player.transform.position),
                    "玩家出生点可通行", output, ref failures);
                CheckEnemyPathfinding(game, output, ref failures);
                CheckEnemyWallMovement(game, output, ref failures);

                CheckPauseScreen(game, output, ref failures);

                CheckRoomEntry(game, output, ref failures);
                CheckRoomFlow(game, output, ref failures);
                Check(game.KillCount >= 2, "击杀数已统计", output, ref failures);

                game.Player.Health.Invincible = false;
                game.Player.Health.TakeDamage(99999f);
                game.UI.RefreshNow();
                Check(game.State == GameManager.GameState.GameOver, "死亡进入结算",
                    output, ref failures);
                Check(GameObject.Find("Rei UI/Game Over") != null, "结算界面可见",
                    output, ref failures);
                CheckGameOverScreen(game, output, ref failures);
                game.UI.GetCanvasTransform().Find("Game Over/Result/Button 返回主菜单")
                    .GetComponent<Button>().onClick.Invoke();
                game.UI.RefreshNow();
                Check(game.State == GameManager.GameState.MainMenu, "回到主菜单",
                    output, ref failures);
                Check(Object.FindObjectsOfType<RoomController>().Length == 0, "房间已清理",
                    output, ref failures);
                Check(Object.FindObjectsOfType<EnemyController>().Length == 0, "敌人已清理",
                    output, ref failures);
                Check(Object.FindObjectsOfType<PlayerController>().Length == 0, "玩家已清理",
                    output, ref failures);
                Check(game.EcsRuntime == null || game.EcsRuntime.AliveEntityCount == 0,
                    "ECS 实体已清理", output, ref failures);
                Check(game.UI != null && Object.FindObjectOfType<Canvas>() != null,
                    "返回菜单后 UI 仍可用", output, ref failures);
                CheckLastResult(game, output, ref failures);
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
                GameLanguageSettings.SetLanguage(previousLanguage);
            }
        }

        private static void CheckMainMenu(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            Transform screen = game.UI.GetCanvasTransform().Find("Main Menu");
            Transform panel = screen.Find("Main Layout/Main Panel");
            MainMenuStyle style = Resources.Load<MainMenuStyle>("UI/MainMenuStyle");
            Check(style != null && screen.GetComponent<Image>().color == style.BackgroundColor &&
                style.ButtonSprite != null &&
                panel.Find("Button 开始游戏").GetComponent<Image>().sprite == style.ButtonSprite &&
                panel.Find("Title").GetComponent<Text>().text == style.Title &&
                panel.GetComponentsInChildren<Button>().Length == 4,
                "主菜单加载正式背景、纸条按钮、标题和四个菜单操作", output, ref failures);
            Button lastResult = panel.Find("Button 上次结算").GetComponent<Button>();
            Check(!lastResult.interactable &&
                panel.Find("Button 开始游戏").GetComponent<Button>().navigation.selectOnDown ==
                    panel.Find("Button 设置选项").GetComponent<Button>(),
                "没有历史结算时入口置灰且键盘导航跳过该项", output, ref failures);
            lastResult.onClick.Invoke();
            Check(game.State == GameManager.GameState.MainMenu && screen.gameObject.activeSelf,
                "没有结算时不会打开无效结算页", output, ref failures);

            GameObject preview = new GameObject("Main menu responsive test", typeof(RectTransform), typeof(Image));
            try
            {
                RectTransform root = (RectTransform)preview.transform;
                var view = preview.AddComponent<MainMenuView>();
                view.Initialize(style, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    () => { }, () => { }, () => { }, () => { });
                bool inside = true;
                foreach (Vector2 size in new[] { new Vector2(1500, 800), new Vector2(1280, 720),
                    new Vector2(1024, 768), new Vector2(1920, 820) })
                {
                    root.sizeDelta = size;
                    view.ApplyLayout(size);
                    foreach (RectTransform rect in preview.GetComponentsInChildren<RectTransform>(true))
                    {
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector2 local = root.InverseTransformPoint(corner);
                            inside &= local.x >= root.rect.xMin - 0.1f && local.x <= root.rect.xMax + 0.1f &&
                                local.y >= root.rect.yMin - 0.1f && local.y <= root.rect.yMax + 0.1f;
                        }
                    }
                }
                Check(inside, "主菜单在原型、16:9、4:3、超宽画面中完整可见",
                    output, ref failures);
            }
            finally { Object.DestroyImmediate(preview); }
            game.UI.RefreshNow();
        }

        private static void CheckLastResult(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            Transform canvas = game.UI.GetCanvasTransform();
            Transform menu = canvas.Find("Main Menu");
            Transform panel = menu.Find("Main Layout/Main Panel");
            Transform result = canvas.Find("Game Over/Result");
            Button history = panel.Find("Button 上次结算").GetComponent<Button>();
            history.onClick.Invoke();
            game.UI.RefreshNow();
            Check(history.interactable && game.State == GameManager.GameState.MainMenu &&
                canvas.Find("Game Over").gameObject.activeSelf &&
                result.Find("Room Value").GetComponent<Text>().text == "关卡 测试房间" &&
                result.Find("Wave Value").GetComponent<Text>().text == "波次 1/1" && game.ActiveRoom == null,
                "返回主菜单后可查看最近结算且不重新生成战斗", output, ref failures);
            result.Find("Button 重新开始").GetComponent<Button>().onClick.Invoke();
            Check(game.State == GameManager.GameState.Playing && game.IsTestRoom &&
                game.TestEnemyType == EnemyType.StudentMelee && game.TestEnemyCount == 2,
                "从上次结算重新开始会保留原测试房间设置", output, ref failures);
            game.ReturnToMainMenu();
            game.UI.RefreshNow();

            panel.Find("Button 开始游戏").GetComponent<Button>().onClick.Invoke();
            Check(game.State == GameManager.GameState.Playing && !game.IsTestRoom &&
                game.RoomNumber == 1 && game.GetSkills().Length == 0,
                "主菜单开始游戏启动全新普通关卡", output, ref failures);
            typeof(GameManager).GetMethod("ApplyUpgrade", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { SkillCatalog.AllSkills[0].Id });
            game.CountKill();
            game.Player.Health.TakeDamage(99999);
            game.UI.RefreshNow();
            string room = result.Find("Room Value").GetComponent<Text>().text;
            string kills = result.Find("Kill Value").GetComponent<Text>().text;
            result.Find("Button 返回主菜单").GetComponent<Button>().onClick.Invoke();
            history.onClick.Invoke();
            game.UI.RefreshNow();
            Check(result.Find("Room Value").GetComponent<Text>().text == room &&
                result.Find("Kill Value").GetComponent<Text>().text == kills &&
                result.Find("Skill List/Viewport/Content").childCount == 1 &&
                result.Find("Skill List/Viewport/Content/Skill Row 0/Skill Name").GetComponent<Text>().text ==
                    SkillCatalog.NameOf(SkillCatalog.AllSkills[0].Id),
                "结算快照在本局对象清理后仍保留统计和技能", output, ref failures);
            result.Find("Button 返回主菜单").GetComponent<Button>().onClick.Invoke();
            Check(game.State == GameManager.GameState.MainMenu && menu.gameObject.activeSelf &&
                !canvas.Find("Game Over").gameObject.activeSelf && Time.timeScale == 1f,
                "查看上次结算后返回主菜单不改变游戏状态", output, ref failures);
        }

        private static void CheckSettingsScreen(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            GameObject settingsEntryObject = GameObject.Find(
                "Rei UI/Main Menu/Main Layout/Main Panel/Button 设置选项");
            Check(settingsEntryObject != null, "主菜单设置入口可见", output, ref failures);
            GameObject settingsObject = GameObject.Find("Rei UI/Settings");
            Check(settingsObject == null, "设置页默认隐藏", output, ref failures);
            Button entry = settingsEntryObject == null
                ? null
                : settingsEntryObject.GetComponent<Button>();
            if (entry == null) return;

            entry.onClick.Invoke();
            game.UI.RefreshNow();
            settingsObject = GameObject.Find("Rei UI/Settings");
            Check(settingsObject != null, "设置页可打开", output, ref failures);
            if (settingsObject == null) return;

            Transform panel = settingsObject.transform.Find("Settings Panel");
            SettingsStyle settingsStyle = Resources.Load<SettingsStyle>("UI/SettingsStyle");
            Check(panel != null && settingsStyle != null && settingsStyle.PanelSprite != null &&
                panel.GetComponent<Image>().sprite == settingsStyle.PanelSprite,
                "设置页加载布纹面板素材", output, ref failures);
            Check(game.UI.GetCanvasTransform().Find("Main Menu").gameObject.activeSelf &&
                settingsObject.GetComponent<SettingsView>() != null,
                "设置弹窗保留真实主菜单背景", output, ref failures);
            Text[] values = settingsObject.GetComponentsInChildren<Text>(true);
            bool hasResolution = values.Any(value => value.text == "1920X1080");
            bool hasMusic = values.Any(value => value.text == "100%");
            Check(hasResolution && hasMusic, "设置页分辨率和音量默认值可见",
                output, ref failures);
            Transform languageValue = panel.Find("Language Value");
            Button nextLanguage = panel.Find("Button Language Next").GetComponent<Button>();
            Button previousLanguage = panel.Find("Button Language Previous").GetComponent<Button>();
            GameLanguageSettings.SetLanguage(GameLanguage.Chinese);
            game.UI.RefreshNow();
            nextLanguage.onClick.Invoke();
            string startLabelPath = "Main Menu/Main Layout/Main Panel/Button 开始游戏/Label";
            Check(languageValue.GetComponent<Text>().text == "English" &&
                panel.Find("Resolution Label").GetComponent<Text>().text == "Resolution" &&
                game.UI.GetCanvasTransform().Find(startLabelPath).GetComponent<Text>().text == "Start Game",
                "设置可切换为英文并更新主菜单", output, ref failures);
            previousLanguage.onClick.Invoke();
            Check(GameLanguageSettings.CurrentLanguage == GameLanguage.Chinese &&
                languageValue.GetComponent<Text>().text == "中文" &&
                panel.Find("Resolution Label").GetComponent<Text>().text == "分辨率" &&
                game.UI.GetCanvasTransform().Find(startLabelPath).GetComponent<Text>().text == "开始游戏",
                "设置可切回中文", output, ref failures);
            Slider music = panel.Find("Music Volume").GetComponent<Slider>();
            Slider sfx = panel.Find("SFX Volume").GetComponent<Slider>();
            music.value = 37;
            sfx.value = 64;
            game.UI.RefreshNow();
            Check(panel.Find("Music Value").GetComponent<Text>().text == "37%" &&
                panel.Find("SFX Value").GetComponent<Text>().text == "64%" &&
                Mathf.Approximately(music.normalizedValue, 0.37f) &&
                Mathf.Approximately(sfx.normalizedValue, 0.64f),
                "音量滑杆与百分比同步并在刷新后保留选择", output, ref failures);
            music.value = sfx.value = 100;
            panel.Find("Button 关闭设置").GetComponent<Button>().onClick.Invoke();
            Check(!settingsObject.activeSelf && game.State == GameManager.GameState.MainMenu &&
                (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null ||
                    EventSystem.current.currentSelectedGameObject.name == "Button 开始游戏"),
                "设置关闭按钮返回主菜单并恢复键盘焦点", output, ref failures);
        }

        private static void CheckPauseScreen(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            Transform canvas = game.UI.GetCanvasTransform();
            Transform hudPause = canvas.Find("HUD/Button 暂停");
            Check(hudPause != null, "HUD 提供暂停按钮", output, ref failures);
            if (hudPause == null) return;
            hudPause.GetComponent<Button>().onClick.Invoke();
            game.UI.RefreshNow();
            Check(game.State == GameManager.GameState.Paused && Time.timeScale == 0f,
                "点击暂停按钮冻结游戏", output, ref failures);

            Transform overlay = canvas.Find("Pause Overlay");
            Transform panel = overlay.Find("Pause Panel");
            Check(overlay.gameObject.activeInHierarchy && panel != null,
                "暂停原型面板可见", output, ref failures);
            if (panel == null) return;
            Check(panel.GetComponentsInChildren<Button>().Length == 4,
                "暂停面板包含四个菜单操作", output, ref failures);
            Canvas.ForceUpdateCanvases();
            bool panelInside = true;
            var panelCorners = new Vector3[4];
            ((RectTransform)panel).GetWorldCorners(panelCorners);
            Rect bounds = ((RectTransform)canvas).rect;
            // A Canvas built by an edit-mode smoke test has no rendered root
            // rect yet; its pixel bounds and scale already describe the viewport.
            if (bounds.width <= 0f || bounds.height <= 0f)
            {
                Canvas rootCanvas = canvas.GetComponent<Canvas>();
                Vector2 canvasSize = rootCanvas.pixelRect.size /
                    Mathf.Max(0.001f, rootCanvas.scaleFactor);
                bounds = new Rect(-canvasSize * 0.5f, canvasSize);
            }
            foreach (Vector3 corner in panelCorners)
            {
                Vector2 point = canvas.InverseTransformPoint(corner);
                panelInside &= point.x >= bounds.xMin - 1f && point.x <= bounds.xMax + 1f &&
                    point.y >= bounds.yMin - 1f && point.y <= bounds.yMax + 1f;
            }
            if (!panelInside)
                output.AppendLine($"  pause scale={panel.localScale}, canvas={bounds}");
            Check(panelInside, "暂停面板在 Canvas 缩放后完整位于画面内", output, ref failures);
            Transform content = panel.Find("Skill List/Viewport/Content");
            Check(content != null && content.childCount == 7 &&
                content.GetChild(0).Find("Skill Name").GetComponent<Text>().text == "空技能槽",
                "无技能时按效果图保留七个技能槽", output, ref failures);
            Check(Resources.Load<PauseMenuStyle>("UI/PauseMenuStyle") != null,
                "暂停美术配置可从资源加载", output, ref failures);

            PlayerController player = game.Player;
            RoomController room = game.ActiveRoom;
            panel.Find("Button 设置选项").GetComponent<Button>().onClick.Invoke();
            game.UI.RefreshNow();
            Check(canvas.Find("Settings").gameObject.activeInHierarchy &&
                game.State == GameManager.GameState.Paused && Time.timeScale == 0f,
                "暂停内打开设置仍保持游戏冻结", output, ref failures);
            Transform back = canvas.Find("Settings/Settings Panel/Button 关闭设置");
            Check(canvas.Find("Settings/Settings Panel/Return Hint").GetComponent<Text>().text.Contains("返回暂停菜单"),
                "暂停内设置页显示返回暂停菜单", output, ref failures);
            back.GetComponent<Button>().onClick.Invoke();
            game.UI.RefreshNow();
            Check(overlay.gameObject.activeInHierarchy && game.Player == player &&
                game.ActiveRoom == room && Time.timeScale == 0f,
                "关闭设置返回暂停且保留本局", output, ref failures);

            // Exercise overflow and repeated refresh using actual UGUI clipping and scrolling.
            var view = overlay.GetComponent<PauseMenuView>();
            var skills = new System.Collections.Generic.KeyValuePair<string, int>[8];
            for (int i = 0; i < skills.Length; i++)
                skills[i] = new System.Collections.Generic.KeyValuePair<string, int>(
                    "测试技能 " + i + "：伤害 +10%", i + 1);
            view.Refresh(skills);
            Canvas.ForceUpdateCanvases();
            ScrollRect scroll = panel.Find("Skill List").GetComponent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0f;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            ((RectTransform)content.GetChild(7)).GetWorldCorners(corners);
            float lastBottom = scroll.viewport.InverseTransformPoint(corners[0]).y;
            float lastTop = scroll.viewport.InverseTransformPoint(corners[1]).y;
            Check(scroll.vertical && content.childCount == 8 &&
                lastBottom >= scroll.viewport.rect.yMin - 1f &&
                lastTop <= scroll.viewport.rect.yMax + 1f,
                "超过七项可滚动并完整显示最后一项", output, ref failures);
            view.Refresh(skills);
            Check(content.childCount == 8 && scroll.verticalNormalizedPosition < 0.01f,
                "技能数据未变时保留滚动位置", output, ref failures);

            panel.Find("Button 继续游戏").GetComponent<Button>().onClick.Invoke();
            game.UI.RefreshNow();
            Check(game.State == GameManager.GameState.Playing && Time.timeScale == 1f &&
                !overlay.gameObject.activeInHierarchy,
                "继续游戏按钮恢复战斗并隐藏暂停菜单", output, ref failures);
        }

        private static void CheckUpgradeLayout(GameUI ui,
            System.Text.StringBuilder output, ref int failures)
        {
            Transform panel = ui.GetCanvasTransform().Find("Upgrade/Upgrade Panel");
            bool ordered = true;
            float lastRight = float.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                var card = (RectTransform)panel.Find("Upgrade Card " + i);
                ordered &= card.anchoredPosition.x > lastRight;
                lastRight = card.anchoredPosition.x + card.rect.width;
                var name = (RectTransform)card.Find("Skill Name");
                var level = (RectTransform)card.Find("Skill Level");
                var icon = (RectTransform)card.Find("Skill Icon");
                var effect = (RectTransform)card.Find("Skill Effect");
                ordered &= name.anchoredPosition.y > level.anchoredPosition.y &&
                    level.anchoredPosition.y - level.rect.height > icon.anchoredPosition.y &&
                    icon.anchoredPosition.y - icon.rect.height > effect.anchoredPosition.y;
            }
            var confirm = (RectTransform)panel.Find("Button 确认");
            ordered &= Mathf.Approximately(confirm.anchoredPosition.x + confirm.rect.width * 0.5f,
                ((RectTransform)panel).rect.width * 0.5f) && confirm.anchoredPosition.y < -413f;
            Check(ordered, "四张强化卡片横排且确认按钮位于卡片下方居中", output, ref failures);

            GameObject preview = new GameObject("Upgrade responsive test", typeof(RectTransform), typeof(Image));
            try
            {
                RectTransform root = (RectTransform)preview.transform;
                UpgradeChoiceView view = preview.AddComponent<UpgradeChoiceView>();
                view.Initialize(Resources.Load<UpgradeChoiceStyle>("UI/UpgradeChoiceStyle"),
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), _ => { });
                bool inside = true;
                foreach (Vector2 size in new[] { new Vector2(1500, 800), new Vector2(1280, 720),
                    new Vector2(1024, 768), new Vector2(1920, 820) })
                {
                    root.sizeDelta = size;
                    view.ApplyLayout(size);
                    foreach (RectTransform rect in preview.GetComponentsInChildren<RectTransform>(true))
                    {
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector2 local = root.InverseTransformPoint(corner);
                            inside &= local.x >= root.rect.xMin - 0.1f && local.x <= root.rect.xMax + 0.1f &&
                                local.y >= root.rect.yMin - 0.1f && local.y <= root.rect.yMax + 0.1f;
                        }
                    }
                }
                Check(inside, "强化面板在原型、16:9、4:3 和超宽画面中均完整可见", output, ref failures);
            }
            finally { Object.DestroyImmediate(preview); }
        }

        private static void CheckRoomEntry(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            var layout = new RoomLayout { Name = "入口回归测试" };
            RoomController previous = RoomController.Load(game.Config, layout,
                game.Player.transform, new Vector2Int(40, 40), false);
            try
            {
                foreach (Dir direction in System.Enum.GetValues(typeof(Dir)))
                {
                    RoomController room = RoomController.Load(game.Config, layout,
                        game.Player.transform, previous.Grid + RoomController.Offset(direction),
                        false);
                    try
                    {
                        Vector2 normal = RoomController.Offset(direction);
                        Vector2 tangent = new Vector2(-normal.y, normal.x);
                        Vector2 threshold = previous.Center + new Vector2(
                            normal.x * previous.RoomSize.x * 0.5f,
                            normal.y * previous.RoomSize.y * 0.5f);
                        Check(!room.HasEnteredFrom(previous, threshold - normal * 0.05f) &&
                            !room.HasEnteredFrom(previous, threshold),
                            $"{direction} 跨门前不触发房间", output, ref failures);
                        Check(room.HasEnteredFrom(previous, threshold + normal * 0.05f),
                            $"{direction} 跨过入口立即触发，无需深入房间", output, ref failures);
                        Check(room.HasEnteredFrom(previous, threshold + normal * 0.05f +
                            tangent * (RoomController.DoorHalfWidth + 0.15f)),
                            $"{direction} 偏离门口中线进入也能触发", output, ref failures);
                        Check(!room.HasEnteredFrom(previous, room.Center +
                            tangent * Mathf.Max(room.RoomSize.x, room.RoomSize.y)),
                            $"{direction} 房间范围外不误触发", output, ref failures);
                    }
                    finally { room.Teardown(); }
                }
            }
            finally { previous.Teardown(); }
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
                Transform upgrade = game.UI.GetCanvasTransform().Find("Upgrade");
                Transform panel = upgrade.Find("Upgrade Panel");
                Button confirm = panel.Find("Button 确认").GetComponent<Button>();
                Check(game.UI.GetHudTransform().gameObject.activeInHierarchy &&
                    upgrade.GetComponent<Image>().color.a == 0.5f &&
                    Resources.Load<UpgradeChoiceStyle>("UI/UpgradeChoiceStyle") != null,
                    "强化弹窗保留 HUD、半透明遮罩与独立素材配置", output, ref failures);
                Check(!confirm.interactable && panel.GetComponentsInChildren<Button>().Length == 5,
                    "强化弹窗包含四张卡片和未选中时禁用的确认按钮", output, ref failures);
                confirm.onClick.Invoke();
                Check(game.State == GameManager.GameState.UpgradeChoice && Time.timeScale == 0f,
                    "未选卡片时确认不会应用强化或恢复战斗", output, ref failures);
                string choice = game.PendingUpgrades[0];
                int oldLevel = game.GetSkillLevel(choice);
                int oldRoomNumber = game.RoomNumber;
                Transform firstCard = panel.Find("Upgrade Card 0");
                firstCard.GetComponent<Button>().onClick.Invoke();
                game.UI.RefreshNow();
                Check(game.State == GameManager.GameState.UpgradeChoice && Time.timeScale == 0f &&
                    game.GetSkillLevel(choice) == oldLevel && confirm.interactable &&
                    firstCard.Find("Artwork").GetComponent<Image>().color ==
                        Resources.Load<UpgradeChoiceStyle>("UI/UpgradeChoiceStyle").SelectedCardColor,
                    "点击强化卡片只选中并高亮，刷新后仍保留选择", output, ref failures);
            string effect = SkillCatalog.DescriptionOf(choice, oldLevel + 1);
                Check(firstCard.Find("Skill Effect").GetComponent<Text>().text == effect &&
                    firstCard.Find("Skill Level").GetComponent<Text>().text ==
                        $"等级 {oldLevel} → {oldLevel + 1}" &&
                    firstCard.Find("Icon Placeholder").gameObject.activeSelf,
                    "卡片按名称、等级、图标、实际效果展示强化", output, ref failures);
                panel.Find("Upgrade Card 1").GetComponent<Button>().onClick.Invoke();
                Check(firstCard.Find("Artwork").GetComponent<Image>().color ==
                    Resources.Load<UpgradeChoiceStyle>("UI/UpgradeChoiceStyle").CardColor &&
                    game.GetSkillLevel(choice) == oldLevel,
                    "确认前可切换卡片且不提前应用强化", output, ref failures);
                firstCard.GetComponent<Button>().onClick.Invoke();
                CheckUpgradeLayout(game.UI, output, ref failures);
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Check(game.GetSkillLevel(choice) == oldLevel + 1 &&
                    game.RoomNumber == oldRoomNumber + 1 && !upgrade.gameObject.activeSelf,
                    "确认只应用选中强化一次并关闭弹窗", output, ref failures);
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
                Vector2 normal = RoomController.Offset(travelDirection);
                Vector2 entry = oldRoom.GetSidePoint(travelDirection) - normal * 0.55f;
                Rigidbody2D body = game.Player.GetComponent<Rigidbody2D>();
                Vector2 beforeEntry = entry - normal * 0.35f;
                body.position = beforeEntry;
                game.Player.transform.position = beforeEntry;
                Physics2D.SyncTransforms();
                Invoke(game, "CheckRoomTransition");
                Check(game.ActiveRoom == oldRoom && game.PendingRoom == nextRoom &&
                    !nextRoom.IsActive && nextRoom.AliveCount == 0 &&
                    nextRoom.HasOpening(RoomController.Opposite(travelDirection)),
                    "身体尚未穿过门口时不提前关门或出怪", output, ref failures);
                body.position = entry;
                game.Player.transform.position = entry;
                Physics2D.SyncTransforms();
                Camera camera = Camera.main; // Keep the pre-transition camera state for continuity checks.
                camera.transform.position = (Vector3)Invoke(game, "ClampCameraToMap",
                    new Vector3(entry.x, entry.y, -10f));
                Vector3 cameraBeforeEntry = camera.transform.position;
                float zoomBeforeEntry = camera.orthographicSize;

                Invoke(game, "CheckRoomTransition");
                Check(game.ActiveRoom == nextRoom && game.PendingRoom == null,
                    "跨门后切换当前房", output, ref failures);
                Check(!nextRoom.HasOpening(RoomController.Opposite(travelDirection)),
                    "入房后入口门已封闭", output, ref failures);
                Check(nextRoom.OpeningCount == 0,
                    "入房后房间边缘全部封闭", output, ref failures);
                Check(Vector2.Distance(game.Player.transform.position, nextRoom.Center) > 2f,
                    "跨门后不强制回到房间中心", output, ref failures);
                Check(oldRoom != null && !oldRoom.enabled && oldRoom.gameObject.activeInHierarchy,
                    "旧房停止运行并保留过渡画面", output, ref failures);
                Check(nextRoom.IsActive && nextRoom.AliveCount > 0,
                    "身体刚通过入口就激活战斗并生成敌人", output, ref failures);
                CheckRoomCameraTransition(game, oldRoom, cameraBeforeEntry, zoomBeforeEntry,
                    output, ref failures);
            }
        }

        private static void CheckRoomCameraTransition(GameManager game, RoomController oldRoom,
            Vector3 cameraBeforeEntry, float zoomBeforeEntry,
            System.Text.StringBuilder output, ref int failures)
        {
            Camera camera = Camera.main;
            Check(camera.transform.position == cameraBeforeEntry &&
                Mathf.Approximately(camera.orthographicSize, zoomBeforeEntry),
                "跨门当帧镜头位置和缩放保持连续", output, ref failures);

            game.PauseGame();
            Invoke(game, "LateUpdate");
            Check(camera.transform.position == cameraBeforeEntry && oldRoom != null,
                "过渡中暂停保持镜头和旧房画面", output, ref failures);
            game.ResumeGame();

            Vector3 target = (Vector3)Invoke(game, "ClampCameraToMap",
                new Vector3(game.Player.transform.position.x, game.Player.transform.position.y, -10f));
            float initialDistance = Vector3.Distance(cameraBeforeEntry, target);
            Invoke(game, "FollowPlayerWithCamera", 1f / 60f);
            float firstStep = Vector3.Distance(cameraBeforeEntry, camera.transform.position);
            Check(initialDistance > 0.1f && firstStep > 0f && firstStep < initialDistance * 0.25f &&
                oldRoom != null && Mathf.Approximately(camera.orthographicSize, zoomBeforeEntry),
                "过门后镜头逐帧靠近新边界，旧房仍覆盖画面且不突变缩放", output, ref failures);

            Bounds floors = new Bounds(oldRoom.Center, oldRoom.RoomSize);
            floors.Encapsulate(new Bounds(game.ActiveRoom.Center, game.ActiveRoom.RoomSize));
            bool covered = true;
            for (int frame = 0; frame < 120; frame++)
            {
                Invoke(game, "FollowPlayerWithCamera", 1f / 60f);
                Vector3 position = camera.transform.position;
                float halfWidth = camera.orthographicSize * camera.aspect;
                covered &= position.x - halfWidth >= floors.min.x - 0.02f &&
                    position.x + halfWidth <= floors.max.x + 0.02f &&
                    position.y - camera.orthographicSize >= floors.min.y - 0.02f &&
                    position.y + camera.orthographicSize <= floors.max.y + 0.02f;
            }
            Check(covered && Vector3.Distance(camera.transform.position, target) < 0.01f,
                "镜头平滑收敛到新房边界且过渡全程有地图覆盖", output, ref failures);
            Check(!oldRoom || !oldRoom.gameObject.activeInHierarchy,
                "旧房移出镜头后完成清理", output, ref failures);
        }

        private static object Invoke(object target, string method, params object[] arguments)
        {
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new System.MissingMethodException(target.GetType().Name, method);
            return info.Invoke(target, arguments);
        }

        private static void CheckGameOverScreen(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            Transform screen = game.UI.GetCanvasTransform().Find("Game Over");
            Transform result = screen.Find("Result");
            GameOverStyle style = Resources.Load<GameOverStyle>("UI/GameOverStyle");
            GameOverView view = screen.GetComponent<GameOverView>();
            Check(result != null && style != null && screen.GetComponent<Image>().color == style.BackgroundColor &&
                style.SkillListSprite != null && style.StatsFrameSprite != null,
                "结算页加载黑底、布纹列表与统计纸条素材", output, ref failures);
            Check(result.Find("Game Over Title").GetComponent<Text>().text == "游戏结束" &&
                result.GetComponentsInChildren<Button>().Length == 3,
                "结算页包含游戏结束标题和三个菜单操作", output, ref failures);
            Check(result.Find("Room Value").GetComponent<Text>().text ==
                    "关卡 " + game.ActiveRoom.EncounterIndex &&
                result.Find("Wave Value").GetComponent<Text>().text ==
                    $"波次 {game.ActiveRoom.WaveNumber}/{game.ActiveRoom.TotalWaves}" &&
                result.Find("Kill Value").GetComponent<Text>().text == "击杀数 " + game.KillCount,
                "结算显示实际所在房间、死亡波次与击杀数", output, ref failures);
            Check(Time.timeScale == 0f && !game.UI.GetHudTransform().gameObject.activeSelf,
                "死亡冻结战斗且只显示结算页", output, ref failures);

            Transform content = result.Find("Skill List/Viewport/Content");
            var held = game.GetSkills();
            bool skillsMatch = held.Length > 0 && content.childCount == held.Length;
            for (int i = 0; i < held.Length && skillsMatch; i++)
                skillsMatch &= content.GetChild(i).Find("Skill Level").GetComponent<Text>().text ==
                    "等级 " + held[i].Value &&
                    content.GetChild(i).Find("Skill Effect").GetComponent<Text>().text.Contains(
                        SkillCatalog.DescriptionOf(held[i].Key, held[i].Value));
            Check(skillsMatch, "结算列表展示本局实际持有技能、等级和效果", output, ref failures);
            view.RefreshSkills(System.Array.Empty<System.Collections.Generic.KeyValuePair<string, int>>());
            Check(content.childCount == 0 &&
                result.Find("Skill List/Viewport/Empty Skills").gameObject.activeSelf,
                "无技能时显示空状态并清除旧技能行", output, ref failures);

            var manySkills = new System.Collections.Generic.KeyValuePair<string, int>[7];
            for (int i = 0; i < manySkills.Length; i++)
                manySkills[i] = new System.Collections.Generic.KeyValuePair<string, int>(
                    SkillCatalog.AllSkills[i].Id, (i % 3) + 1);
            view.RefreshSkills(manySkills);
            Canvas.ForceUpdateCanvases();
            ScrollRect scroll = result.Find("Skill List").GetComponent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            ((RectTransform)content.GetChild(6)).GetWorldCorners(corners);
            float lastBottom = scroll.viewport.InverseTransformPoint(corners[0]).y;
            float lastTop = scroll.viewport.InverseTransformPoint(corners[1]).y;
            Check(scroll.vertical && content.childCount == 7 &&
                lastBottom >= scroll.viewport.rect.yMin - 1f && lastTop <= scroll.viewport.rect.yMax + 1f,
                "结算技能较多时可滚动并完整显示最后一项", output, ref failures);
            view.RefreshSkills(manySkills);
            Check(scroll.verticalNormalizedPosition < 0.01f && content.childCount == 7,
                "技能未变化时结算页保留滚动位置", output, ref failures);
            game.UI.RefreshNow();

            GameObject preview = new GameObject("Result responsive test", typeof(RectTransform), typeof(Image));
            try
            {
                RectTransform root = (RectTransform)preview.transform;
                GameOverView responsive = preview.AddComponent<GameOverView>();
                int restartCalls = 0, menuCalls = 0, quitCalls = 0;
                responsive.Initialize(style, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    () => restartCalls++, () => menuCalls++, () => quitCalls++);
                bool inside = true;
                foreach (Vector2 size in new[] { new Vector2(1500, 800), new Vector2(1280, 720),
                    new Vector2(1024, 768), new Vector2(1920, 820) })
                {
                    root.sizeDelta = size;
                    responsive.ApplyLayout(size);
                    foreach (RectTransform rect in preview.GetComponentsInChildren<RectTransform>(true))
                    {
                        rect.GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector2 local = root.InverseTransformPoint(corner);
                            inside &= local.x >= root.rect.xMin - 0.1f && local.x <= root.rect.xMax + 0.1f &&
                                local.y >= root.rect.yMin - 0.1f && local.y <= root.rect.yMax + 0.1f;
                        }
                    }
                }
                Check(inside, "结算页在原型、16:9、4:3 和超宽画面中完整可见", output, ref failures);
                foreach (Button button in preview.GetComponentsInChildren<Button>()) button.onClick.Invoke();
                Check(restartCalls == 1 && menuCalls == 1 && quitCalls == 1,
                    "结算三个操作分别调用重新开始、返回和退出", output, ref failures);
            }
            finally { Object.DestroyImmediate(preview); }

            Button restart = result.Find("Button 重新开始").GetComponent<Button>();
            PlayerController previousPlayer = game.Player;
            restart.onClick.Invoke();
            Check(game.State == GameManager.GameState.Playing && Time.timeScale == 1f &&
                game.Player != previousPlayer && game.RoomNumber == 1 && game.KillCount == 0 &&
                game.GetSkills().Length == 0 && game.Player.Health.Current == game.Player.Health.Max &&
                !screen.gameObject.activeSelf,
                "结算重新开始清理旧局、重置强化并恢复战斗", output, ref failures);
            game.Player.Health.Invincible = false;
            game.Player.Health.TakeDamage(99999f);
            game.UI.RefreshNow();
            Check(content.childCount == 0 &&
                result.Find("Skill List/Viewport/Empty Skills").gameObject.activeSelf &&
                result.Find("Kill Value").GetComponent<Text>().text == "击杀数 0",
                "新一局结算不会残留上局技能或击杀数", output, ref failures);
            game.StartTestRoom(EnemyType.StudentMelee, 2);
            game.Player.Health.TakeDamage(99999f);
            game.UI.RefreshNow();
            Check(result.Find("Room Value").GetComponent<Text>().text == "关卡 测试房间",
                "测试房间结算显示正确房间身份", output, ref failures);
            restart.onClick.Invoke();
            Check(game.State == GameManager.GameState.Playing && game.IsTestRoom &&
                game.TestEnemyType == EnemyType.StudentMelee && game.TestEnemyCount == 2 &&
                game.ActiveRoom.AliveCount == 2 && Time.timeScale == 1f,
                "测试房间重新开始保留敌人类型和数量", output, ref failures);
            game.Player.Health.TakeDamage(99999f);
            game.UI.RefreshNow();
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

        /// <summary>
        /// 校验策划表中的四个敌人原型已经进入统一配置目录，并且每个攻击档案
        /// 都能转换为 ECS 可识别的攻击类型。这里不创建额外 GameObject，避免
        /// 测试本身改变房间内敌人数量，只验证数据入口和档案完整性。
        /// </summary>
        private static void CheckEnemyConfigurationCatalog(GameConfig config,
            System.Text.StringBuilder output, ref int failures)
        {
            Check(config.RangedEnemy.EnemyId == "ENM-01" &&
                Mathf.Approximately(config.RangedEnemy.MaxHp, 24f) &&
                config.RangedEnemy.PrimaryAttack.AttackType == EnemyAttackType.DirectProjectile,
                "ENM-01 远程投射物配置已接入", output, ref failures);
            Check(config.ChaserEnemy.EnemyId == "ENM-02" &&
                Mathf.Approximately(config.ChaserEnemy.MaxHp, 36f) &&
                config.ChaserEnemy.PrimaryAttack.AttackType == EnemyAttackType.MeleeRange,
                "ENM-02 近战范围配置已接入", output, ref failures);
            Check(config.TeacherEnemy.EnemyId == "ENM-03" &&
                config.TeacherEnemy.PrimaryAttack.AttackType == EnemyAttackType.PiercingLine &&
                config.TeacherEnemy.SecondaryAttack.AttackType == EnemyAttackType.MeleeRange,
                "ENM-03 穿刺与近身混合配置已接入", output, ref failures);
            Check(config.ParentBossEnemy.EnemyId == "ENM-04" &&
                config.ParentBossEnemy.PrimaryAttack.AttackType == EnemyAttackType.BossShadowWave &&
                config.ParentBossEnemy.SecondaryAttack.AttackType ==
                    EnemyAttackType.BossPiercingLine &&
                config.ParentBossEnemy.TertiaryAttack.AttackType ==
                    EnemyAttackType.BossHomingFire,
                "ENM-04 三阶段 BOSS 配置已接入", output, ref failures);

            Check(EnemyConfigCatalog.Get(config, EnemyType.BookStationeryRanged).EnemyId ==
                    "ENM-01" &&
                EnemyConfigCatalog.Get(config, EnemyType.StudentMelee).EnemyId == "ENM-02" &&
                EnemyConfigCatalog.Get(config, EnemyType.TeacherElite).EnemyId == "ENM-03" &&
                EnemyConfigCatalog.Get(config, EnemyType.ParentBoss).EnemyId == "ENM-04",
                "四种敌人类型通过统一目录映射", output, ref failures);
        }

        /// <summary>
        /// Verifies the two T1/T2 behavior contracts from the design sheet using
        /// the same ECS systems as Play mode. No Unity physics simulation is
        /// needed here, so the checks stay deterministic in batch mode.
        /// </summary>
        private static void CheckEnemyBehaviorProfiles(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            EnemyBehaviorProbe probe = EnemyBehaviorProbe.Run(game.Config);
            Check(probe != null, "ENM-01 / ENM-02 行为测试可启动",
                output, ref failures);
            if (probe == null)
            {
                return;
            }

            Entity rangedEntity = probe.GetProbeEnemy(EnemyType.BookStationeryRanged);
            Entity studentEntity = probe.GetProbeEnemy(EnemyType.StudentMelee);
            EcsEnemyStatsComponent studentStats =
                probe.World.Get<EcsEnemyStatsComponent>(studentEntity);

            Check(probe.RangedMovementTimeAdvanced && probe.RangedProbeMoved,
                "ENM-01 保持距离并横向漂浮追踪", output, ref failures);
            Check(probe.AttackTargetWasRelocked &&
                probe.RangedProjectileCount >= 1,
                "ENM-01 前摇结束时向玩家落点发射一次碎片", output, ref failures);
            Check(probe.StudentChargeStarted &&
                probe.StudentChargeDistance > 0.5f &&
                probe.StudentChargeDistance <=
                    (studentStats.PrimaryAttack.EffectiveRange + 5.5f),
                "ENM-02 红圈结束后向玩家冲刺", output, ref failures);
            Check(probe.StudentSwipeCount >= 1,
                "ENM-02 冲刺落点结算一次范围挥击", output, ref failures);
        }

        private static void CheckEliteAndBossBehavior(GameConfig config,
            System.Text.StringBuilder output, ref int failures)
        {
            Check(Mathf.Approximately(config.TeacherEnemy.MoveSpeed, 2f) &&
                Mathf.Approximately(config.TeacherEnemy.CollisionRadius, 0.5f) &&
                Mathf.Approximately(config.TeacherEnemy.MaxHp, 160f) &&
                Mathf.Approximately(config.TeacherEnemy.PrimaryAttack.Damage, 18f) &&
                Mathf.Approximately(config.TeacherEnemy.PrimaryAttack.AttackInterval,
                    2.2f) &&
                Mathf.Approximately(config.TeacherEnemy.PrimaryAttack.TelegraphDuration,
                    0.6f) &&
                config.TeacherEnemy.PrimaryAttack.AttackType ==
                    EnemyAttackType.PiercingLine &&
                config.TeacherEnemy.SecondaryAttack.AttackType ==
                    EnemyAttackType.MeleeRange,
                "ENM-03 数值与中远穿刺 / 近身威压配置对齐",
                output, ref failures);

            Check(Mathf.Approximately(config.ParentBossEnemy.MaxHp, 600f) &&
                Mathf.Approximately(config.ParentBossEnemy.MoveSpeed, 1.6f) &&
                Mathf.Approximately(config.ParentBossEnemy.CollisionRadius, 0.9f) &&
                Mathf.Approximately(
                    config.ParentBossEnemy.PrimaryAttack.EffectiveRange, 12f) &&
                Mathf.Approximately(
                    config.ParentBossEnemy.SecondaryAttack.EffectiveRange, 12f) &&
                Mathf.Approximately(
                    config.ParentBossEnemy.TertiaryAttack.EffectiveRange, 12f) &&
                Mathf.Approximately(
                    config.ParentBossEnemy.PrimaryAttack.TelegraphDuration, 0.9f) &&
                Mathf.Approximately(
                    config.ParentBossEnemy.SecondaryAttack.TelegraphDuration, 0.9f) &&
                Mathf.Approximately(
                    config.ParentBossEnemy.TertiaryAttack.TelegraphDuration, 0.9f) &&
                config.ParentBossEnemy.PrimaryAttack.AttackType ==
                    EnemyAttackType.BossShadowWave &&
                config.ParentBossEnemy.SecondaryAttack.AttackType ==
                    EnemyAttackType.BossPiercingLine &&
                config.ParentBossEnemy.TertiaryAttack.AttackType ==
                    EnemyAttackType.BossHomingFire &&
                Mathf.Approximately(config.ParentBossEnemy.PrimaryAttack.Damage,
                    25f),
                "ENM-04 三阶段招式与配置表数值对齐",
                output, ref failures);

            EnemyEliteProbe probe = EnemyEliteProbe.Run(config);
            Check(probe != null, "ENM-03 / ENM-04 精英行为可启动",
                output, ref failures);
            if (probe == null)
            {
                return;
            }

            Check(probe.TeacherPunctureSelected &&
                probe.TeacherPressureSelected &&
                probe.TeacherKnockbackQueued,
                "ENM-03 远距穿刺 + 近身威压击退生效",
                output, ref failures);
            Check(probe.BossStage1Pattern && probe.BossStage2Pattern &&
                probe.BossStage3Pattern && probe.BossAlternatesPhase3,
                "ENM-04 三阶段招式循环可执行",
                output, ref failures);
            Check(probe.BossWarningCount >= 3,
                "ENM-04 各阶段均发出可读地面预警",
                output, ref failures);
        }

        private static void CheckBossAreaWarning(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            var boss = EnemyController.Create(EnemyType.ParentBoss,
                game.Config.ParentBossEnemy, new Vector2(100f, 100f), game.Player.transform);
            try
            {
                EcsEnemyStatsComponent stats = game.EcsRuntime.World.Get<EcsEnemyStatsComponent>(
                    boss.EcsEntity);
                EcsEnemyAttackComponent attack = stats.PrimaryAttack;
                boss.SetEcsAttackWarning(true, attack, game.Player.transform.position);
                var warning = (GameObject)typeof(EnemyController).GetField("_warningObject",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boss);
                var fill = warning.GetComponent<SpriteRenderer>();
                var ring = warning.GetComponent<LineRenderer>();
                Check(fill.enabled && fill.sprite == PlaceholderSprite.Circle &&
                    fill.color.a >= 0.25f &&
                    Mathf.Approximately(fill.bounds.size.x, attack.EffectiveRange * 2f),
                    "家长范围前摇立即显示完整半径的圆形色块", output, ref failures);

                Vector2 movedOrigin = new Vector2(101f, 100f);
                game.EcsRuntime.SetPosition(boss.EcsEntity, movedOrigin);
                Invoke(boss, "UpdateAttackWarningVisual");
                Check(Mathf.Approximately(fill.bounds.size.x, attack.EffectiveRange * 2f) &&
                    Vector2.Distance(warning.transform.position, movedOrigin) < 0.01f &&
                    ring.enabled && ring.positionCount == 33 &&
                    Mathf.Approximately(Vector2.Distance(movedOrigin,
                        warning.transform.TransformPoint(ring.GetPosition(0))),
                        attack.EffectiveRange),
                    "家长色块更新后保持真实半径、完整边界与攻击中心", output, ref failures);

                boss.SetEcsAttackWarning(false, attack, game.Player.transform.position);
                Check(warning.activeSelf, "家长前摇与伤害结算之间保持范围可见",
                    output, ref failures);
                boss.ExecuteEcsAttack(stats, attack, 100f, Vector2.down,
                    game.Player.transform.position);
                Invoke(boss, "UpdateAttackWarningVisual");
                Check(warning.activeSelf && fill.color.a > 0.6f &&
                    Mathf.Approximately(fill.bounds.size.x, attack.EffectiveRange * 2f) &&
                    Vector2.Distance(warning.transform.position, movedOrigin) < 0.01f,
                    "家长范围伤害结算同步高亮原尺寸色块", output, ref failures);
                boss.gameObject.SetActive(false);
                Invoke(boss, "OnDisable");
                Check(!warning.activeSelf, "家长停用时清理范围色块", output, ref failures);
            }
            finally
            {
                Object.DestroyImmediate(boss.gameObject);
            }
        }

        private sealed class EnemyEliteProbe : IEcsActorAgent,
            IEnemyEcsAgent, IPlayerEcsAgent
        {
            private EcsWorldContext _context;
            private Entity _player;
            private Entity _teacher;
            private Entity _boss;

            public World World => _context.World;
            public bool TeacherPunctureSelected { get; private set; }
            public bool TeacherPressureSelected { get; private set; }
            public bool TeacherKnockbackQueued { get; private set; }
            public bool BossStage1Pattern { get; private set; }
            public bool BossStage2Pattern { get; private set; }
            public bool BossStage3Pattern { get; private set; }
            public bool BossAlternatesPhase3 { get; private set; }
            public int BossWarningCount { get; private set; }

            public static EnemyEliteProbe Run(GameConfig config)
            {
                try
                {
                    var probe = new EnemyEliteProbe();
                    probe._context = new EcsWorldContext(32);
                    EcsWorldContext context = probe._context;
                    probe._player = context.RegisterActor(probe, EcsActorKind.Player,
                        Vector2.left * 4f);
                    context.BindPlayer(probe._player, new EcsPlayerStatsComponent
                    {
                        MaximumHitPoints = 100f,
                        MoveSpeed = 5f,
                    });

                    probe._teacher = context.RegisterActor(probe,
                        EcsActorKind.Enemy, Vector2.right * 4f);
                    context.BindEnemy(probe._teacher,
                        EnemyStatsToEcs(config.TeacherEnemy));
                    probe.ResolveNextAttack(probe._teacher);
                    probe.TeacherPunctureSelected =
                        probe._lastAttackId == "ENMATK-003";

                    context.SetPosition(probe._teacher, Vector2.left * 0.75f);
                    context.SetPosition(probe._player, Vector2.zero);
                    probe.ResolveNextAttack(probe._teacher);
                    probe.TeacherPressureSelected =
                        probe._lastAttackId == "ENMATK-003-CLOSE";
                    probe.TeacherKnockbackQueued =
                        context.World.Get<EcsPlayerStateComponent>(
                            probe._player).PendingKnockbackDistance > 0f;
                    context.Unregister(probe._teacher);

                    probe._boss = context.RegisterActor(probe,
                        EcsActorKind.Enemy, new Vector2(0f, 3f));
                    context.BindEnemy(probe._boss,
                        EnemyStatsToEcs(config.ParentBossEnemy));
                    context.BindHealth(probe._boss, config.ParentBossEnemy.MaxHp);
                    probe.ResolveNextAttack(probe._boss);
                    probe.BossStage1Pattern =
                        probe._lastAttackId == "ENMATK-004";

                    ref EcsHealthComponent bossHealth =
                        ref context.World.Get<EcsHealthComponent>(probe._boss);
                    bossHealth.CurrentHitPoints = config.ParentBossEnemy.MaxHp * 0.5f;
                    probe.ResolveNextAttack(probe._boss);
                    probe.BossStage2Pattern =
                        probe._lastAttackId == "ENMATK-004-PHASE2";

                    bossHealth.CurrentHitPoints = config.ParentBossEnemy.MaxHp * 0.25f;
                    probe.ResolveNextAttack(probe._boss);
                    probe.BossStage3Pattern =
                        probe._lastAttackId == "ENMATK-004-PHASE3";

                    probe.ResolveNextAttack(probe._boss);
                    probe.BossAlternatesPhase3 =
                        probe._lastAttackId == "ENMATK-004-PHASE2";
                    return probe;
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception);
                    return null;
                }
            }

            private string _lastAttackId;

            private void ResolveNextAttack(Entity enemy)
            {
                EcsEnemyStateComponent state = World.Get<EcsEnemyStateComponent>(enemy);
                state.State = EcsEnemyBehaviorState.Chasing;
                state.AttackCooldownRemaining = 0f;
                World.Add(enemy, state);
                _lastAttackId = null;
                _context.Update(0f);
                // 正常完成前摇，再进入下一帧的攻击结算。
                float windup = World.Get<EcsEnemyStateComponent>(enemy).StateTimeRemaining;
                _context.Update(windup);
                _context.Update(0.02f);
            }

            private static EcsEnemyStatsComponent EnemyStatsToEcs(EnemyStats stats)
            {
                return new EcsEnemyStatsComponent
                {
                    Kind = stats.EnemyId == "ENM-03"
                        ? EcsEnemyKind.TeacherElite
                        : EcsEnemyKind.ParentBoss,
                    CollisionRadius = stats.CollisionRadius,
                    MoveSpeed = stats.MoveSpeed,
                    MaximumHitPoints = stats.MaxHp,
                    AttackRange = stats.AttackRange,
                    KnockbackDistance = stats.KnockbackDistance,
                    PreferredMinRange = stats.PreferredMinRange,
                    PreferredMaxRange = stats.PreferredMaxRange,
                    PrimaryAttack = ConvertAttack(stats.PrimaryAttack,
                        stats.EnemyId == "ENM-03"
                            ? EcsEnemyAttackKind.PiercingLine
                            : EcsEnemyAttackKind.BossShadowWave),
                    SecondaryAttack = ConvertAttack(stats.SecondaryAttack,
                        stats.EnemyId == "ENM-03"
                            ? EcsEnemyAttackKind.MeleeRange
                            : EcsEnemyAttackKind.BossPiercingLine),
                    TertiaryAttack = ConvertAttack(stats.TertiaryAttack,
                        EcsEnemyAttackKind.BossHomingFire),
                };
            }

            private static EcsEnemyAttackComponent ConvertAttack(
                EnemyAttackConfig attack, EcsEnemyAttackKind kind)
            {
                if (!attack.IsConfigured)
                {
                    return default;
                }

                return new EcsEnemyAttackComponent
                {
                    AttackConfigId = attack.AttackConfigId,
                    AttackKind = kind,
                    WarningKind = attack.WarningType == EnemyWarningType.DirectionLine
                        ? EcsEnemyWarningKind.DirectionLine
                        : attack.WarningType == EnemyWarningType.MeleeCircle
                            ? EcsEnemyWarningKind.MeleeCircle
                            : attack.WarningType == EnemyWarningType.FullArena
                                ? EcsEnemyWarningKind.FullArena
                                : attack.WarningType == EnemyWarningType.MultiLine
                                    ? EcsEnemyWarningKind.MultiLine
                                    : EcsEnemyWarningKind.FlashPoint,
                    TargetRule = attack.TargetRule ==
                        EnemyTargetRule.PlayerLockedPosition
                            ? EcsEnemyTargetRule.PlayerLockedPosition
                            : EcsEnemyTargetRule.PlayerCurrentPosition,
                    EffectiveRange = attack.EffectiveRange,
                    Damage = attack.Damage,
                    AttackInterval = attack.AttackInterval,
                    TelegraphDuration = attack.TelegraphDuration,
                    ActiveDuration = attack.ActiveDuration,
                    RecoveryDuration = attack.RecoveryDuration,
                    ProjectileSpeed = attack.ProjectileSpeed,
                    ProjectileRadius = attack.ProjectileRadius,
                    ProjectileLifetime = attack.ProjectileLifetime,
                    IsConfigured = true,
                };
            }

            public void SetEcsAttackWarning(bool enabled,
                EcsEnemyAttackComponent attack, Vector2 targetPosition)
            {
                if (enabled && (attack.AttackKind == EcsEnemyAttackKind.BossShadowWave ||
                    attack.AttackKind == EcsEnemyAttackKind.BossPiercingLine ||
                    attack.AttackKind == EcsEnemyAttackKind.BossHomingFire))
                {
                    BossWarningCount++;
                }
            }

            public void ExecuteEcsAttack(EcsEnemyStatsComponent stats,
                EcsEnemyAttackComponent attack, float distance, Vector2 toTarget,
                Vector2 targetPosition)
            {
                _lastAttackId = attack.AttackConfigId;
            }

            public void MoveEcsWithPath(Entity enemyEntity, Vector2 target,
                Vector2 fallbackDirection, float moveSpeed, float deltaTime)
            {
                if (_context.TryGetPosition(enemyEntity, out Vector2 current))
                {
                    _context.SetPosition(enemyEntity,
                        Vector2.MoveTowards(current, target, moveSpeed * deltaTime));
                }
            }

            public void CaptureEcsInput(EcsWorldContext context, Entity entity)
            {
            }

            public void NotifyEcsModeChanged(EcsAttackMode mode)
            {
            }

            public void NotifyEcsDodgeStarted()
            {
            }

            public void NotifyEcsDodgeFinished()
            {
            }

            public void SetEcsInvincible(bool value)
            {
            }

            public void ExecuteEcsAttack(EcsPlayerStatsComponent stats,
                EcsAttackMode mode, Vector2 aimDirection, float damage)
            {
            }

            public void ApplyEcsMovement(Vector2 nextPosition)
            {
                _context.SetPosition(_player, nextPosition);
            }

            public void ApplyEcsPosition(Vector2 position)
            {
            }

            public void DestroyFromEcs()
            {
            }
        }

        private sealed class EnemyBehaviorProbe : IEnemyEcsAgent, IPlayerEcsAgent
        {
            private EcsWorldContext _context;
            private Entity _rangedEntity;
            private Entity _studentEntity;
            private Vector2 _playerPosition;

            public EcsWorldContext Context => _context;
            public World World => _context.World;
            public bool RangedProbeMoved { get; private set; }
            public bool RangedMovementTimeAdvanced { get; private set; }
            public bool AttackTargetWasRelocked { get; private set; }
            public int RangedProjectileCount { get; private set; }
            public bool StudentChargeStarted { get; private set; }
            public float StudentChargeDistance { get; private set; }
            public int StudentSwipeCount { get; private set; }

            public static EnemyBehaviorProbe Run(GameConfig config)
            {
                try
                {
                    var probe = new EnemyBehaviorProbe();
                    probe._context = new EcsWorldContext(16);
                    EcsWorldContext context = probe._context;
                    probe._playerPosition = Vector2.zero;
                    Entity player = context.RegisterActor(probe, EcsActorKind.Player,
                        probe._playerPosition);
                    context.BindPlayer(player, new EcsPlayerStatsComponent
                    {
                        MaximumHitPoints = 100f,
                        MoveSpeed = 5f,
                    });

                    probe._rangedEntity = context.RegisterActor(probe,
                        EcsActorKind.Enemy, new Vector2(5f, 0f));
                    context.BindEnemy(probe._rangedEntity,
                        EnemyStatsToEcs(config.RangedEnemy));
                    context.SetPosition(probe._rangedEntity, new Vector2(5f, 0f));
                    float previousMovementTime = context.World.Get<EcsEnemyStateComponent>(
                        probe._rangedEntity).MovementTime;
                    context.FixedUpdate(0.2f);
                    probe.RangedMovementTimeAdvanced = Mathf.Approximately(
                        context.World.Get<EcsEnemyStateComponent>(probe._rangedEntity).MovementTime,
                        previousMovementTime + 0.2f);
                    probe.RangedProbeMoved =
                        Vector2.Distance(new Vector2(5f, 0f),
                            probe.GetProbePosition(probe._rangedEntity)) > 0.05f;

                    probe._studentEntity = context.RegisterActor(probe,
                        EcsActorKind.Enemy, new Vector2(-3.2f, 0f));
                    context.BindEnemy(probe._studentEntity,
                        EnemyStatsToEcs(config.ChaserEnemy));
                    context.SetPosition(probe._studentEntity, new Vector2(-3.2f, 0f));
                    EcsEnemyStateComponent student =
                        context.World.Get<EcsEnemyStateComponent>(probe._studentEntity);
                    student.State = EcsEnemyBehaviorState.Windup;
                    student.CurrentAttackIndex = 0;
                    student.StateTimeRemaining = 0.01f;
                    student.AttackTargetPosition = probe._playerPosition;
                    student.AttackDirection = Vector2.right;
                    student.AttackHasResolved = false;
                    context.World.Add(probe._studentEntity, student);
                    context.Update(0.02f);
                    probe.StudentChargeStarted =
                        context.World.Get<EcsEnemyStateComponent>(
                            probe._studentEntity).State ==
                        EcsEnemyBehaviorState.Attacking;

                    // A long fixed step reaches the charge endpoint through the
                    // same movement command used by Play mode.
                    context.FixedUpdate(0.4f);

                    EcsEnemyStateComponent ranged =
                        context.World.Get<EcsEnemyStateComponent>(probe._rangedEntity);
                    ranged.State = EcsEnemyBehaviorState.Windup;
                    ranged.CurrentAttackIndex = 0;
                    ranged.StateTimeRemaining = 0.01f;
                    ranged.AttackTargetPosition = probe._playerPosition;
                    ranged.AttackHasResolved = false;
                    context.World.Add(probe._rangedEntity, ranged);
                    probe._playerPosition = Vector2.up;
                    context.SetPosition(player, probe._playerPosition);
                    context.Update(0.02f);
                    context.Update(0.02f);
                    return probe;
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception);
                    return null;
                }
            }

            public Entity GetProbeEnemy(EnemyType type)
            {
                return type == EnemyType.BookStationeryRanged
                    ? _rangedEntity
                    : _studentEntity;
            }

            private Vector2 GetProbePosition(Entity entity)
            {
                return _context.TryGetPosition(entity, out Vector2 position)
                    ? position
                    : Vector2.zero;
            }

            private static EcsEnemyStatsComponent EnemyStatsToEcs(EnemyStats stats)
            {
                return new EcsEnemyStatsComponent
                {
                    Kind = stats.EnemyId == "ENM-01"
                        ? EcsEnemyKind.BookStationeryRanged
                        : EcsEnemyKind.StudentMelee,
                    CollisionRadius = stats.CollisionRadius,
                    MoveSpeed = stats.MoveSpeed,
                    MaximumHitPoints = stats.MaxHp,
                    AttackRange = stats.AttackRange,
                    PreferredMinRange = stats.PreferredMinRange,
                    PreferredMaxRange = stats.PreferredMaxRange,
                    StrafeSpeedMultiplier = 1.35f,
                    ChargeSpeedMultiplier = 2.8f,
                    PrimaryAttack = new EcsEnemyAttackComponent
                    {
                        AttackKind = stats.PrimaryAttack.AttackType ==
                            EnemyAttackType.DirectProjectile
                                ? EcsEnemyAttackKind.DirectProjectile
                                : EcsEnemyAttackKind.MeleeRange,
                        WarningKind = stats.PrimaryAttack.WarningType ==
                            EnemyWarningType.MeleeCircle
                                ? EcsEnemyWarningKind.MeleeCircle
                                : EcsEnemyWarningKind.FlashPoint,
                        TargetRule = EcsEnemyTargetRule.PlayerCurrentPosition,
                        EffectiveRange = stats.PrimaryAttack.EffectiveRange,
                        Damage = stats.PrimaryAttack.Damage,
                        AttackInterval = stats.PrimaryAttack.AttackInterval,
                        TelegraphDuration = stats.PrimaryAttack.TelegraphDuration,
                        ActiveDuration = stats.PrimaryAttack.ActiveDuration,
                        RecoveryDuration = stats.PrimaryAttack.RecoveryDuration,
                        ProjectileSpeed = stats.PrimaryAttack.ProjectileSpeed,
                        ProjectileRadius = stats.PrimaryAttack.ProjectileRadius,
                        ProjectileLifetime = stats.PrimaryAttack.ProjectileLifetime,
                        IsConfigured = true,
                    },
                };
            }

            public void MoveEcsWithPath(Entity enemyEntity, Vector2 target,
                Vector2 fallbackDirection, float moveSpeed, float deltaTime)
            {
                if (!_context.TryGetPosition(enemyEntity, out Vector2 current))
                {
                    return;
                }

                float maxStep = moveSpeed * deltaTime;
                Vector2 next = Vector2.MoveTowards(current, target, maxStep);
                _context.SetPosition(enemyEntity, next);
                if (enemyEntity == _studentEntity)
                {
                    StudentChargeDistance = Vector2.Distance(next,
                        new Vector2(-3.2f, 0f));
                }
            }

            public void SetEcsAttackWarning(bool enabled,
                EcsEnemyAttackComponent attack, Vector2 targetPosition)
            {
            }

            public void ExecuteEcsAttack(EcsEnemyStatsComponent stats,
                EcsEnemyAttackComponent attack, float distance, Vector2 toTarget,
                Vector2 targetPosition)
            {
                if (attack.AttackKind == EcsEnemyAttackKind.DirectProjectile)
                {
                    RangedProjectileCount++;
                    AttackTargetWasRelocked = targetPosition == _playerPosition;
                }
                else if (attack.AttackKind == EcsEnemyAttackKind.MeleeRange)
                {
                    StudentSwipeCount++;
                }
            }

            public void CaptureEcsInput(EcsWorldContext context, Entity entity)
            {
            }

            public void NotifyEcsModeChanged(EcsAttackMode mode)
            {
            }

            public void NotifyEcsDodgeStarted()
            {
            }

            public void NotifyEcsDodgeFinished()
            {
            }

            public void SetEcsInvincible(bool value)
            {
            }

            public void ExecuteEcsAttack(EcsPlayerStatsComponent stats,
                EcsAttackMode mode, Vector2 aimDirection, float damage)
            {
            }

            public void ApplyEcsMovement(Vector2 nextPosition)
            {
            }

            public void ApplyEcsPosition(Vector2 position)
            {
            }

            public void DestroyFromEcs()
            {
            }
        }

        private static void CheckUniqueUpgradeAttributes(System.Text.StringBuilder output,
            ref int failures)
        {
            var runtime = new SkillRuntime(SkillCatalog.AllSkills);
            Random.State savedRandom = Random.state;
            bool unique = true;
            bool formalIds = true;
            try
            {
                Random.InitState(417);
                for (int iteration = 0; iteration < 256; iteration++)
                {
                    string[] picks = runtime.PickFour();
                    var ids = new System.Collections.Generic.HashSet<string>();
                    unique &= picks.Length == 4;
                    foreach (string pick in picks)
                    {
                        unique &= ids.Add(pick);
                        formalIds &= SkillCatalog.FindSkill(pick) != null;
                    }
                }
            }
            finally
            {
                Random.state = savedRandom;
            }
            Check(unique, "连续 256 轮四选一均提供四个不同技能", output, ref failures);
            Check(formalIds, "四选一候选全部来自正式技能目录",
                output, ref failures);
            string maxedId = SkillCatalog.AllSkills[0].Id;
            runtime.AddSkill(maxedId);
            runtime.AddSkill(maxedId);
            runtime.AddSkill(maxedId);
            Check(!runtime.PickFour().Contains(maxedId),
                "正式技能达到 3 级后从候选池移除", output, ref failures);
        }

        private static void CheckCornerKnockback(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            EcsWorldContext context = game.EcsRuntime;
            Entity player = game.Player.EcsEntity;
            Rigidbody2D body = game.Player.GetComponent<Rigidbody2D>();
            Vector2 originalPosition = body.position;
            Vector2 originalVelocity = body.velocity;
            float originalHp = game.Player.Health.Current;
            EcsPlayerStateComponent originalState = context.World.Get<EcsPlayerStateComponent>(player);
            EcsPlayerInputComponent originalInput = context.World.Get<EcsPlayerInputComponent>(player);
            SimulationMode2D originalSimulation = Physics2D.simulationMode;
            EnemyController teacher = null;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.Script;
                Vector2 corner = game.ActiveRoom.Center + game.Config.RoomSize * 0.5f -
                    Vector2.one * 0.75f;
                game.Player.ApplyEcsPosition(corner);
                body.velocity = Vector2.zero;
                context.SetPosition(player, corner);
                context.World.Add(player, new EcsPlayerStateComponent());
                context.World.Add(player, new EcsPlayerInputComponent());
                teacher = EnemyController.Create(EnemyType.TeacherElite,
                    game.Config.TeacherEnemy, corner - Vector2.one * 0.7f,
                    game.Player.transform);
                teacher.GetComponent<Rigidbody2D>().simulated = false;
                context.World.Add(teacher.EcsEntity, new EcsEnemyStateComponent
                {
                    State = EcsEnemyBehaviorState.Attacking,
                    CurrentAttackIndex = 1,
                    StateTimeRemaining = game.Config.TeacherEnemy.SecondaryAttack.ActiveDuration,
                });
                Physics2D.SyncTransforms();
                context.Update(0f);
                float initialKnockback = context.World.Get<EcsPlayerStateComponent>(player)
                    .PendingKnockbackDistance;
                Check(initialKnockback > 0f, "老师近身攻击通过正常 ECS 流程触发击退",
                    output, ref failures);

                // 固定步进真实物理碰撞，让墙角阻挡玩家的击退位移。
                context.World.Add(player, new EcsPlayerInputComponent());
                context.FixedUpdate(0.02f);
                Physics2D.Simulate(0.02f);
                Check(context.World.Get<EcsPlayerStateComponent>(player)
                    .PendingKnockbackDistance < initialKnockback,
                    "击退剩余距离在固定步进后写回 ECS", output, ref failures);

                bool positionBounded = true;
                for (int step = 0; step < 40; step++)
                {
                    context.FixedUpdate(0.02f);
                    Physics2D.Simulate(0.02f);
                    context.TryGetPosition(player, out Vector2 logicalPosition);
                    positionBounded &= Vector2.Distance(logicalPosition, body.position) < 0.2f;
                }
                Check(positionBounded, "墙角阻挡后的位移不会持续累积到逻辑坐标",
                    output, ref failures);
                Check(Mathf.Approximately(context.World.Get<EcsPlayerStateComponent>(player)
                    .PendingKnockbackDistance, 0f), "墙角击退会在有限时间内结束",
                    output, ref failures);

                Vector2 stoppedPosition = body.position;
                for (int step = 0; step < 10; step++)
                {
                    context.FixedUpdate(0.02f);
                    Physics2D.Simulate(0.02f);
                }
                Check(Vector2.Distance(stoppedPosition, body.position) < 0.03f,
                    "击退结束后静止玩家不再被持续推移", output, ref failures);
                context.World.Add(player, new EcsPlayerInputComponent
                {
                    MoveDirection = -Vector2.one.normalized,
                });
                for (int step = 0; step < 5; step++)
                {
                    context.FixedUpdate(0.02f);
                    Physics2D.Simulate(0.02f);
                }
                Check(Vector2.Distance(stoppedPosition, body.position) > 0.3f,
                    "击退结束后玩家可以正常离开墙角", output, ref failures);
            }
            finally
            {
                if (teacher != null) Object.DestroyImmediate(teacher.gameObject);
                Physics2D.simulationMode = originalSimulation;
                game.Player.ApplyEcsPosition(originalPosition);
                body.velocity = originalVelocity;
                context.SetPosition(player, originalPosition);
                context.World.Add(player, originalState);
                context.World.Add(player, originalInput);
                game.Player.Health.Heal(originalHp - game.Player.Health.Current);
                Physics2D.SyncTransforms();
            }
        }

        private static void CheckWallAdjacentRangedAttack(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            Vector2 playerPosition = game.Player.transform.position;
            Vector2 aimDirection = Vector2.up;
            Vector2 bodyExtents = new Vector2(0.36f, 0.36f);
            Vector2 spawn = PlayerController.ResolveRangedSpawnPosition(
                playerPosition, aimDirection, bodyExtents, Physics2D.AllLayers);
            Check(spawn.y >= playerPosition.y &&
                Vector2.Dot(spawn - playerPosition, aimDirection) >= 0f,
                "贴墙远程攻击保持玩家瞄准方向", output, ref failures);

            Vector2 resolvedWithNoWall = PlayerController.ResolveRangedSpawnPosition(
                playerPosition, aimDirection, bodyExtents, 0);
            Check(Vector2.Dot(resolvedWithNoWall - playerPosition, aimDirection) > 0f,
                "贴墙远程攻击不会反向发射", output, ref failures);
        }

        private static void CheckHealthTextLayout(GameUI ui,
            System.Text.StringBuilder output, ref int failures)
        {
            var panel = (RectTransform)ui.GetHudTransform().Find("Health");
            Vector2 originalSize = panel.sizeDelta;
            bool inside = true;
            try
            {
                foreach (float width in new[] { 248f, 264f, 282f })
                {
                    panel.sizeDelta = new Vector2(width, originalSize.y);
                    Canvas.ForceUpdateCanvases();
                    foreach (string name in new[] { "Health Label", "Health Value" })
                    {
                        var rect = (RectTransform)panel.Find(name);
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector2 local = panel.InverseTransformPoint(corner);
                            inside &= local.x >= panel.rect.xMin && local.x <= panel.rect.xMax &&
                                local.y >= panel.rect.yMin && local.y <= panel.rect.yMax;
                        }
                    }
                }
            }
            finally
            {
                panel.sizeDelta = originalSize;
                Canvas.ForceUpdateCanvases();
            }
            Check(inside, "血量标签和数值在三种面板宽度下均保持完整可见",
                output, ref failures);
        }

        private static void CheckBattleHud(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            Transform hud = game.UI.GetHudTransform();
            BattleHudStyle style = Resources.Load<BattleHudStyle>("UI/BattleHudStyle");
            Check(style != null, "战斗 HUD 加载独立素材配置", output, ref failures);
            Check(hud.GetComponentsInChildren<Graphic>(true).Count(g => g.raycastTarget) == 1 &&
                hud.Find("Button 暂停").GetComponent<Button>() != null,
                "HUD 只有暂停按钮拦截指针，战斗区域保持透明", output, ref failures);
            Check(hud.Find("Room/Room Value").GetComponent<Text>().text == "房间 01" &&
                hud.Find("Room/Wave Value").GetComponent<Text>().text.Contains(
                    game.ActiveRoom.TotalWaves.ToString()) &&
                hud.Find("Room/Enemy Count").GetComponent<Text>().text ==
                    "剩余敌人 " + game.ActiveRoom.AliveCount,
                "房间、波次与剩余敌人读取当前战斗数据", output, ref failures);

            game.Player.Health.TakeDamage(7f);
            game.UI.RefreshNow();
            Check(hud.Find("Health/Health Value").GetComponent<Text>().text == "93 / 100" &&
                Mathf.Abs(hud.Find("Health/Health Bar/Fill").GetComponent<Image>().fillAmount - 0.93f) < 0.001f,
                "玩家受伤同步更新 HP 数值与填充", output, ref failures);
            game.Player.Health.Heal(7f);

            var world = game.EcsRuntime.World;
            world.TryGet(game.Player.EcsEntity, out EcsPlayerStateComponent original);
            EcsPlayerStateComponent changed = original;
            changed.AttackMode = EcsAttackMode.Melee;
            changed.DodgeCooldownRemaining = game.Config.DodgeCooldown * game.DodgeCooldownMul * 0.5f;
            world.Add(game.Player.EcsEntity, in changed);
            game.UI.RefreshNow();
            Check(hud.Find("Weapon/Weapon Name").GetComponent<Text>().text == "电吉他" &&
                Mathf.Abs(hud.Find("Dodge/Dodge Bar/Fill").GetComponent<Image>().fillAmount - 0.5f) < 0.001f &&
                hud.Find("Dodge/Dodge Value").GetComponent<Text>().text.Contains("s"),
                "形态切换与闪避冷却同步更新武器和槽进度", output, ref failures);
            world.Add(game.Player.EcsEntity, in original);
            game.UI.RefreshNow();
            Check(hud.Find("Weapon/Weapon Name").GetComponent<Text>().text == "KEYTAR" &&
                hud.Find("Dodge/Dodge Value").GetComponent<Text>().text.Contains("就绪"),
                "远程形态和闪避就绪正确恢复", output, ref failures);

            EnemyController target = game.ActiveRoom.FindHudTarget(game.Player.transform.position);
            target.Health.TakeDamage(1f);
            game.UI.RefreshNow();
            Check(hud.Find("Enemy Health/Enemy Value").GetComponent<Text>().text.Contains(target.DisplayName) &&
                Mathf.Abs(hud.Find("Enemy Health/Enemy Bar/Fill").GetComponent<Image>().fillAmount -
                    target.Health.Current / target.Health.Max) < 0.001f,
                "敌人栏显示真实类型并跟随生命值变化", output, ref failures);
            target.Health.Heal(1f);

            Check(hud.Find("Effects") == null, "战斗 HUD 不显示增益栏", output, ref failures);

            var layout = new RoomLayout { Name = "HUD target test" };
            layout.Wave1.AddRange(new[] { EnemyType.BookStationeryRanged, EnemyType.StudentMelee,
                EnemyType.TeacherElite, EnemyType.ParentBoss });
            RoomController otherRoom = RoomController.Load(game.Config, layout,
                game.Player.transform, new Vector2Int(20, 20), false, 100);
            try
            {
                otherRoom.Activate();
                EnemyController boss = otherRoom.FindHudTarget(otherRoom.Center);
                Check(boss.Tier == 4 && game.ActiveRoom.FindHudTarget(game.Player.transform.position) == target,
                    "敌人栏优先 Boss 且不会读取其他房间的目标", output, ref failures);
                boss.Health.TakeDamage(99999);
                EnemyController elite = otherRoom.FindHudTarget(otherRoom.Center);
                Check(elite.Tier == 3, "Boss 死亡后敌人栏切换到精英", output, ref failures);
                elite.Health.TakeDamage(99999);
                var ordinary = otherRoom.GetEnemiesForTest();
                ordinary[0].transform.position = otherRoom.Center;
                ordinary[1].transform.position = otherRoom.Center + Vector2.right * 4;
                Check(otherRoom.FindHudTarget(otherRoom.Center) == ordinary[0],
                    "普通敌人之间显示距离最近的存活目标", output, ref failures);
                foreach (EnemyController enemy in ordinary) enemy.Health.TakeDamage(99999);
                Check(otherRoom.FindHudTarget(otherRoom.Center) == null,
                    "敌人清空后不保留死亡目标", output, ref failures);
            }
            finally { otherRoom.Teardown(); }

            GameObject preview = new GameObject("HUD responsive test", typeof(RectTransform));
            try
            {
                RectTransform root = (RectTransform)preview.transform;
                BattleHudView responsive = preview.AddComponent<BattleHudView>();
                responsive.Initialize(style, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), () => { });
                bool inside = true;
                foreach (Vector2 size in new[] { new Vector2(1500, 800), new Vector2(1280, 720),
                    new Vector2(1024, 768), new Vector2(1920, 820) })
                {
                    root.sizeDelta = size;
                    responsive.ApplyLayout(size);
                    foreach (RectTransform rect in preview.GetComponentsInChildren<RectTransform>(true))
                    {
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector2 local = root.InverseTransformPoint(corner);
                            inside &= local.x >= root.rect.xMin - 0.1f && local.x <= root.rect.xMax + 0.1f &&
                                local.y >= root.rect.yMin - 0.1f && local.y <= root.rect.yMax + 0.1f;
                        }
                    }
                }
                Check(inside, "HUD 在原型、16:9、4:3 和超宽画面中均不越界", output, ref failures);
            }
            finally { Object.DestroyImmediate(preview); }
            game.UI.RefreshNow();
        }

        private static void CheckEnemyWallMovement(GameManager game,
            System.Text.StringBuilder output, ref int failures)
        {
            SimulationMode2D originalSimulation = Physics2D.simulationMode;
            RoomController room = RoomController.Load(game.Config, game.Config.Rooms[1],
                game.Player.transform, new Vector2Int(10, 10), false, 3);
            EnemyController enemy = null;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.Script;
                foreach (EnemyType type in new[] { EnemyType.BookStationeryRanged,
                    EnemyType.StudentMelee, EnemyType.TeacherElite, EnemyType.ParentBoss })
                {
                    EnemyStats stats = EnemyConfigCatalog.Get(game.Config, type);
                    Pathfinder finder = room.GetPathfinder(stats.CollisionRadius);
                    Vector2 start = room.Center + new Vector2(-4.5f, 0f);
                    Vector2 goal = room.Center + new Vector2(4.5f, 0f);
                    enemy = EnemyController.Create(type, stats, start, game.Player.transform);
                    enemy.SetPathfinder(finder);
                    Rigidbody2D body = enemy.GetComponent<Rigidbody2D>();
                    Physics2D.SyncTransforms();
                    bool bodyClear = true;
                    int reversals = 0;
                    Vector2 previousStep = Vector2.zero;
                    for (int step = 0; step < 600; step++)
                    {
                        Vector2 previous = body.position;
                        enemy.MoveEcsWithPath(enemy.EcsEntity, goal, goal - previous,
                            stats.MoveSpeed, 0.02f);
                        Physics2D.Simulate(0.02f);
                        Vector2 movement = body.position - previous;
                        bodyClear &= !finder.IsBodyBlocked(body.position);
                        if (movement.sqrMagnitude > 0.000001f)
                        {
                            if (previousStep.sqrMagnitude > 0.000001f &&
                                Vector2.Dot(previousStep.normalized, movement.normalized) < -0.5f)
                                reversals++;
                            previousStep = movement;
                        }
                    }
                    Check(bodyClear && Vector2.Distance(body.position, goal) < 0.1f &&
                        reversals == 0, $"{type} 真实物理绕过障碍且不反复折返",
                        output, ref failures);

                    Vector2 wallTarget = room.Center + new Vector2(game.Config.RoomSize.x, 0f);
                    for (int step = 0; step < 250; step++)
                    {
                        enemy.MoveEcsWithPath(enemy.EcsEntity, wallTarget,
                            wallTarget - body.position, stats.MoveSpeed, 0.02f);
                        Physics2D.Simulate(0.02f);
                    }
                    Vector2 stopped = body.position;
                    float settlingTravel = 0f;
                    for (int step = 0; step < 120; step++)
                    {
                        Vector2 previous = body.position;
                        enemy.MoveEcsWithPath(enemy.EcsEntity, wallTarget,
                            wallTarget - previous, stats.MoveSpeed, 0.02f);
                        Physics2D.Simulate(0.02f);
                        settlingTravel += Vector2.Distance(previous, body.position);
                    }
                    Check(settlingTravel < 0.03f &&
                        stopped.x <= room.Center.x + game.Config.RoomSize.x * 0.5f -
                            0.32f - stats.CollisionRadius + 0.01f,
                        $"{type} 墙外目标会在安全位置停稳，持续两秒无贴墙抖动",
                        output, ref failures);

                    float wallY = game.Config.RoomSize.y * 0.5f - 0.32f -
                        stats.CollisionRadius - 0.05f;
                    Vector2 alongWallStart = room.Center + new Vector2(-4.1f, wallY);
                    Vector2 alongWallGoal = room.Center + new Vector2(4f, wallY);
                    var path = finder.Find(alongWallStart, alongWallGoal);
                    Check(path.Count > 0 && path[0].x >= alongWallStart.x,
                        $"{type} 贴墙直行的首个路点朝向目标", output, ref failures);
                    Object.DestroyImmediate(enemy.gameObject);
                    enemy = null;
                }
            }
            finally
            {
                if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
                room.Teardown();
                Physics2D.simulationMode = originalSimulation;
            }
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
