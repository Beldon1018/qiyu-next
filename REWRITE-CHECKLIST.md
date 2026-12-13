# Qiyu Next 完整实现清单

状态标记：

- `[x]` 已完成，并经过本地或 CI 验证
- `[~]` 代码已实现，等待平台编译、实机或自动化回归验证
- `[ ]` 尚未开始

<!-- progress:start -->
## 当前进度

- 已完成：55
- 待验证：82
- 未开始：4
- 总项目：141
- 加权进度：68.1%（待验证按 0.5 计）

| 阶段 | 已完成 | 待验证 | 未开始 |
| --- | ---: | ---: | ---: |
| A. 项目基座 | 8 | 1 | 1 |
| B. 核心领域与协议 | 14 | 0 | 0 |
| C. 原生窗口与多屏 | 8 | 15 | 0 |
| D. 视觉系统 | 5 | 10 | 0 |
| E. 壳层与导航 | 4 | 9 | 0 |
| F. 媒体与通知 | 1 | 15 | 0 |
| G. 日常模块与无线设备 | 0 | 14 | 0 |
| H. 数据、安全与隐私 | 2 | 8 | 0 |
| I. 打包、签名与发布 | 3 | 6 | 3 |
| J. 开源、测试与发布门槛 | 10 | 4 | 0 |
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
- [~] A09 建立 Rust、Swift、.NET GitHub Actions CI（尚未在远端首次运行）
- [ ] A10 建立最终 GitHub 仓库、版本标签和发布通道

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
- [~] C04 macOS 精确区域点击穿透适配器（shell smoke 已验证，真实外部鼠标点击待回归）
- [x] C05 macOS 多屏跟随
- [x] C06 macOS 显示器参数变化自动重定位
- [~] C07 Windows `WS_EX_NOACTIVATE` / `WS_EX_TOOLWINDOW`
- [~] C08 Windows 透明窗口和分层合成
- [~] C09 Windows `WM_NCHITTEST` 岛体命中
- [~] C10 Windows 多屏跟随（MonitorFromPoint + 定时检测已接入）
- [~] C11 Windows 每屏 DPI 与物理像素/DIP 转换（PerMonitorV2 + GetDpiForWindow）
- [~] C12 顶部停靠完整渲染
- [x] C13 底部停靠完整渲染（macOS 收起/展开实测）
- [x] C14 左侧竖向收起态、展开布局和命中（macOS 实测）
- [x] C15 右侧竖向收起态、展开布局和命中（macOS 实测）
- [~] C16 岛体拖拽（按下延迟判定、屏幕坐标锚点、拖动冻结和松手保护。macOS 四组各 32 帧一致，中断恢复通过，桌面合成与 Windows 实机待验）
- [~] C17 边缘吸附、重新停靠和自由放置（自由落点按可用空间调整展开方向，macOS 靠边及左右停靠测试通过，Windows 混合 DPI 实机待验）
- [~] C18 全屏应用、Spaces、虚拟桌面行为（macOS 全屏自动隐藏和全空间已接入）
- [~] C19 锁屏、睡眠和唤醒处理（macOS 已接入；Windows SessionSwitch/PowerModeChanged/全屏状态监测已接入，Windows 实机待验证）
- [~] C20 指定屏幕与固定屏幕模式（macOS `QIYU_SCREEN` 调试入口已接入）
- [~] C21 80%–140% 缩放（macOS 0.8/1.0/1.4 smoke 通过，Windows 运行时待验证）
- [~] C22 OLED 防烧屏位移（共享轨迹、macOS shell smoke、Windows 交叉编译通过）
- [~] C23 多屏热插拔和分辨率切换回归矩阵（共享缩放/停靠矩阵已通过，原生运行时待补）

## D. 视觉系统

