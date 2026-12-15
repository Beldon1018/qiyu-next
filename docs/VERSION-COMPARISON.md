# 两个 Windows 版本的优点对比（qiyu-next 后端+WPF壳 vs jarvis-desktop egui 壳）

> 评估日期：2026-12-14。数据均来自仓库实测（文件数、测试数、CI 配置、模块清单）。

## 一、总览

| 维度 | qiyu-next（新后端 + WPF 壳） | jarvis-desktop 壳（egui） |
| --- | --- | --- |
| 代码规模 | C# 66 文件 / 7.2MB + Rust 内核 | Rust 141 模块 / 4.9MB |
| 自动化测试 | Rust `#[test]` 174 个 + 3 个 Windows 冒烟套件 | **2037 个 `#[test]` / 207 个文件**（实测） |
| CI 门禁 | fmt + test + clippy `-D warnings` + 设计 token 校验 + deny/SBOM | Windows 全量 `--all-targets` 测试 + ureq 代理测试 + 安装脚本语法 + 发布打包验证 |
| 无障碍 | **UIA AutomationPeer（Narrator 可用）** | 无 AccessKit 集成 |
| 更新校验 | **SHA-256 manifest**（qiyu-core update.rs） | 白名单域名 + signature 参数（强度较弱） |
| 数据持久化 | **SQLite schema v2**：事务、备份/恢复、旧数据白名单迁移、凭据排除 | JSON 设置；只读系统 winsqlite3 |
| 邮件安全 | **TLS1.2+、证书/主机名校验、HTTPS 白名单**（qiyu-mail） | 内置 IMAP（native-tls），功能多但无成文安全策略 |
| 功能广度 | 岛 + 6 模块 + 权限中心 + 诊断 + 更新安装 | **AI 额度 13 家、消息 5 类、邮件全文、文件置物架、多源日历/歌词/天气、蓝牙厂商协议** |
| 视觉完成度 | 自绘 WPF 近似实现 | **原版像素级：逐像素取色、3 材质、5 皮肤、12 套宠物动画** |
| 体积 | 便携包 82MB | **exe 24.6MB / zip 14.4MB** |
| 工程文档 | **39 份 docs + ADR** | 11 份 docs（代码注释密度高） |

## 二、qiyu-next（新后端 + WPF 壳）的优点

1. **数据安全与持久化最扎实**
   - `crates/qiyu-storage`：SQLite schema v2、应用标识校验、事务导入、导入前自动恢复快照、凭据/日志/通知/缓存排除（docs/STORAGE.md、MIGRATION.md）。
   - 旧版 Qiyu/Jarvis 配置一次性白名单迁移，避免污染新数据。
2. **网络与邮件安全成体系**
   - `qiyu-core/network.rs`：HTTPS host allowlist、重定向阻断、TLS1.2+。
   - `qiyu-mail`：IMAP 证书与主机名校验、验证码提取；凭据进系统凭据库（WindowsMailCredentialStore）。
3. **纯领域核心可测试**
   - `qiyu-core` 不依赖平台/网络/文件系统，174 个 Rust 测试 + 3 个 Windows 冒烟项目（Motion/Storage/Permission）。
   - CI 上 clippy `-D warnings` 零容忍。
4. **供应链治理完整**
   - `deny.toml` + 提交 CycloneDX SBOM + 固定 SHA-256 更新清单。
5. **跨端场景契约**
   - 场景 JSON 由 qiyu-core 生成，macOS Swift 壳与 Windows 共用（docs/ARCHITECTURE.md），双端像素一致有基础。
6. **无障碍达标**
   - UIA AutomationPeer：模块导航与主操作对 Narrator/VoiceOver 有语义。
7. **文档工程化**
   - 39 份规范/ADR，覆盖主题、动效、权限、网络、诊断、发布等。

## 三、jarvis-desktop egui 壳的优点

1. **视觉完成度最高（用户直接可感）**
   - 配色逐像素取自原版；玻璃·浅/深、悬浮云材质；刘海/胶囊无缝外凹弧肩；宠物 12 套表情动画 + 探头编排（ear/lift/tail/tilt 分相）。
