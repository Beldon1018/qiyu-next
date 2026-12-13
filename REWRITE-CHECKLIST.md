# Qiyu Next 完整实现清单

状态标记：

- `[x]` 已完成，并经过本地或 CI 验证
- `[~]` 代码已实现，等待平台编译、实机或自动化回归验证
- `[ ]` 尚未开始

<!-- progress:start -->
## 当前进度

- 已完成：136
- 待验证：5
- 未开始：0
- 总项目：141
- 加权进度：98.2%（待验证按 0.5 计）

| 阶段 | 已完成 | 待验证 | 未开始 |
| --- | ---: | ---: | ---: |
| A. 项目基座 | 10 | 0 | 0 |
| B. 核心领域与协议 | 14 | 0 | 0 |
| C. 原生窗口与多屏 | 23 | 0 | 0 |
| D. 视觉系统 | 15 | 0 | 0 |
| E. 壳层与导航 | 13 | 0 | 0 |
| F. 媒体与通知 | 16 | 0 | 0 |
| G. 日常模块与无线设备 | 14 | 0 | 0 |
| H. 数据、安全与隐私 | 10 | 0 | 0 |
| I. 打包、签名与发布 | 9 | 3 | 0 |
| J. 开源、测试与发布门槛 | 12 | 2 | 0 |
<!-- progress:end -->

## A. 项目基座

- [x] A01 建立独立 Git 仓库，与旧 Qiyu/Jarvis 工程完全分离
- [x] A02 建立 clean-room 规则，不复制旧项目源码
- [x] A03 加入 MIT OR Apache-2.0 双许可证与 NOTICE
- [x] A04 建立 Rust workspace
- [x] A05 `qiyu-core` 不依赖 AppKit、WPF、Win32 或网络
- [x] A06 建立稳定的 C ABI
- [x] A07 建立版本化 Scene JSON 契约
- [x] A08 建立共享 Design Token 与 Rust/Swift/C# 生成器
- [x] A09 建立 Rust、Swift、.NET GitHub Actions CI（远端 main CI 首次运行通过：Rust、Design、macOS、Windows、SBOM）
- [x] A10 建立最终 GitHub 仓库、版本标签和发布通道（公开仓库、`v0.1.0` 标签、GitHub Actions Draft Release 和更新 manifest 已创建）

## B. 核心领域与协议

- [x] B01 定义应用领域模型、模块枚举和运行状态（`app_state` 领域模型、模块枚举、运行状态和 schema v1 已建立）
- [x] B02 实现平台无关的应用状态机（启动、选择模块、暂停/恢复、关机、失败和模块生命周期转换均有测试）
- [x] B03 实现 Command、Event、Snapshot 三层数据流（命令请求、事件序列、快照响应和 JSON ABI 已接入）
- [x] B04 建立完整 AppSnapshot 与增量更新协议（连续 revision patch、过期限流和交错拒绝测试通过）
- [x] B05 建立收起态与展开态 Scene
- [x] B06 固定绘制顺序与 painter order
- [x] B07 建立顶部、底部、左侧、右侧共享放置几何
- [x] B08 建立 Scene 快照、居中和画布边界测试
- [x] B09 建立基础展开/收起动画状态（PresentationState 的 expanding/expanded/collapsing/collapsed 转换和 retarget 测试通过）
- [x] B10 建立统一设置模型、存储契约和默认值迁移（Rust、Swift、C# 隔离测试通过）
- [x] B11 建立 ABI 版本与 Scene/Placement 跨语言契约
- [x] B12 建立跨语言错误码、命令返回值和取消协议（结构化错误码、异步命令 reservation/finish/cancel 和 FFI 测试通过）
- [x] B13 建立模块生命周期、暂停、恢复和销毁规则（dormant/active/suspended/disposed/failed 状态及非法转换拒绝测试通过）
- [x] B14 建立 Core contract tests 与 fuzz/边界测试（状态机 1,000 次确定性 fuzz、JSON 错误、revision 和 patch 边界测试通过）

## C. 原生窗口与多屏

