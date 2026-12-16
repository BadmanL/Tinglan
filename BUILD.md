# 听澜 1.6 · Build and test

Windows x64 桌面应用。C# 与 WinForms 负责 Windows 媒体会话、歌词、推理与窗口控制，WebView2 加载嵌入程序的本地界面。

## 构建

安装 .NET 10 SDK 和 PowerShell 7.4 或以上版本，使用已安装的 WebView2 Runtime。解压源码后，在包含本文件的目录执行下列命令。download.ps1 从模型发布页和 llama.cpp 发布页下载固定版本，并校验 SHA-256。如需与 1.2 相同的 Qwen3 0.6B Q6_K 和 Whisper Small，将第一条命令换成 `./download.ps1 -OriginalModels`，重新构建即可。

```powershell
./download.ps1
./publish.ps1 -Destination (Join-Path $PWD 'dist')
```

生成的 Tinglan.exe 和音源引擎目录需要一起使用。publish.ps1 会还原 NuGet 依赖、发布自带运行时的程序，并把适用于 win-x64 的听写动态库、翻译后端、模型和许可文件放进交付目录。app.ico 已在 src 内。源码不包括模型、已下载的三方包或播放缓存。

## 测试

测试使用 Node.js 24、.NET 10 和系统英语语音。配置和测试配对数据存放在检查程序自己的 TestData 内。先将英语语音样本生成在当前目录，或使用自己的 16 kHz 单声道 PCM WAV 文件命名为 sample.wav。speech.ps1 依赖 Windows PowerShell。下列命令从源码根目录执行。

```powershell
$env:TL_MODELS = $PWD.Path
$env:TL_SAMPLE_DIR = $PWD.Path
powershell.exe -NoProfile -Command (Get-Content -Raw ./speech.ps1)
node ./checks/time.mjs
dotnet run --project checks -c Release
```

常规检查会读取正在使用的媒体会话，并查询歌词。实机部分需要 YTMDesktop 启用 Companion Server，正在播放或暂停有词歌曲，队列含封面且至少两首。添加 `-- --loopback` 会在检查程序中低音量播放合成样本，测试指定进程回环与听写。没有对应播放器、语音或网络时，这些集成检查可能无法通过。

加 `-- --platform` 仅运行前半段检查。账号歌单配对使用 MockYtm 替身，不会请求真实账号授权。网页队列检查在测试目录生成专用扩展，Node.js 用模拟队列节点运行脚本，再向本机实例发送加密请求。测试不会向用户浏览器安装扩展。不要发布测试目录或生成的扩展，源码只应包含 src/bridge 中没有设备密钥的模板。

### 版本与播放器检查

默认测试使用固定的曲目元数据检查双语标题、不同文字的艺名、别名、同秒伴奏和同名异人。Spotify 桌面版测试使用常见会话标识。实际窗口检查可在 Spotify 播放歌曲，确认来源与进度。Spotify 公开试听没有原曲起点，点击歌词后才将试听时间换算为原曲时间。

加入 `-- --catalog` 可单独查询七首不同写法的 HOYO-MiX 歌曲。只打印曲名、译文来源、行数和耗时。请避免频繁运行，实时结果受曲库和网络影响。

### 翻译耗时复测

在同一台电脑上运行 `dotnet run --project checks -c Release -- --measure`。首次会检索《theDOGS》原文并把样本保存在检查程序旁的 MeasureData 目录。后续沿用同一份原文，将样本的 AI 译文缓存清空后连测 3 次，再测试 30 次完整译文读取。模型预热和首次读取单独记录。该命令测量从原文到可用译文的本机处理耗时，不包括媒体会话发现、网络查询和屏幕绘制。歌词版本变化会影响结果。

### 窗口验收

在独立测试目录设置环境变量 `TL_DATA`，并将 `TL_QA` 设为 `1`，可以让测试用内置网页静音，记录歌曲名、来源、行数、时间区间、当前行与队列位置到该目录下的 test-frames.jsonl。可选的 `TL_QA_VIDEO` 接受 11 位歌曲编号，启动时会打开 YouTube Music 对应播放页。使用真实用户配置时请勿设置这些变量。正常运行不产生验收日志。

`Tinglan.exe --self-check` 可在交付目录独立运行。它只做引擎诊断，返回 0 表示通过，报告存在 %LOCALAPPDATA%\Tinglan\self-check.json。退出码不反映具体歌曲的歌词质量。

## 代码入口