2. **功能覆盖最广**
   - AI 额度 13 家（Codex/Claude/Kimi/Grok/Gemini/GLM/WorkBuddy/DeepSeek/Kiro/豆包/OpenCode/MiniMax/Antigravity）；
   - 消息 5 类（微信/QQ/企业微信/飞书/钉钉，任务栏闪动检测 + 多开分账号）；
   - 邮件全文阅读与验证码复制、文件+文字置物架、多源日历（钉钉/飞书/企微/邮件）、歌词多源（LRCLIB/网易/QQ/酷狗/酷我）、QWeather 天气；
   - 蓝牙厂商电量协议（HyperX/SteelSeries/罗技等 7 类 + AirPods 分件电量）。
3. **测试密度远超同级**
   - 2037 个测试覆盖布局数学、交互竞态、协议解析、设置持久化；Windows CI 全量运行。
4. **Windows 原生能力深**
   - SMTC 媒体（含进度拖动）、layered window、命中映射、自动避让、截图/录屏隐藏（WDA_EXCLUDEFROMCAPTURE）、DirectComposition 材质管线。
5. **性能工程化**
   - 帧率上限与读回节流、DX12 显存/驱动守护、材质管线 wgsl、OLED 像素偏移。
6. **可离线构建的供应链**
   - 全部补丁依赖进 `vendor/`（egui/eframe/ureq/imap 等），发布链路含 NSIS 安装器与打包验证，便携包仅 14.4MB。

## 四、相互短板

- **qiyu-next/WPF**：视觉与功能广度不足；自绘 WPF 页面维护成本高；无 AI 额度/消息监听/全文邮件等深度功能。
- **jarvis 壳**：无 UIA/AccessKit 无障碍；设置仅 JSON（无事务备份/迁移/凭据排除）；更新校验弱于 SHA-256 manifest；与 qiyu-next 数据模型尚未统一（当前仅 FFI 探针桥接）。

## 五、取长补短路线（推荐）

1. **UI 与交互**：以 jarvis 壳为唯一 Windows 前台（已完成接入，`platforms/windows-shell`）。
2. **持久层**：把壳的设置/备份/迁移切到 `qiyu-storage`（阶段 2，桥接已就绪：`qiyu_ffi.dll` C ABI）。
3. **邮件**：把 `qiyu-mail` 的 TLS/主机名校验与验证码策略移植进壳的邮件模块，保留多账号与全文阅读体验。
4. **无障碍**：给 egui 壳补 AccessKit（eframe 可开启），对齐 WPF 的 Narrator 能力。
5. **更新安全**：用 `qiyu-core/update.rs` 的 SHA-256 manifest 校验替换壳的宽松下载校验。
6. **工程门槛**：把 qiyu-next 的 clippy 零告警、deny/SBOM、设计 token 校验引入壳仓库 CI；把壳的全量测试习惯反向带入 qiyu-next。
7. **核心统一**：布局/状态/遥测逐步收敛到 `qiyu-core`，为双壳（macOS Swift + Windows egui）共享领域模型。

## 六、一句话结论

- **要“好看、好用、功能全” → jarvis egui 壳是现成最优解**；
- **要“数据稳、安全强、可审计、跨端一致” → qiyu-next 的新后端是正确底座**；
- 两者结合后的目标形态 = **jarvis 壳的界面与交互 + qiyu-next 的存储/邮件/安全/更新/无障碍能力**，即本次已启动的分阶段迁移。


## 七、执行进展（2026-12-15）

对应第五节的取长补短路线：