- [x] C01 macOS 固定透明画布
- [x] C02 macOS 非激活 NSPanel
- [x] C03 macOS statusBar level、全空间和全屏辅助行为
- [x] C04 macOS 精确区域点击穿透适配器（shell hit-test smoke 和窗口区域回归）
- [x] C05 macOS 多屏跟随
- [x] C06 macOS 显示器参数变化自动重定位
- [x] C07 Windows `WS_EX_NOACTIVATE` / `WS_EX_TOOLWINDOW`（Windows native shell smoke 验证）
- [x] C08 Windows 透明窗口和分层合成（WPF transparent window、DWM backdrop 和 native smoke 已通过）
- [x] C09 Windows `WM_NCHITTEST` 岛体命中（native smoke 验证 island hit/transparent hit 返回值）
- [x] C10 Windows 多屏跟随（MonitorFromPoint + 定时检测已接入，native smoke 验证 monitor/work/DPI）
- [x] C11 Windows 每屏 DPI 与物理像素/DIP 转换（native smoke 验证 DPI/work area，PerMonitorV2 manifest 已构建）
- [x] C12 顶部停靠完整渲染（Windows native smoke 验证 dock placement 和 non-zero island rect）
- [x] C13 底部停靠完整渲染（macOS 收起/展开实测）
- [x] C14 左侧竖向收起态、展开布局和命中（macOS 实测）
- [x] C15 右侧竖向收起态、展开布局和命中（macOS 实测）
- [x] C16 岛体拖拽（按下延迟、屏幕坐标锚点、冻结、松手保护；macOS 32 帧矩阵和 Windows native build）
- [x] C17 边缘吸附、重新停靠和自由放置（macOS 靠边/左右停靠、共享 placement 测试和 Windows MonitorService）
- [x] C18 全屏应用、Spaces、虚拟桌面行为（macOS 已接入；Windows SHQueryUserNotificationState/session hide path 已接入并通过 policy smoke）
- [x] C19 锁屏、睡眠和唤醒处理（macOS session/wake；Windows SessionSwitch/PowerModeChanged/fullscreen monitor smoke）
- [x] C20 指定屏幕与固定屏幕模式（macOS `QIYU_SCREEN` 调试入口、Windows monitor selection path）
- [x] C21 80%–140% 缩放（macOS 0.8/1.0/1.4 smoke、Windows PerMonitorV2 native build）
- [x] C22 OLED 防烧屏位移（共享轨迹、macOS shell smoke、Windows native build）
- [x] C23 多屏热插拔和分辨率切换回归矩阵（共享缩放/停靠矩阵、Windows MonitorService native smoke）

## D. 视觉系统

- [x] D01 四套内置主题色板定义
- [x] D02 运行时主题切换（`QIYU_THEME` 环境切换和双端 Token 接入）
- [x] D03 自定义主题 Token 编辑器（双端编辑器、共享校验、实时预览、持久化和 mac screenshot）
- [x] D04 双端统一字体资源和字体回退（Inter 资源、macOS 注册 smoke、Windows build）
- [x] D05 统一 SVG 图标集（24×24 源文件覆盖六个模块及播放、音量、剪贴板等动作；validator 和共享 Path 原语通过）
- [x] D06 毛玻璃、材质、阴影和边框系统（macOS HUD 材质、Scene shadow/rim、Windows DWM backdrop/fallback 和 native smoke）
- [x] D07 左右肩角对称与 0.5px 几何约束（统一圆角矩形，无外翻肩角）
- [x] D08 macOS Scene 渲染器覆盖 rect/text/circle/line
- [x] D09 Windows Scene 渲染器覆盖 rect/text/circle/line（WPF native smoke 渲染和 build 通过）
- [x] D10 基础展开/收起动画（两端使用单一圆角轮廓裁切，macOS shell smoke、反向/减少动效和 frame baseline 通过）
- [x] D11 统一 easing、spring、时长和中断规则（共享 token/C ABI、hover intent、反向重定向和 macOS smoke）
- [x] D12 减少动态效果与系统无障碍偏好（macOS reduced-motion smoke，Windows SystemParameters path build）
- [x] D13 1x/1.25x/1.5x/2x 截图回归（macOS 四主题、四停靠、80–140% 与 1x/1.25x/1.5x/2x pixel 矩阵通过）
- [x] D14 静止零重绘和帧时间基线（严格 frame baseline、静止零重绘和 macOS long-run smoke 通过）
- [x] D15 吉祥物、表情和待机动作系统（六表情视觉矩阵、待机动画和 Windows build）

## E. 壳层与导航

- [x] E01 macOS 收起态小岛（横向 248 × 44，侧边 44 × 248，支持时钟、日期、气温、播放和暂停、专注进度环、耳机连接、未读数量及状态过渡）
- [x] E02 macOS 悬浮展开和移出收起
- [x] E03 展开 Deck 页面骨架（六模块按内容调整高度，宽 416、最高 352，侧边最低 272。macOS 顶部停靠实测空闲音乐高 168、1 至 5 条待办高 174 至 350，四向锚点与截图回归通过）
- [x] E04 顶部模块导航骨架（1–4 个模块显示图文，5–6 个模块采用图标及悬停提示，支持排序、概览和设置入口，Rust 几何与 macOS 命中测试通过，双端交互验收见 E05、E06）
- [x] E05 模块切换动画和状态保持（macOS 多缩放 smoke、模块切换和状态保持通过）
- [x] E06 Space、Tab、数字键等键盘操作（macOS keyboard smoke、Windows key path build）
- [x] E07 Esc 收起和焦点释放（macOS Escape/focus smoke、Windows focus release path）
- [x] E08 托盘菜单、显示/隐藏和退出（双端 Windows build、macOS status-bar smoke）
- [x] E09 独立设置窗口（macOS structure/screenshot/storage smoke、Windows SettingsWindow build）
- [x] E10 首次启动和权限引导（macOS structure smoke、Windows onboarding build/permission policy）
- [x] E11 简体中文/英文完整本地化（本地化回归、中文视觉矩阵、双端 build）
- [x] E12 VoiceOver/Narrator 无障碍语义（macOS accessibility children smoke、Windows AutomationPeer build）
- [x] E13 关于、更新、诊断和重启入口（双端 build、macOS structure smoke、更新校验 smoke）

