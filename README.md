# XSlayer

XSlayer 是一款 Windows 本地音乐与视频播放器。封面、唱盘和双声道电平轨迹可以随时切换。媒体库支持搜索和收藏，右侧面板集中显示输出规格、声道峰值、均衡器和本地同步歌词。

[下载 Windows x64 安装包](https://github.com/Jeremy-Jia/XSlayer/releases/latest)

![XSlayer Windows 播放界面](docs/player.png)

## 播放

拖入文件或文件夹，或点击「打开文件」。双击媒体库中的项目即可播放，点击心形加入收藏。搜索支持曲名、文件名、艺人和专辑名。在「收藏」中开始播放，后续切歌会使用收藏列表。底栏支持顺序、列表循环、单曲循环和随机播放。曲库、收藏、视图、倍速和均衡设置会在下次启动时恢复。

- **封面与歌词**　优先显示内嵌封面。音轨旁的同名 `.lrc` 文件会自动载入，也可以手动为当前媒体载入歌词。当前行和下一行随播放进度及跳转更新。
- **均衡器**　五个频段覆盖 80 Hz、250 Hz、1 kHz、4 kHz 和 12 kHz，可分别调节 ±12 dB。支持直通、低频增强、人声突出和明亮预设。均衡器默认直通。
- **播放工具**　支持 0.5× 至 2× 倍速。睡眠定时可选 15、30、60 或 90 分钟，到时暂停当前媒体。

| 用途 | 支持 |
| --- | --- |
| 日常音乐 | MP3、AAC / M4A、ALAC、FLAC、Ogg Vorbis、Opus、WMA |
| 无损和母带文件 | WAV / BWF、AIFF、CAF、WavPack、APE、高采样率 PCM / DXD、32-bit Float WAV |
| DSD | DSF、DFF，解码为 PCM 后通过 WASAPI 播放 |
| 视频 | MP4、MKV、MOV、WebM、AVI、MPEG-TS 等，支持 H.264、HEVC、VP9、AV1 等编码 |
| 音轨与字幕 | 选择内封音轨和字幕，或加载本地 SRT、ASS、SSA、VTT 等字幕 |

封装和内部编码共同决定文件的兼容性。播放引擎会根据显卡和驱动选择硬件或软件解码。受 DRM 保护的媒体需要对应服务的播放器。

## Hi-Fi 输出

点击「音频输出」的齿轮，选择设备、WASAPI 共享或独占模式、采样率和采样格式。默认使用 Windows 默认设备并自动协商。采样率可选 44.1、48、88.2、96、176.4、192、352.8、384 kHz。采样格式可选自动、16-bit PCM、24-bit PCM（32 位容器）、32-bit PCM 和 32-bit Float。

歌名下方显示可读取的音源信息，包括编码、源位深、采样率和压缩码率。右侧显示播放引擎实际写入 WASAPI 的格式。24-bit 选项对信号进行 24 位量化，以 32 位容器传输。软件音量、重采样和系统混音也可能参与处理。设备接受的接口格式与 DAC 芯片的模拟性能是不同的指标。

## 操作

| 操作 | 快捷键 |
| --- | --- |
| 打开文件 | Ctrl + O |
| 搜索媒体库 | Ctrl + F |
| 播放或暂停 | 空格 |
| 前进或后退 5 秒 | 左右方向键 |
| 全屏或还原 | F11 |
| 退出全屏 | Esc |
| 播放或移除选中的队列项目 | Enter / Delete |

全屏时将鼠标移至底部可以唤出播放控制。点击封面右上角的视图按钮可切换至唱盘或电平轨迹。声道峰值的单位为 dBFS。

## Windows 安装与构建

安装程序包含 .NET 运行时与播放引擎，在当前用户下创建开始菜单入口和卸载项。设置位于 `%LOCALAPPDATA%\XSlayer\settings.json`。

构建使用 Windows x64、.NET SDK 10.0.403、7-Zip 和 NSIS 3。脚本会从指定的上游版本获取播放引擎，校验 SHA-256 并使用 NuGet 锁文件还原依赖。

```powershell
.\scripts\build.ps1 -Makensis "C:\Program Files (x86)\NSIS\makensis.exe"
```

输出为 `artifacts\XSlayer-Setup-1.1.0-x64.exe`。首次构建需要联网。依赖来源和许可证见 [第三方组件说明](licenses/THIRD-PARTY.txt)。[默认封面](XSlayer/Assets/Resonance.png) 使用内置 ImageGen 生成，[提示词](docs/artwork-prompt.txt) 随源码提供。