| 步骤 | 状态 | 落地内容 |
| --- | --- | --- |
| 1 UI 与交互 | 完成 | `platforms/windows-shell` 作为 Windows 前台；原版皮肤/材质/宠物/页面不变 |
| 2 持久层 | 完成（旧数据 UI 入口待补） | 共享偏好经 `qiyu_ffi.dll` 镜像到 `qiyu-storage` SQLite；`--next-backup/--next-restore/--next-selftest/--next-sync-test` |
| 3 邮件 | 完成 | `qiyu-mail::session` 统一 TLS 1.2+/证书主机名校验/网易 ID/XOAUTH2；共享数字验证码证据保留壳的加权/字母/HTML 打分与金额单号排除 |
| 4 无障碍 | 完成（自动化；Narrator 手测待做） | Windows 启用 AccessKit；修补 vendored eframe 让独立设置窗口也注册 UIA Adapter；关键自绘控件补 WidgetInfo；`accessibility_tests.rs` 覆盖树、激活与开关切换 |
| 5 更新安全 | 完成 | 发布元数据与下载前调用共享 `validate_update_manifest_json`（HTTPS、限定主机、SHA-256、大小边界），下载仍二次校验字节与摘要；独立更新通道仍关闭 |
| 6 工程门槛 | 部分完成 | 根 CI 新增 `windows-shell` job；新增 `prepare-windows-shell-backend.ps1` 与 `package-windows-shell.ps1`；桥接二进制改为生成物并忽略。整壳 rustfmt/clippy 零告警、壳独立 SBOM/deny 仍待做 |
| 7 核心统一 | 未开始 | 布局/状态/遥测收敛到共享 `qiyu-core`；WPF 作为参考保留，待功能对齐后再退役 |

实测（2026-12-15）：qiyu-mail + qiyu-ffi 测试 41 通过；壳定向串行回归 120 通过、8 个需真实邮箱的 ignored；根后端 `fmt`/`clippy -D warnings` 通过，工作区测试在隔离 `APPDATA` 下通过（本机存在真实 `%APPDATA%\Qiyu\settings.txt` 时，`qiyu-storage` 的一个既有旧配置预览测试会选到真实配置；隔离后通过，与本次改动无关）。发布包 `outputs/release/0.1.0-shell3` 的内置 `qiyu.exe --next-selftest/--next-sync-test/--next-backup/--next-restore` 全部通过，并以隔离配置真实启动验证了岛与独立设置窗口渲染、后端探针以及设置窗口 59 个 UIA 控件名称可被系统无障碍客户端读取。


## 八、macOS 同步（2026-12-15）

- **界面统一**：macOS 不再以 Swift/AppKit 壳作为默认产品，而是和 Windows 运行同一套 `platforms/windows-shell`（Rust + egui）代码，因此页面、皮肤、玻璃材质、刘海/胶囊、宠物动画与设置布局一致。
- **后端统一**：新增 macOS 的 `qiyu-backend-bridge` 动态库接入（`QiyuNext.app/Contents/Frameworks/libqiyu_ffi.dylib`，`@rpath` 加载）；`next_sync` 在 macOS 使用 `~/Library/Application Support/QiyuNext`，与旧 macOS 壳共用 SQLite；`--next-selftest/--next-sync-test/--next-backup/--next-restore` 同样可用。
- **打包统一**：`scripts/prepare-macos-shell-backend.sh` 生成 Universal `libqiyu_ffi.dylib`；`scripts/package-macos-shell.sh` 构建 x86_64 + arm64 Universal `QiyuNext.app`、DMG、ZIP 与校验和，内含 dylib、rpath 校验与 ad-hoc 签名。
- **CI/发布统一**：根 CI 的 `macos` job 与 `.github/workflows/release.yml` 的 macOS 任务改为构建统一 egui 壳并验证 dylib/rpath/自测；Windows 发布任务也切到统一壳。
- **旧壳保留**：`platforms/macos` Swift 壳和 `platforms/windows/src/Qiyu.App` WPF 壳保留为参考实现，不再作为默认发布路径。
- **平台差异**：macOS 的系统专属能力（如 AccessKit/UIA、Windows 通知读取、Windows 托盘等）仍按平台实际支持启用；共享的 UI、主题、页面、存储、邮件与更新校验完全一致。当前机器为 Windows，macOS 包需在 macOS 13+ 主机上完成最终实机验证。
