# 听澜 · Tinglan

在 Windows 上听 YouTube Music，歌词和中文翻译跟着音乐滚动。按 **M** 切到迷你窗，就能提前看到下一句。

**[下载 Windows 版 · 64 位](https://github.com/BadmanL/Tinglan/releases/latest/download/Tinglan-win-x64.zip)**　·　[所有版本](https://github.com/BadmanL/Tinglan/releases)　·　[English](#english)

## 第一次用

1. 点上方「下载 Windows 版」。下载后，右键 **Tinglan-win-x64.zip**，选 **全部解压**。
2. 打开解压出来的文件夹，双击 **Tinglan.exe**。请保留旁边的「音源引擎」文件夹。
3. 在 YouTube Music 桌面版或 Chrome 播放歌曲。也可以点听澜上方的地球图标，在窗口里打开播放器。

| 想做什么 | 在听澜里操作 |
| --- | --- |
| 预览下一句 | 按 **M** 打开迷你歌词，按 **Esc** 返回。可在「设置 → 通用」关闭预览 |
| 查看队列、切歌 | 按 **Q**。内置网页可以直接看队列。桌面账号歌单需按提示配对，外部 Chrome 的完整队列需开启网页助手 |
| 看原文、译文或双语 | 按 **B** 切换。优先找网易云音乐、QQ 音乐的中文译文，缺行由本机 AI 补译 |
| 选中文或英文菜单 | 点齿轮 → 通用 → 界面语言。默认跟随 Windows，非中文系统显示英文 |
| 歌词不对或缺失 | 按 **Ctrl + F** 搜索或导入 LRC / TXT。按 **[** 或 **]** 微调时间 |

支持 Windows 10 2004 及以上版本和 Windows 11 的 x64 电脑。启动时若提示缺少 WebView2，请安装[微软 WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。默认翻译无需密钥。部分歌曲没有可用歌词，听写和机器翻译也可能有误。

## English

**[Download for Windows x64](https://github.com/BadmanL/Tinglan/releases/latest/download/Tinglan-win-x64.zip)**

1. Right-click **Tinglan-win-x64.zip** and choose **Extract All**.
2. Open the extracted folder. Double-click **Tinglan.exe**. Keep the **音源引擎** folder beside it.
3. Play a song in YouTube Music Desktop or Chrome, or click the globe in Tinglan to open the built-in player.

Press **M** for mini lyrics with the next line, **Q** for the queue and **B** to switch lyric layouts. Use **Ctrl + F** to find or import lyrics. The interface follows Windows by default. Change it in **Settings → General → Interface language**. Translations are in Chinese. Missing lines use local AI by default. Lyrics, timing and translations may be incomplete.

## 数据与许可 · Privacy and licenses

自动匹配会向歌词服务查询歌名、歌手等信息。默认翻译和听写在本机运行。开启自定义在线翻译后，待译歌词会发送给你选择的服务。听澜是独立项目。

Song lookup sends track metadata to lyrics services. Translation and transcription run locally by default. An optional online translator receives the lines it translates. This independent project does not include any songs or lyric collections.

[构建与测试 · Build and test](BUILD.md) · [MIT](LICENSE) · [第三方组件 · Third-party notices](THIRD_PARTY.md)