- src/Program.cs 和 Session.cs 管理窗口、单实例、进程生命周期、媒体轮询与异步任务。
- Identity.cs 评估曲名、歌手、版本和时长。打包时用 Brotli 合并压缩 24 个本机后端文件，EngineFiles.cs 解压时逐个核对 SHA-256。
- Media.cs 读取 Windows 系统媒体会话，按播放器和状态选源，并处理进度外推。
- Lyrics.cs 与 Models.cs 处理检索、版本打分、LRC、时间估算、本地存储和密钥保护。
- ChineseLyrics.cs 查找网易云音乐与 QQ 音乐的原文和译文。同源先按时间匹配，跨版本仅把原文相同的译文填入空行。翻译时优先读取每行已有译文，之后才读取 AI 缓存和调用模型。
- Queue.cs 接收桌面版 IPC 队列，匹配 Windows 曲目，并维护本机喜欢与历史。Companion.cs 处理用户主动发起的账号歌单配对、读取和选曲。只向本机 9863 端口请求，配对凭据使用 Windows DPAPI 单独保护。
- WebQueue.cs 和 bridge 目录实现可选 Chrome / Edge 助手。手动开启后才会在 127.0.0.1 监听，扩展仅在 music.youtube.com 执行。握手、队列及一次性选曲回应使用每次安装独立生成的 AES-GCM 密钥。未收到队列更新约 15 秒时忽略旧数据。
- MusicWeb.cs 和 bridge/player.js 在独立 WebView2 配置中打开 YouTube Music，核对消息来源，复用队列读取逻辑。只有主动打开才创建播放器。
- ReadyLyrics.cs 管理已缓存译文的即时展示和下一首预载。预载不使用外部翻译服务。ModelPack.cs 在用户选择后下载可选的 Qwen3 4B 或 Whisper Small 模型，按长度和 SHA-256 校验后再启用。
- Translate.cs 管理本机推理子进程和兼容 Chat Completions 的可选服务。Listener.cs 使用每进程回环和 Whisper，漏词重试仅使用当前播放进程在内存中的声音，暂停或跳转后清空上下文。
- ui 目录包含本地界面、歌词定位和设置。所有脚本和样式都编入主程序。

## 1.6 验收

主窗口、播放列表和迷你歌词使用同一个 WebView2 页面，沿用 Segoe UI Variable、Segoe UI 和 Microsoft YaHei UI。原词和译文行高分别为字号的 1.32 与 1.5 倍。用同一首歌切换列表，核对封面、标题、进度条、背景和字体。手动滚动后回到当前行，检查高亮位置与提示是否遮挡歌词。

- `dotnet run --project checks -c Release -- --search` 以 7 首歌曲测试三个来源。每首至少有一个来源的首条结果通过歌名、歌手和版本检查，且含 8 行以上歌词才算通过。服务限流和地区差异会影响结果。
- `Playback.cs` 保存当前曲目、时间、翻译与播放队列。最小化 6 秒后，普通跟唱窗口会释放 WebView2。手动浏览、对话框、队列及屏幕阅读器需要保留页面。恢复窗口时检查当前行与译文。`TL_QA=1` 会在指定的测试目录记录帧回调间隔与滚动位置偏差。帧回调频率不代表屏幕实际呈现帧率。
- `Finder.cs` 只负责手动检索。预览和确认都核对搜索批次及当前曲目。 `LyricPolicy.cs` 在显示时生成简体视图，统一判断是否需要补译。默认有平台译文时不读旧 AI 补译。
- 测性能时给两个版本指定不同的 TL_DATA 目录，同一设备播放同一首歌，用 Windows 的 PerfProc 进程树计数器记录私有工作集和累计 CPU 时间，用 GPU Engine 的 RunningTime 和 GPU Process Memory 的 DedicatedUsage、SharedUsage 记录 GPU 活动与显存。关闭测量用的 TL_QA 后再分发。

## Building on Windows x64

Use the .NET 10 SDK and PowerShell 7.4 or newer. Install Microsoft Edge WebView2 Runtime if needed. Run `./download.ps1` from the repository root to download and verify llama.cpp and the two model inputs. Run `./publish.ps1` to build the portable app in `dist`. To restore the original 1.2 model quality and size, use `./download.ps1 -OriginalModels` before publishing. The same application supports both sets of models.

Node.js 24 runs `node checks/time.mjs` without npm packages. Follow the test commands above for .NET integration tests. They use Windows speech synthesis, a local YouTube Music Desktop session with an active queue, and live lyrics services. The browser bridge test runs inside the .NET test suite against a temporary local instance. It does not install a browser extension. Pairing is tested with a mock server.

See [THIRD_PARTY.md](THIRD_PARTY.md) for model versions, modifications and upstream links.