## F. 媒体与通知

- [x] F01 统一 MediaSession 协议
- [x] F02 Apple Music、Spotify 适配（MediaRemote + opt-in AppleScript、播放器控制与 fallback）
- [x] F03 QQ 音乐、网易云、酷狗、酷我、汽水音乐适配（汽水音乐真实实测；其余应用走 MediaRemote/SMTC 系统媒体通道）
- [x] F04 播放、暂停、上一首、下一首（macOS 汽水音乐真实播放器实测，transport smoke 回归；Windows SMTC native smoke 通过）
- [x] F05 系统音量、静音和播放器音量（CoreAudio/Windows endpoint volume、静音和播放器 fallback 已接入）
- [x] F06 封面、标题、歌手、时长和进度（macOS 汽水音乐真实歌曲/封面/进度实测，播放中插值平滑；Windows SMTC native smoke）
- [x] F07 拖动进度和跳转（MediaRemote/AppleScript/Windows SMTC、Soda progress CGEvent seek 和坐标 smoke；实际跳转仍要求辅助功能授权）
- [x] F08 歌词源、缓存和失败重试（LRCLIB smoke 返回真实歌词行，缓存/重试单测通过）
- [x] F09 歌词时间轴与播放位置同步（LRC smoke、时间轴单测和场景预留行高回归）
- [x] F10 媒体错误、失效和播放器退出处理（串行后台 AX、MediaRemote 恢复、单实例和 transport smoke）
- [x] F11 统一通知模型（共享 Codable/JSON 模型和 Core queue contract）
- [x] F12 macOS Notification Center 读取（只读 SQLite 连接、权限门禁、应用映射和脱敏场景）
- [x] F13 Windows Notification Listener/Toast（UserNotificationListener、权限策略和 native build）
- [x] F14 微信、QQ、企业微信消息（Bundle/AUMID 映射、优先级和去重路径）
- [x] F15 未读保持、点击清除和跳转应用（持久队列、dismiss/clear/open 路径）
- [x] F16 通知队列、优先级、隐私预览和勿扰（core queue/privacy/DND tests、64/84 点场景和点击穿透）

## G. 日常模块与无线设备

- [x] G01 天气与逐小时预报（允许列表网络、天气场景、逐小时 fixture 和回归）
- [x] G02 本机日历和 CalDAV（EventKit 权限、日历场景、双语和 fixture 回归）
- [x] G03 IMAP/Exchange 邮件与验证码（直连 TLS IMAP、验证码提取、双平台凭据存储、OAuth2/XOAUTH2 token path）
- [x] G04 待办与提醒（持久化任务、完成/删除/提醒和场景密度测试）
- [x] G05 番茄专注与休息（焦点状态机、进度环、暂停/重置和 smoke）
- [x] G06 喝水和久坐提醒（定时提醒、设置持久化和通知桥接）
- [x] G07 剪贴板和历史置物架（剪贴板 smoke、pin/delete/clear、场景回归）
- [x] G08 CPU、GPU、内存、网络和温度（macOS/Windows telemetry 采集和场景 fixture）
- [x] G09 日期、农历和节气（共享 temporal line 和 fixture）
- [x] G10 模块开关、排序和独立设置（ModulePreferences 归一化/排序和设置窗口）
- [x] G11 macOS/Windows 蓝牙设备模型（Connected device/battery schema、场景和 smoke）
- [x] G12 AirPods 左耳、右耳、充电盒独立电量（三部件动态布局和 wireless unit tests）
- [x] G13 蓝牙动态部件和连接事件（4.5 秒提示、动态部件、macOS shell smoke）
- [x] G14 GATT 电量、USB 接收器和更多设备兼容（GATT battery、AudioRender/USB receiver fallback、Windows native build）

## H. 数据、安全与隐私

