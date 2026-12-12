# 同游联机 · TongYouLAN

一款用于 Windows 局域网游戏的中文组网工具。基于 EasyTier 2.6.4，支持房间码、P2P 直连、公共中继和虚拟 IP 复制。

[下载 Windows x64 版 v1.0.0](https://github.com/OrbitLoom27/TongYouLAN/raw/refs/heads/main/download/TongYouLAN.exe) · [使用说明与组件来源](help.txt)

## 如何联机

1. 双方在 Windows 10 或 11 上运行 TongYouLAN.exe，选择相同线路。创建虚拟网卡需要管理员权限。
2. 一人点击「创建新房间」，将房间码私发给朋友。其他人粘贴房间码，点击「加入房间」。
3. 等列表出现对方后，再启动游戏。由一人在游戏里开房，其他人搜索或输入游戏房主的虚拟 IP。
4. 关闭窗口即可断开。若直连失败，可使用标准线路尝试中继。

## 使用前请注意

- 需要 .NET Framework 4.8。程序未签名，首次连接会从 EasyTier 仓库或备用源下载 Packet.dll，并校验 SHA-256。使用前请查看[组件与网络说明](help.txt)。
- 只向可信的朋友分享房间码。知道房间码的人可以加入并访问虚拟 IP 上防火墙允许的服务。换人请创建新房间。
- 增强搜房默认关闭，开启后可能加载 WinDivert，并转发其他应用的广播和组播。请遵守游戏规则。
- 公共节点可能停用。已在单机双进程、无虚拟网卡模式下测试 TCP 和 UDP 直连及中继数据往返。尚未完成异地双机游戏验证。

## 从源码构建

在 Windows x64 上使用 PowerShell 执行 `./build.ps1`。脚本下载并校验 EasyTier 官方压缩包，再使用 .NET Framework 的 C# 编译器生成 `build/TongYouLAN.exe`。如果下载失败，可将[官方压缩包](https://github.com/EasyTier/EasyTier/releases/download/v2.6.4/easytier-windows-x86_64-v2.6.4.zip)保存为 `build/easytier.zip` 后重试。

[EasyTier 源码](https://github.com/EasyTier/EasyTier/tree/v2.6.4)及[第三方许可证](licenses/)适用各自的条款。

## v1.0.0 下载文件校验

SHA-256  `F0DF870EC64AD39B456438FA1473E6362D9213B3D8B2E277D00EDBE89BBAB94C`