- [x] D01 四套内置主题色板定义
- [~] D02 运行时主题切换（`QIYU_THEME` 环境切换和双端 Token 接入已通过）
- [~] D03 自定义主题 Token 编辑器（双平台编辑器、共享校验、实时预览和持久化已接入；macOS 结构与截图 smoke 通过，Windows 实机待验证）
- [~] D04 双端统一字体资源和字体回退（Inter 已打包，macOS 注册 smoke 通过，Windows 运行时待验）
- [x] D05 统一 SVG 图标集（24×24 源文件覆盖六个模块及播放、音量、剪贴板等动作；validator 和共享 Path 原语通过）
- [~] D06 毛玻璃、材质、阴影和边框系统（macOS HUD 材质背板、Scene 阴影/rim、Windows DWM backdrop/fallback 已接入；Windows 实机合成待验证）
- [x] D07 左右肩角对称与 0.5px 几何约束（统一圆角矩形，无外翻肩角）
- [x] D08 macOS Scene 渲染器覆盖 rect/text/circle/line
- [~] D09 Windows Scene 渲染器覆盖 rect/text/circle/line
- [~] D10 基础展开/收起动画（两端使用单一圆角轮廓裁切，macOS 帧时间、反向与减少动效测试通过，Windows 实机待验）
- [~] D11 统一 easing、spring、时长和中断规则（共享 token/C ABI、hover intent、反向重定向和 macOS smoke 已通过，Windows 实机待验证）
- [~] D12 减少动态效果与系统无障碍偏好（macOS 系统偏好监听和双平台适配已接入，macOS reduced-motion smoke 通过，Windows 实机待验证）
- [x] D13 1x/1.25x/1.5x/2x 截图回归（macOS 四主题、四停靠、80–140% 与 1x/1.25x/1.5x/2x pixel 矩阵通过）
- [~] D14 静止零重绘和帧时间基线（播放波形与展开动画 0.9 秒基线：≥40 帧、p95 帧间隔≤30ms、p95 渲染≤15ms；静止 0.7 秒零重绘通过，Windows 基线待补）
- [~] D15 吉祥物、表情和待机动作系统（移入系统概览，六表情视觉矩阵和 Windows 交叉编译通过，Windows 实机待验证）

## E. 壳层与导航

- [x] E01 macOS 收起态小岛（横向 248 × 44，侧边 44 × 248，支持时钟、日期、气温、播放和暂停、专注进度环、耳机连接、未读数量及状态过渡）
- [x] E02 macOS 悬浮展开和移出收起
- [x] E03 展开 Deck 页面骨架（六模块按内容调整高度，宽 416、最高 352，侧边最低 272。macOS 顶部停靠实测空闲音乐高 168、1 至 5 条待办高 174 至 350，四向锚点与截图回归通过）
- [x] E04 顶部模块导航骨架（1–4 个模块显示图文，5–6 个模块采用图标及悬停提示，支持排序、概览和设置入口，Rust 几何与 macOS 命中测试通过，双端交互验收见 E05、E06）
- [~] E05 模块切换动画和状态保持（动态高度与切换共用过渡，支持中断和减少动效。macOS 80%、100%、140% 缩放下四向播放、进度条和无障碍区域测试通过，Windows 实机待验证）
- [~] E06 Space、Tab、数字键等键盘操作（点击进入键盘模式，Tab/Shift+Tab、动态 1–6、0 切换系统概览、Space 已接入并通过 macOS smoke，Windows 实机待验证）
- [~] E07 Esc 收起和焦点释放（点击外部、窗口失活、拖拽和 Esc 释放路径已接入并通过 macOS smoke，Windows 实机待验证）
- [~] E08 托盘菜单、显示/隐藏和退出（macOS 状态栏菜单与 Windows 托盘菜单已接入，macOS 菜单结构 smoke 通过，Windows 实机待验证）
- [~] E09 独立设置窗口（外观与布局、模块与服务、通知与提醒三页，支持主题预览，macOS 结构、截图与存储 smoke 通过，Windows 实机待验证）
- [~] E10 首次启动和权限引导（首次欢迎窗口、权限延迟请求策略和完成状态持久化已接入，macOS 结构 smoke 通过，Windows 实机待验证）
- [~] E11 简体中文/英文完整本地化（共享 Scene 文案、原生窗口、托盘、设置和主题编辑器双语已接入，中文视觉矩阵通过，Windows 实机待验证）
- [~] E12 VoiceOver/Narrator 无障碍语义（macOS 可访问子元素与 Windows UI Automation peer 已接入，macOS 结构 smoke 通过，Windows Narrator 待验证）
- [~] E13 关于、更新、诊断和重启入口（双平台 About、语义版本检查、脱敏诊断、复制/保存报告和重启入口已接入，macOS 结构 smoke 通过，Windows 实机待验证）

## F. 媒体与通知

