# TinySweet · 第七避难所 v0.3.1

Windows x64 第三人称 3D 生存沙盒试玩版。玩家以普通居民身份从避难所进入旧工厂，搜取物资、绕过或击退巡逻员，从南门撤离。单人离线运行，场景和人物为原创程序建模。当前失物流转和救援采用规则模拟，完整市场、自由对话和多人模式尚未开放。

## 第一次出发

完整解压后运行 `TinySweet.exe`。朝大厅的 07 号闸门前进，按 E 出发。进入车间后左侧有黄色物资箱，靠近按 E 搜取。按 Tab 查看背包。南门位于出生点身后，进入绿色区域后按 E 撤离。拾取时分配唯一编号，撤离、转手和读档保留编号。倒地后有熟人救援、陌生人、自行脱困和被俘事件。

- 默认 WASD 移动，Shift 快跑，空格跳跃，按住 Ctrl 下蹲。鼠标自由环视，滚轮缩放，V 复位。
- 左键单发射击，R 装填，Q 使用水或口粮。准星变黄表示已瞄准可见目标。可利用货架、矮障碍或维修通道绕路。
- 主菜单或暂停菜单打开「游戏设置 → 键位设置」，可重新绑定 24 个动作，按 Esc 取消。键位和视角设置分别存放在 `user://controls.cfg` 和 `user://camera.cfg`。
- Esc 暂停游戏并释放鼠标。Tab 打开面板时世界仍在运行。P 暂停时间或中止快进。在避难所用 1、2、3 切换倍率，F7 快进七天。
- F5 保存，F9 读取后按 P 继续。支持 v0.1 和 v0.2 升级，第一次保存前建议备份原存档。返回主菜单或退出前请手动保存。详见 [PLAY.txt](PLAY.txt)。

## v0.3.1 射击与翻越

- 旧工厂按住鼠标右键瞄准，松开恢复视角。开火时显示弹道和落点，命中与掩体判断使用同一条路径。黄色为玩家，红色为巡逻员。
- 4 拔枪或收枪，5 用最快能拿到的绷带包扎最重伤处，6 中止取用，Q 继续用于补给。新动作均可在设置里改键，已有绑定优先保留。
- 面向低路障或物资箱，出现提示后按住跳跃键 0.23 秒自动翻越。轻按仍为跳跃。动作开始前再次检查正前方、通过空间及落点。
- [v0.3.1 测试记录](TESTS-v0.3.1.md)

## v0.3 装备与脱险

- Tab 打开四页个人档案。点选物品后按 R 旋转，点击空格放置。进入工具箱可把扳手横放到腰带，检查重量变化。重载增加冲刺消耗，步行仍可用。
- 在伤病页选择六个部位之一，使用随身绷带。取用耗时取决于位置和双臂伤势，途中放下整包可中断。回避难所后可免费休养、诊疗、买绷带或接维修零工。
- 失物页可查坐标、取回包裹、访问储物柜和赎回旧货。拾荒者可以取走包内的急救包，其他内容物保留。到餐桌把口粮交给林岚可建立救援关系。被俘时始终可免费等待放行。
- 地面的包裹与当次探索刷新分开保存。存档格式为版本 2，文件名保持不变。旧版已带回物资进入储物柜，在途搜获物按原进度迁入随身容器。升级后请勿用旧程序覆盖。
- [测试与范围](TESTS-v0.3.md)

## 目录

- `Core` 是不依赖 Godot 的时钟、物品、居民与 JSON 存档。玩家编号 0，居民编号 1 到 1000。Expedition 管理探索，Gear 管理容器树和物品位置，Recovery 处理六部位伤病与脱险。
- `Game` 是 Godot 工程。Main 处理控制、HUD 和性能采样。Menu 管理菜单、焦点和鼠标模式。Bindings 管理改键，Movement 负责碰撞与姿态，Shelter、Factory 和 Residents 构建 3D 场景与人物。Encounter 管理视线与战斗。Field 和 Clinic 绘制物品、康复和脱险界面。
- `Tests` 是无外部测试框架的 C# 回归测试。使用 `dotnet run --project Tests -c Release` 运行。
- `tools` 提供构建、授权说明导出、性能对照和模型负载脚本。测试数据和发行物写入 `artifacts`，工具缓存写入 `.work`，均不纳入 Git。

## 从源码构建

1. 用 Windows x64、PowerShell 7、.NET SDK 9.0.102 和 .NET 8.0.12 运行时。SDK 由 global.json 锁定，目标框架 net8.0。
2. 将 Godot 4.5.1 stable .NET win64 解压到 `.work/engine`。目录名保留为 `Godot_v4.5.1-stable_mono_win64`。下载包 SHA-256 为 `8ce2346c05c8a9674ab267b4a0a7e2764a6e47da730713aa932c2a6db774a239`。NuGet.Config 读取引擎自带 SDK 包并从 nuget.org 恢复运行时。
3. 将对应的 .NET 导出模板中两个 windows_release_x86_64 可执行文件放进上述引擎目录的 `editor_data/export_templates/4.5.1.stable.mono`。构建脚本逐个核对 SHA-256，并使用便携模式。
4. 在项目根目录执行 `./tools/Build.ps1`。脚本依次测试核心、编译、导入、验证按键、导出和收集许可文件。关闭旧程序后再覆盖导出目录。

## 窗口测试

构建后，用 PowerShell 为测试进程设定独立的临时 APPDATA，令 TINYSWEET_UI_TEST 指向同一空目录（使用正斜杠）。在项目根目录用 Godot 执行 `--path Game --audio-driver Dummy --quit-after 2200 --script ../tools/CheckMenu.gd`。脚本会在临时目录里创建测试存档和界面截图，并校验进入游戏、打开面板、暂停、返回主菜单和继续游戏时的鼠标模式，以及改键、腰带旋转放置、旧工厂拾取、撤离、读档、被俘、免费治疗和中断取用。

## 性能复查

先执行 `./tools/Benchmark.ps1 -Mode off`。如需模型对照，将 Qwen2.5-0.5B-Instruct 的 config.json、tokenizer.json、tokenizer_config.json 和 model.safetensors 放入 `.work/qwen`，准备支持 CUDA 的 Python、PyTorch、Transformers 和 safetensors。执行 `./tools/Benchmark.ps1 -Mode on -Python <python.exe 的路径>`。脚本依赖 nvidia-smi 和单张 NVIDIA GPU。模型仅生成独立的模拟工作负载，不影响 NPC 行为或存档。

## 版本维护

目标仓库为 [Smaryyang233/tinysweet](https://github.com/Smaryyang233/tinysweet)。主分支采用 main，发布前先核对远程历史。项目未上传模型权重、玩家存档或个人本机配置。