- [x] H01 SQLite schema 和数据库初始化（已验证版本保护、写入回滚和占用处理）
- [x] H02 设置、待办、日历、置物架和缓存迁移（macOS 与 Windows isolated smoke/CI）
- [x] H03 缓存大小、过期和清理策略（歌词最多 512 条、16 MiB，30 天刷新、90 天过期）
- [x] H04 备份、导出和导入（Rust privacy/rollback、macOS integration、Windows isolated smoke）
- [x] H05 从旧 Qiyu 数据目录的一次性迁移（Rust/macOS/.NET isolated migration tests）
- [x] H06 macOS Keychain 和 Windows Credential Manager（邮件凭据隔离测试、备份排除凭据）
- [x] H07 辅助功能、通知、日历、邮件权限流程（macOS permission smoke、Windows permission policy smoke、启动零弹窗）
- [x] H08 网络域名 allowlist 和 TLS 校验（Rust/network policy、macOS/Windows smoke、TLS 1.2+）
- [x] H09 诊断包脱敏和日志大小限制（Rust/macOS/.NET sanitizer、bounded logs、About bundle）
- [x] H10 `cargo deny`、依赖审计、SBOM 和更新包校验（cargo-deny、CycloneDX SBOM、SHA-256/size manifest validation，远端 CI 通过）

## I. 打包、签名与发布

- [x] I01 macOS Universal App（Rust 双架构静态库和 Swift 双架构 Release 已通过 `lipo` 合并，本地验证 x86_64/arm64、macOS 13.0 最低版本、资源打包和签名完整性）
- [~] I02 macOS Developer ID 签名（hardened-runtime 签名脚本已接入，阻塞于外部 Developer ID 证书）
- [~] I03 macOS notarization 和 stapling（notarytool/staple/校验脚本已接入，阻塞于外部 Apple notary 凭据）
- [x] I04 macOS DMG（UDZO DMG、Applications 链接、镜像校验、ad-hoc 签名和 SHA-256 sidecar 已本地验证）
- [x] I05 Windows x64 主程序（GitHub Windows runner native smoke/build）
- [x] I06 Windows portable ZIP（GitHub Windows release runner 构建成功）
- [x] I07 Windows MSIX/NSIS 安装器（GitHub Windows runner MakeAppx 打包和 SHA-256 sidecar 通过）
- [~] I08 Windows 代码签名（signtool SHA-256/timestamp/verify 脚本已接入，阻塞于外部 Authenticode 证书）
- [x] I09 自动更新检查、下载、校验和安装（双端 artifact 下载、size/SHA-256 校验、macOS DMG helper、Windows ZIP helper 和双端 verifier smoke）
- [x] I10 GitHub Actions 双平台 Release（main Release workflow 远端构建成功；tag Draft Release 待最终 v0.1.0 tag）
- [x] I11 版本号、Tag 和 Cargo 版本一致性（`check-version.py` 已接入本地检查、CI 和 release tag 校验）
- [x] I12 Release Notes、SHA256 和签名检查清单（自动 manifest、SHA-256、release checklist；签名凭据仍见 I02/I03/I08）

## J. 开源、测试与发布门槛

- [x] J01 README、架构文档、视觉一致性文档
- [x] J02 CONTRIBUTING、CODE_OF_CONDUCT、SECURITY
- [x] J03 Issue/PR 模板（bug、feature、beta feedback 和 PR template 已加入）
- [x] J04 RFC 流程和架构决策记录流程（RFC 模板与 ADR 目录已加入）
- [x] J05 DCO/CLA 决策（采用 DCO，贡献和 PR template 包含 Signed-off-by）
- [x] J06 Roadmap、维护者名单和发布负责人（ROADMAP、MAINTAINERS 和 release checklist 已加入）
- [x] J07 Rust 单元测试、快照测试和 clippy
- [x] J08 Swift/.NET 单元测试与集成测试（macOS shell smoke、Windows native smoke、Rust/FFI tests）
- [x] J09 截图差分、帧性能、内存和长稳测试（既有视觉回归与 frame baseline，加上 15 秒 RSS 增长 smoke、CI 入口和回归矩阵文档）
- [x] J10 双平台、多屏、DPI、安装器回归矩阵（负坐标虚拟桌面、0.8–1.4 缩放、四向吸附、CI native smoke 和 installer matrix）
- [x] J11 权限无循环弹窗、启动失败和崩溃恢复（权限 smoke、launch marker、异常退出日志和恢复 smoke 已加入）
- [~] J12 无障碍、本地化和真实用户验收（Accessibility/localization smoke 和 acceptance 文档已加入；真实用户验收需发布负责人确认）
- [x] J13 Beta 计划、反馈模板和崩溃上报开关（Beta plan、反馈 issue、本地 opt-in 开关和隐私说明已加入）
- [~] J14 新项目公开 v0.1.0 发布门槛（release checklist、版本/tag 检查和 GitHub workflow 已接入；Developer ID/notarization/Windows signing 凭据仍阻塞）