- [x] F01 统一 MediaSession 协议
- [~] F02 Apple Music、Spotify 适配（代码已接入，真实播放器回归待补）
- [~] F03 QQ 音乐、网易云、酷狗、酷我、汽水音乐适配（macOS 汽水音乐已实测读取真实歌曲、封面和进度；其余应用走 MediaRemote/SMTC，实机回归待补）
- [~] F04 播放、暂停、上一首、下一首（macOS 汽水音乐真实播放器已完成播放/暂停切换及上一首/下一首实测；新增本地 transport smoke 可回归播放状态，Windows 实机待验证）
- [~] F05 系统音量、静音和播放器音量
- [~] F06 封面、标题、歌手、时长和进度（macOS 汽水音乐真实歌曲、封面、主播放器时长与分钟级进度已实测；播放中进度采用轮询间插值平滑，Windows 实机待验证）
- [~] F07 拖动进度和跳转
- [~] F08 歌词源、缓存和失败重试
- [~] F09 歌词时间轴与播放位置同步（同步歌词在前奏、间奏保留行高，防止控件跳动）
- [~] F10 媒体错误、失效和播放器退出处理（AX 查询改为串行后台队列，临时空结果保留最近会话并从 MediaRemote 恢复；播放器退出和真实断连回归待补）
- [~] F11 统一通知模型
- [~] F12 macOS Notification Center 读取
- [~] F13 Windows Notification Listener/Toast
- [~] F14 微信、QQ、企业微信消息
- [~] F15 未读保持、点击清除和跳转应用
- [~] F16 通知队列、优先级、隐私预览和勿扰（根据可见内容使用 64 或 84 点高的通知，圆角外点击穿透）

## G. 日常模块与无线设备

- [~] G01 天气与逐小时预报
- [~] G02 本机日历和 CalDAV
- [~] G03 IMAP/Exchange 邮件与验证码（直连 TLS IMAP、验证码提取和双平台原生凭据存储已接入；OAuth/Graph、Exchange 现代认证与真实账户实网回归待补）
- [~] G04 待办与提醒
- [~] G05 番茄专注与休息
- [~] G06 喝水和久坐提醒
- [~] G07 剪贴板和历史置物架
- [~] G08 CPU、GPU、内存、网络和温度
- [~] G09 日期、农历和节气
- [~] G10 模块开关、排序和独立设置
- [~] G11 macOS/Windows 蓝牙设备模型
- [~] G12 AirPods 左耳、右耳、充电盒独立电量
- [~] G13 蓝牙动态部件和连接事件（耳机连接提示 4.5 秒，电量按设备报告显示，待实机验证）
- [~] G14 GATT 电量、USB 接收器和更多设备兼容

## H. 数据、安全与隐私

- [x] H01 SQLite schema 和数据库初始化（已验证版本保护、写入回滚和占用处理）
- [~] H02 设置、待办、日历、置物架和缓存迁移（含主题、专注和日历开关，事件留在系统。macOS 与 .NET 隔离测试通过，待 Windows 原生整包回归）
- [x] H03 缓存大小、过期和清理策略（歌词最多 512 条、16 MiB，30 天刷新、90 天过期）
- [~] H04 备份、导出和导入（版本化 JSON、四类文档校验、16 MiB 上限、事务导入、导入前自动恢复快照、未来版本拒绝和双端设置入口已接入；macOS 集成 smoke、Rust 隐私/回滚测试和 .NET 隔离测试通过，Windows 原生 UI 待实机验证）
- [~] H05 从旧 Qiyu 数据目录的一次性迁移（自动识别 Qiyu/Jarvis 最新 settings.txt，白名单映射停靠、语言、缩放、主题、通知、日历、喝水/久坐和天气城市；事务导入、导入前备份、一次性元数据标记、SQLite v1→v2 升级和敏感数据排除已接入；Rust/macOS/.NET 隔离测试通过，Windows 原生 UI 待实机验证）
- [~] H06 macOS Keychain 和 Windows Credential Manager（邮件密码已接入；备份明确排除凭据，全应用密钥审计待补）
- [~] H07 辅助功能、通知、日历、邮件权限流程（共享 Rust 权限状态/动作协议、请求尝试持久化、启动零弹窗、拒绝后打开系统设置、六类能力权限中心、Onboarding/Settings 入口和 mock smoke 已接入；macOS mock、权限中心截图和结构 smoke 通过；双端真实系统授权/撤销待实机回归）
- [~] H08 网络域名 allowlist 和 TLS 校验（共享 HTTPS/域名/端口/用户信息策略，天气、歌词、更新、媒体封面和仓库链接接入，原生重定向阻断，macOS/Windows TLS 1.2+，IMAP DNS 主机校验与证书/主机名验证已强化；Rust、原生 policy smoke 和 Windows 构建通过，双端真实网络/证书异常待回归）
- [~] H09 诊断包脱敏和日志大小限制（共享 Rust 脱敏与 UTF-8 截断协议、256 KiB 诊断包、64 KiB 报告、16 KiB 日志摘录、Windows 用户路径/邮箱/凭据/媒体内容/Token 脱敏、macOS 与 Windows 256 KiB+256 KiB 日志轮转及 About 保存入口已接入；Rust、macOS smoke、.NET sanitizer 和 Windows 构建通过，Windows 原生诊断包 UI 待实机验证）
- [~] H10 `cargo deny`、依赖审计、SBOM 和更新包校验（cargo-deny advisories/bans/licenses/sources 门禁、rusqlite 0.44 修复 bundled SQLite RUSTSEC、显式 chrono 传递依赖豁免、可复现 CycloneDX 1.5 SBOM、CI 上传及 SHA-256/包大小/直接安装包校验已接入；本地 audit、SBOM 与双端构建通过，远端 CI 首跑和真实更新包下载待后续 I09）

