# 听澜 · Tinglan

在 Windows 上用 YouTube Music 或 Spotify 听歌，歌词和中文翻译跟着音乐滚动。按 **M** 切到迷你窗，就能提前看到下一句。

**[下载已发布的 Windows 版 · 64 位](https://github.com/BadmanL/Tinglan/releases/latest/download/Tinglan-win-x64.zip)**　·　[所有版本](https://github.com/BadmanL/Tinglan/releases)　·　[English](#english)

歌词和播放列表共用同一套字体和控件。选择「封面氛围」主题后，背景会随歌曲换色。鼠标移到歌词上时，时间和译文来源会显示在窗口顶部。

## 第一次用

1. 点上方「下载 Windows 版」。下载后，右键 **Tinglan-win-x64.zip**，选 **全部解压**。
2. 打开解压出来的文件夹，双击 **Tinglan.exe**。请保留旁边的「音源引擎」文件夹。
3. 在 YouTube Music 或 Spotify 播放歌曲。跟错播放器时，点齿轮 → 通用 → 播放来源，选你在用的播放器。

| 想做什么 | 在听澜里操作 |
| --- | --- |
| 预览下一句 | 按 **M** 打开迷你歌词，按 **Esc** 返回。圆环转满时换行。下一句可选原文、译文或跟随主窗口 |
| 查看队列、切歌 | 按 **Q**。YouTube Music 内置网页可看队列，桌面账号歌单需配对，外部 Chrome 的完整队列需启用助手 |
| 看原文、译文或双语 | 按 **B** 切换。繁体中文歌自动显示简体单语。下一首恢复原设置 |
| 选中文或英文菜单 | 点齿轮 → 通用 → 界面语言。默认跟随 Windows，非中文系统显示英文 |
| 歌词不对或缺失 | 按 **Ctrl + F** 搜索，点结果预览，再点「使用此版本」。也可以导入 LRC / TXT。按 **[** 或 **]** 微调时间 |

**翻译** 默认先找网易云音乐和 QQ 音乐。只要对齐到一行平台译文，未翻译的部分就留空。要继续补齐这些行，进入「设置 → 翻译与 AI」，关闭「有平台译文时不补译」。没有平台译文时，仍会按你的设置使用 AI。

**Spotify** 桌面版可自动识别。网页版跟随浏览器的媒体会话，请暂停其他标签页的声音。试听只有片段时，点击正在唱的歌词来同步。可用控制键取决于播放器。列表显示当前歌曲、最近播放和本地喜欢，不读取 Spotify 私人歌单。

**听写** 在找不到歌词时使用。设置 → 来源与缓存可指定歌曲语言，也可自行下载原版 Whisper Small（另占约 190 MB）。浏览器自动听写默认关闭。

支持 Windows 10 2004 及以上版本和 Windows 11 的 x64 电脑。启动时若提示缺少 WebView2，请安装[微软 WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。默认翻译无需密钥。部分歌曲没有可用歌词，听写和机器翻译也可能有误。

## English

**[Download for Windows x64](https://github.com/BadmanL/Tinglan/releases/latest/download/Tinglan-win-x64.zip)**

1. Right-click **Tinglan-win-x64.zip** and choose **Extract All**.
2. Open the extracted folder. Double-click **Tinglan.exe**. Keep the **音源引擎** folder beside it.
3. Play a song on YouTube Music or Spotify. Select the player in **Settings → General → Player** if needed.

Lyrics and the queue share the same type and controls. The album theme picks up colors from each cover. Hover over a line to see its time and translation source at the top of the window.

Press **M** for mini lyrics with the next line, **Q** for the queue and **B** to switch lyric layouts. Use **Ctrl + F** to find or import lyrics. The interface follows Windows by default. Change it in **Settings → General → Interface language**. Translations are in Chinese. Traditional Chinese songs use one Simplified Chinese line. When any platform translation matches, gaps are left blank by default. Change this under Settings → Translation & AI. Tracks with no translations can still use AI. Lyrics, timing and translations may be incomplete.

**Spotify** uses Windows media controls. For web playback, pause other tabs. Click the line you hear to sync a short preview. The queue shows the current track, recent songs and local likes. Spotify account playlists are not imported. The optional Whisper Small download uses an extra 190 MB.

## 数据与许可 · Privacy and licenses

自动匹配会向歌词服务查询歌名、歌手等信息。默认翻译和听写在本机运行。开启自定义在线翻译后，待译歌词会发送给你选择的服务。听澜是独立项目。

Song lookup sends track metadata to lyrics services. Translation and transcription run locally by default. An optional online translator receives the lines it translates. This independent project does not include any songs or lyric collections.

[构建与测试 · Build and test](BUILD.md) · [MIT](LICENSE) · [第三方组件 · Third-party notices](THIRD_PARTY.md)
