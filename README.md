# XSlayer

XSlayer 是 Windows 本地音乐与视频播放器。界面沿用 ORBIT 的炭黑、灰绿与荧光绿配色。唱盘上的左右声道表和双通道电平轨迹直接读取当前音轨的信号。

[下载 Windows x64 安装包](https://github.com/Jeremy-Jia/XSlayer/releases/latest)

![XSlayer Windows 播放界面](docs/player.png)

## 播放

拖入文件或文件夹，或点击「打开文件」。队列右上角的加号可以继续添加文件。双击队列项目即可播放。XSlayer 会保存队列和输出偏好，重新启动后由你开始播放。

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
| 播放或暂停 | 空格 |
| 前进或后退 5 秒 | 左右方向键 |
| 全屏或还原 | F11 |
| 退出全屏 | Esc |
| 播放或移除选中的队列项目 | Enter / Delete |

全屏时将鼠标移至底部可以唤出播放控制。点击「切换至电平轨迹」可查看最近一段时间的左右声道峰值，单位为 dBFS。

## Windows 安装与构建

安装程序包含 .NET 运行时与播放引擎，在当前用户下创建开始菜单入口和卸载项。设置位于 `%LOCALAPPDATA%\XSlayer\settings.json`。

构建使用 Windows x64、.NET SDK 10.0.403、7-Zip 和 NSIS 3。脚本会从指定的上游版本获取播放引擎，校验 SHA-256 并使用 NuGet 锁文件还原依赖。

```powershell
.\scripts\build.ps1 -Makensis "C:\Program Files (x86)\NSIS\makensis.exe"
```

输出为 `artifacts\XSlayer-Setup-1.0.0-x64.exe`。首次构建需要联网。依赖来源和许可证见 [第三方组件说明](licenses/THIRD-PARTY.txt)。