## I. 打包、签名与发布

- [x] I01 macOS Universal App（Rust 双架构静态库和 Swift 双架构 Release 已通过 `lipo` 合并，本地验证 x86_64/arm64、macOS 13.0 最低版本、资源打包和签名完整性）
- [ ] I02 macOS Developer ID 签名
- [ ] I03 macOS notarization 和 stapling
- [x] I04 macOS DMG（UDZO DMG、Applications 链接、镜像校验、ad-hoc 签名和 SHA-256 sidecar 已本地验证）
- [~] I05 Windows x64 主程序（自包含 win-x64 publish 脚本已接入并通过 macOS 交叉发布编译，真实 Windows 启动待验证）
- [~] I06 Windows portable ZIP（自包含运行时、Rust DLL 非空校验、许可证/SBOM、ZIP 和 SHA-256 生成已实现，Windows Runner 首跑待验证）
- [~] I07 Windows MSIX/NSIS 安装器（MSIX manifest、全 trust 打包脚本、PNG assets 和 SHA-256 sidecar 已接入；Windows SDK 实机打包待验证）
- [ ] I08 Windows 代码签名
- [~] I09 自动更新检查、下载、校验和安装（双端 artifact 下载、size/SHA-256 校验、macOS DMG helper 与 Windows ZIP helper 已接入；真实升级回归待验证）
- [~] I10 GitHub Actions 双平台 Release（main 推送上传 DMG/ZIP artifact，`v*` Tag 校验 Cargo 版本后创建/更新 Draft Release 并附加 SHA-256 与 SBOM；远端首跑待验证）
- [x] I11 版本号、Tag 和 Cargo 版本一致性（`check-version.py` 已接入本地检查、CI 和 release tag 校验）
- [~] I12 Release Notes、SHA256 和签名检查清单（自动生成 Release Notes、DMG/ZIP SHA-256 sidecar 和签名限制文档已接入；Developer ID/ Authenticode 与最终发布检查待 I02/I03/I08）

## J. 开源、测试与发布门槛

- [x] J01 README、架构文档、视觉一致性文档
- [x] J02 CONTRIBUTING、CODE_OF_CONDUCT、SECURITY
- [x] J03 Issue/PR 模板（bug、feature、beta feedback 和 PR template 已加入）
- [x] J04 RFC 流程和架构决策记录流程（RFC 模板与 ADR 目录已加入）
- [x] J05 DCO/CLA 决策（采用 DCO，贡献和 PR template 包含 Signed-off-by）
- [x] J06 Roadmap、维护者名单和发布负责人（ROADMAP、MAINTAINERS 和 release checklist 已加入）
- [x] J07 Rust 单元测试、快照测试和 clippy
- [~] J08 Swift/.NET 单元测试与集成测试（macOS shell smoke + Windows 交叉编译已接入）
- [x] J09 截图差分、帧性能、内存和长稳测试（既有视觉回归与 frame baseline，加上 15 秒 RSS 增长 smoke、CI 入口和回归矩阵文档）
- [~] J10 双平台、多屏、DPI、安装器回归矩阵（矩阵、自动化入口和 CI native smoke 已加入；真实多屏/混合 DPI 硬件回归待补）
- [x] J11 权限无循环弹窗、启动失败和崩溃恢复（权限 smoke、launch marker、异常退出日志和恢复 smoke 已加入）
- [~] J12 无障碍、本地化和真实用户验收（Accessibility/localization smoke 和 acceptance 文档已加入；真实用户验收需发布负责人确认）
- [x] J13 Beta 计划、反馈模板和崩溃上报开关（Beta plan、反馈 issue、本地 opt-in 开关和隐私说明已加入）
- [~] J14 新项目公开 v0.1.0 发布门槛（release checklist、版本/tag 检查和 GitHub workflow 已接入；Developer ID/notarization/Windows signing 凭据仍阻塞）
