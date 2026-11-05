# Rei MVP 交接总结

日期：2026-11-04  
工程：`D:\thatGameJam`  
引擎：Unity 2022.3.62f3c1

## 本次完成范围

### 敌人寻路

- `Assets/Script/Room/Pathfinder.cs` 增加房间网格 A* 寻路。
- 障碍会按玩家/敌人体积膨胀，避免贴墙卡角。
- 路径会做视线平滑；追击型和远程压制型敌人都复用同一寻路器。
- 每帧移动都校验敌人碰撞半径，禁止跨越障碍；路径点按实际位移推进。
- 障碍数据按房间局部坐标转换到世界坐标，中央障碍等模板可正确绕行。
- 五张地图模板共用同一套寻路和房间系统。

### 无缝拼接房间

- 房间按 18×12 世界网格坐标放置，相邻房间共享对应边和门洞。
- 清房并完成四选一后，预生成下一间，玩家仍可留在旧房间。
- 只有玩家越过两间共享的门洞边界，才切换当前房间。
- 切换时游戏不移动玩家，不重置位置，也不强制进入房间中心。
- 进入新房间后，旧房间立即退出运行并异步销毁。
- `MAP-02` 中央障碍模板不会因切换而被玩家从中心卡进障碍。

### UI

- `Assets/Script/UI/GameUI.cs` 改为运行时 UGUI。
- 包含主菜单、战斗 HUD、暂停菜单、四选一和死亡结算。
- HUD 按策划文档将 HP 放左上、房间/波次放上方居中、形态与闪避放右下、强化摘要放左下。
- 主菜单支持鼠标按钮和 `Enter` / `Space` 快捷键。
- 四选一选项由 `GameManager` 提供，UI 不自行创建正式技能。
- HUD 使用 Canvas 实际尺寸计算边缘锚点；结算统计和按钮在窄窗口下仍保持在面板内。

### 生命周期与验收

- 修复关闭/返回菜单后的房间、敌人、玩家、投射物残留。
- 修复 UGUI 组件与 Canvas 的初始化时序。
- `Tools/Rei/Run Flow Smoke Test` 使用确定性场景，验证完整流程。
- 当前 `Logs/smoke_result.txt` 的 59 项断言全部通过。

## 操作方式

- `WASD`：移动
- 鼠标：瞄准
- 鼠标左键：攻击
- `Shift`：远程 / 近战切换
- `Space`：方向闪避
- `Esc`：暂停 / 继续
- `Enter` / `Space`：主菜单开始游戏

## 主要文件

- `Assets/Script/Game/GameManager.cs`
- `Assets/Script/Room/RoomController.cs`
- `Assets/Script/Room/Pathfinder.cs`
- `Assets/Script/Enemy/EnemyController.cs`
- `Assets/Script/UI/GameUI.cs`
- `Assets/Script/Data/DefaultGameConfig.cs`
- `Assets/Script/Editor/FlowSmokeTest.cs`

## 已知限制

- 美术资源仍为几何占位。
- 四选一强化仍是占位池，正式技能配置未接入。
- 所有敌人均使用同一套 A*，尚未实现按敌人职责区分的索敌策略。
- Game View 在当前编辑器会话中的鼠标输入可能不稳定；主菜单已增加 `Enter` / `Space` 可靠入口。
- `Logs/` 下的截图是验证产物，不属于正式美术。

## 重新验证

1. 打开 `Assets/Scenes/SampleScene.unity`。
2. 点击 Play。
3. 主菜单按 Enter / Space，或点击“开始游戏”。
4. 如需自动验收，执行 Unity 菜单 `Tools/Rei/Run Flow Smoke Test`。
5. 查看 `Logs/smoke_result.txt`，应显示“全部通过”。
