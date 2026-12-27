# TinySweet v0.5.0 · 千人社会与记忆

## 本轮复核

- `dotnet run --project Tests -c Release` 通过 200 项检查（新增旧档暗中移交隔离、格式 1 坏档回退保护、格式 5 物理时间戳严格校验与逐件显式打听回归）。`dotnet build Core/Core.csproj -c Release` 构建 net8.0 和 netstandard2.1，`dotnet build Game/TinySweet.csproj -c Release` 构建 Godot 游戏，均为 0 警告、0 错误。
- 在独立的 .NET 8 控制台项目引用 `Core/bin/Release/netstandard2.1/Core.dll`，编入 `Tests` 下的同一组源文件，核对加载目录中的 `Core.dll` 与目标程序集 SHA-256 哈希一致。200 项再次全部通过，七天模拟摘要与 `net8.0` 一致（`CB6D1B21CB5988DE66F0DCBFFB591A3543551A1C897E3775DEBE1AA20CF93B33`）。
- 依赖说明：`net8.0` 目标无外部 NuGet 包依赖；`netstandard2.1` 目标直接引用 `System.Text.Json 8.0.6` 及其传递包（`Microsoft.Bcl.AsyncInterfaces 8.0.0`、`System.Buffers 4.5.1`、`System.Memory 4.5.5`、`System.Numerics.Vectors 4.4.0`、`System.Runtime.CompilerServices.Unsafe 6.0.0`、`System.Text.Encodings.Web 8.0.0`、`System.Threading.Tasks.Extensions 4.5.4`）。
- 本轮工作树 `.work/engine` 未包含 Godot 控制台可执行文件，未重跑 Godot 无头 `test-controls` 与图形窗口脚本 `tools/CheckMenu.gd`。

### 七项改动的回归范围

| 项目 | 验证内容 |
| --- | --- |
| M1 | 三主题独立容量、恰好满额和再写一条、重复问询和公告同步、万次混写、快进七天后重载赎回。旧档按获知顺序保留原文，坏档中的超长文本、重复键和超限数量触发备份回退。 |
| M2a | 未知、仅知拾荒、过期、错编号、外出、缺钱和缺空间均不改变存档摘要。获知后仅扣费一次，原编号、内容物、近地取回、储物柜和朋友救援继续有效。 |
| M2b | 格式 2、3、4 主档和备档的混合日志清洗，保留放下、取回、交出物资和脱险操作，重存重载后必须主动问询。另用 f072eb3、92d539a、11755a9 的 Core 分别生成真实旧档，验证 v2、v3、v3 转存 v4 及含 214 条手记的 v4 升级。 |
| M2c | 旧工厂和废弃温室的跨图检查、编号 1001 单独放下和装入背包、急救包和背包先后移交。未获知时位置、时间、重量、列表和问询目标稳定，原地才能确认缺失。 |
| M2d | 同分钟售出与取回、不同来源迟报、再次遗失、再次出售、重载、异常时间戳和变更显示措辞。 |
| M3 | 同批手枪与头盔、先后遗失的背包与急救包、赎一问二、17 件同时在售及旧档中已被淘汰的居民记忆。 |
| M4 | `./tools/TestBenchmark.ps1` 在隔离目录对 on/off 检查仅新版、两版共存和仅旧版，共 6 项通过。Godot 无头运行两个 week-test 模式，报告的实际程序为 Godot 编辑器，版本为 0.5.0，各 1008 帧，存档摘要一致。未执行导出、发行程序、GPU 或模型并行负载测试。 |

### 文化与迁居

使用 0、-37、7301、123456 和 int.MaxValue 检查六名固定居民、12 个聚落、36 个街区、姓名格式、全局唯一、同种子确定性和跨城迁居。旧档迁居者按种子重放初始 Home，旧手记保留当时的署名和消息正文。

## 本版范围

- 个人手记仅展示已目击和已打听的消息快照，不回写旧记录。
- 快捷打听不消耗游戏时间，但要求在避难所内且未处于暂停、快进或取用物品状态。
- 自由文本对话、多人模式与跨城实时旅行仍保留给后续版本。
