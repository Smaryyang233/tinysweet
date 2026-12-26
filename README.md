# TinySweet · 第七避难所

Windows x64 第三人称 3D 生存沙盒技术验证版。玩家是避难所居民。当前能在大厅里走动、转动镜头、与林岚交接口粮、观察时间和居民活动、加速一周并保存进度。场景和角色由 Godot 基础网格组合生成。战斗、地表搜撤、自由对话和多人模式尚未开放。

## 试玩

完整解压发行包，运行 `TinySweet.exe`。WASD 移动，Shift 快跑，右键拖动环视，滚轮缩放，R 复位。Tab 打开居民和物品面板，靠近林岚按 E。空格暂停，1 / 2 / 3 切换倍率，F7 快进七天。F5 保存，F9 读取。详细说明见 [PLAY.txt](PLAY.txt)。

## 目录

- `Core` 是不依赖 Godot 的时钟、物品、居民与 JSON 存档。玩家编号 0，居民编号 1 到 1000。存档包含平面坐标 X/Z，旧档缺省时从中央大厅开始。
- `Game` 是 Godot 工程。Main 处理控制、UI 和性能采样。Shelter、Residents 负责实时三维场景、角色动画、镜头和碰撞。
- `Tests` 是无外部测试框架的 C# 回归测试。使用 `dotnet run --project Tests -c Release` 运行。
- `tools` 提供构建、授权说明导出、性能对照和模型负载脚本。测试数据和发行物写入 `artifacts`，工具缓存写入 `.work`，均不纳入 Git。

## 从源码构建

1. 用 Windows x64、PowerShell 7、.NET SDK 9.0.102 和 .NET 8.0.12 运行时。SDK 由 global.json 锁定，目标框架 net8.0。
2. 将 Godot 4.5.1 stable .NET win64 解压到 `.work/engine`。目录名保留为 `Godot_v4.5.1-stable_mono_win64`。下载包 SHA-256 为 `8ce2346c05c8a9674ab267b4a0a7e2764a6e47da730713aa932c2a6db774a239`。NuGet.Config 读取引擎自带 SDK 包并从 nuget.org 恢复运行时。
3. 将对应的 .NET 导出模板中两个 windows_release_x86_64 可执行文件放进上述引擎目录的 `editor_data/export_templates/4.5.1.stable.mono`。构建脚本逐个核对 SHA-256，并使用便携模式。
4. 在项目根目录执行 `./tools/Build.ps1`。脚本依次测试核心、编译、导入、验证按键、导出和收集许可文件。关闭旧程序后再覆盖导出目录。

## 性能复查

先执行 `./tools/Benchmark.ps1 -Mode off`。如需模型对照，将 Qwen2.5-0.5B-Instruct 的 config.json、tokenizer.json、tokenizer_config.json 和 model.safetensors 放入 `.work/qwen`，准备支持 CUDA 的 Python、PyTorch、Transformers 和 safetensors。执行 `./tools/Benchmark.ps1 -Mode on -Python <python.exe 的路径>`。脚本依赖 nvidia-smi 和单张 NVIDIA GPU。模型仅生成独立的模拟工作负载，不影响 NPC 行为或存档。

## 版本维护

目标仓库为 [Smaryyang233/tinysweet](https://github.com/Smaryyang233/tinysweet)。主分支采用 main，发布前先核对远程历史。项目未上传模型权重、玩家存档或个人本机配置。
