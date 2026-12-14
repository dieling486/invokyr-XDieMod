# invokyr-XDieMod (`InvokyrHostArmory`)

面向 **Invokyr**（Unity 6000.3 IL2CPP / Mirror）的房主专精武器与弹药模组：整合了游戏内快捷发枪菜单与底层 `BatteryTool` Harmony 弹药补丁，**仅房主（Host）安装即可让全队联机队友拾取使用并享受无限弹药 / 容量倍率效果**。

---

## 核心功能

- **游戏内物品生成菜单（默认 `F6` 开关）**：
  - **随机掷骰（Random Dice）**：房主按一次回车或空格，一颗随机骰子从视角前方约 2 米处落下，无需对准地面。左右键不能选种类。请朝开阔处使用，以免骰子落到障碍物上。
  - 骰子由房主控制，沿用原版掉骰事件的生成方式和自动投骰器的物理与结算流程。游戏根据滚停后朝上的面触发效果，无需捡起再投。
  - 从游戏骰子目录中按物品 ID 去重、等概率抽取，排除必须碰到棋盘才能结算的骰子。每次独立抽取，可能连续出现同一种。空白面、缺少作用目标等情况仍按游戏原有规则处理。
  - 生成 **猎枪（Hunter Gun）**（左右键调整数量 `x1` ~ `x10`）
  - 生成 **喷火器（Flamethrower）**（左右键调整数量 `x1` ~ `x10`）
  - **在房主面前为全员刷出套装**：自动按当前联机大厅人数，每人刷出 1 把猎枪 + 1 把喷火器
  - **在每位玩家脚边空投套装**：直接在每位队友附近刷出 1 把猎枪 + 1 把喷火器
  - 通过组件类型（`HunterGunTool` / `FlamethrowerTool`）精准匹配武器 Prefab，结合射线防穿墙计算，刷出的武器通过 Mirror 服务端同步给所有玩家。
- **实时弹药与燃料控制（Host-Authoritative）**：
  - 总开关（`ON` / `OFF`）
  - 猎枪无限弹药开关 & 弹匣倍率（`0.5x ~ 20x`，按整数四舍五入且最少 1 发）
  - 喷火器无限燃料开关 & 燃料倍率（`0.5x ~ 20x`，保留小数精度）
  - **一键立即应用并补满场上武器**：修改开关或倍率后无需重新刷枪，可立刻刷新全场（含地面、手持及背包未切出栏位）所有猎枪和喷火器
- 所有设置持久化保存至 `BepInEx\config\com.custom.invokyr.hostarmory.cfg`，并零依赖兼容 `BepInEx.ConfigurationManager`。

---

## 操作按键

| 按键 | 功能 |
|---|---|
| `F6` | 打开 / 关闭菜单（打开时自动禁用游戏输入，防止误操作） |
| `Up / Down` | 切换菜单选项 |
| `Left / Right` | 调整武器生成数量（`1~10`）或切换弹药倍率 / 开关 |
| `Enter` / `Space` | 随机掷骰、生成武器、切换开关或立即补满全场武器 |
| `Esc` / `F6` | 关闭菜单并恢复游戏输入 |

---

## 安装与使用说明

1. 在 Invokyr 游戏目录安装 **BepInEx 6 (Unity.IL2CPP x64, Bleeding Edge `6.0.788` 或更高版本)**，并启动一次游戏直到主菜单（首次启动会自动生成 `BepInEx\interop\`）。
   - *网络提示*：若首次启动时 BepInEx 下载 Unity 基础库失败，可手动下载对应 Unity 版本的基础库（如 `https://unity.bepinex.dev/libraries/6000.3.14.zip`）直接放入 `BepInEx\unity-libs\`（不要解压），然后重启游戏即可。
2. 将编译好的 `InvokyrHostArmory.dll` 放入：
   ```text
   <Invokyr目录>\BepInEx\plugins\InvokyrHostArmory\InvokyrHostArmory.dll
   ```
3. **作为房主进入对局**，按 **`F6`** 打开菜单即可发枪与调节弹药。

### 联机与游戏机制说明

- **仅房主需要安装**：队友不装模组也能正常看到、捡起、使用刷出的猎枪和喷火器，且开启无限弹药/燃料时全队完美生效。
- **倍率模式下的队友 UI**：关闭无限弹药、仅使用 `> 1x` 倍率时，实际子弹数/喷火时长在房主服务端 100% 生效；未装模组的队友在余量降到原版上限以下之前，弹药条会暂时显示满格（装了模组的客户端会自动同步上限显示）。
- **开局安全区限制**：Invokyr 原生机制在开局的**棋盘准备房**内禁止开火；在准备房刷出武器捡进背包，**掷骰子进入棋盘探险后**即可正常使用（猎枪点按左键，喷火器**长按**左键）。

---

## 从源码编译

需要 **.NET 8 SDK**（或支持 `net6.0` 目标框架的 .NET SDK），并已运行过一次安装好 BepInEx 6 IL2CPP 的 Invokyr（确保存在 `BepInEx\interop\vhs.dll`）。

```powershell
# 仅编译 Release DLL
.\build.ps1

# 编译并自动部署到 Invokyr\BepInEx\plugins\InvokyrHostArmory\
.\build.ps1 -Deploy

# 若游戏不在默认 Steam 路径，可手动指定目录
.\build.ps1 -InvokyrDir "D:\SteamLibrary\steamapps\common\Invokyr" -Deploy
```

---

## 致谢 / 参考项目

本模组在设计与实现上学习并融合了以下两个优秀开源项目的思路与底层机制：

- [gitatmax/Invokyr-Tools](https://github.com/gitatmax/Invokyr-Tools) — 游戏内 IMGUI 菜单、输入屏蔽及服务端物品生成机制
- [darkharasho/invokyr-ammo](https://github.com/darkharasho/invokyr-ammo) — `Items.BatteryTool` Harmony 弹药/燃料补丁与联机客户端 UI 同步方案

## License

[MIT](LICENSE)
