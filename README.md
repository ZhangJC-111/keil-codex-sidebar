# Keil Codex Sidebar

在 Keil µVision 旁边用中文提问、审阅单文件修改、分析编译日志。这个独立的 Windows 侧栏通过本机 Codex CLI 工作，可跟随 Keil 窗口移动。非官方项目。

**[下载 Windows 便携版](https://github.com/ZhangJC-111/keil-codex-sidebar/raw/refs/heads/main/dist/KeilCodexSidebar-Windows.zip)** · [下载源代码](https://github.com/ZhangJC-111/keil-codex-sidebar/archive/refs/heads/main.zip)

## 在新电脑上开始使用

1. 准备 Windows 10/11 x64、.NET Framework 4.8、Keil µVision 和工程所需的工具链。安装支持 App Server 的 [Codex CLI](https://developers.openai.com/codex/cli/)，用自己的账号完成登录。便携包不含 Keil、Codex 或登录信息。
2. 将便携包解压到固定目录后双击 `KeilAssistant.exe`。程序未签名，也可下载源码解压后双击 `build.cmd` 自行生成同名程序，无需安装 Visual Studio。
3. 点击右上角「路径」，检查 `codex.exe` 和 `UV4.exe`。若找不到或装有多个版本，手动选择可信的本机程序，再重新打开侧栏。npm 安装的用户请选择包内的原生 exe。路径保存在当前用户的 `%LOCALAPPDATA%\KeilCodexSidebar` 目录。
4. 打开一个可信的 .uvproj 或 .uvprojx 工程，核对 Target 和文件。先在 Keil 保存，输入「请解释这个文件的初始化流程」，按 Ctrl + Enter。

## 从 Keil 菜单打开

在 **Tools → Customize Tools Menu** 里新建一项，按下表填写。每台电脑只需配置一次。

| 字段 | 值 |
| --- | --- |
| Menu Content | Codex Sidebar |
| Command | 浏览并选择解压后的 KeilAssistant.exe |
| Initial Folder | 留空 |
| Arguments | `"#P" "#E"`，保留两组双引号 |
| Run Independent | 勾选 |

启动时尝试选中 Keil 传入的当前编辑文件。切换编辑标签后请在侧栏手动选择。若窗口遮挡代码，可取消「跟随」并移动侧栏。

<img src="preview.png" alt="Demo 工程的侧栏、模型和推理强度下拉菜单" width="360">

## 使用和数据范围

- **对话**　模型及推理强度从下一条消息起生效，仅影响当前窗口。列表来自本机 Codex，刷新失败时使用缓存。刷新工程或切换 Target 会清空对话。当前工程默认选择第一个 Target。
- **数据**　发送会将问题、工程路径、最多 350 个文件路径和所选文件的已保存全文交给本机 Codex 配置的服务。只读会话仍可读取其他可访问文件。仅在有权向该服务提供代码的工程中使用。
- **修改**　选择一个文件并勾选「生成修改」。检查红绿差异后决定是否接受。写入前检查文件是否改变，接受后保留带时间戳的 .bak 备份。在 Keil 中重新加载文件，避免用旧缓冲区覆盖。支持 UTF-8 和 GBK，不能无损转换时停止。
- **编译**　侧栏调用本机 µVision 构建所选 Target，可能更新产物并执行工程自定义命令。确认前核对工程和脚本。「日志」可查看输出，点击「发给 Codex 分析」提交末尾最多 4 万字符。

## 验证范围

单台 Windows 电脑上验证了源码构建、路径发现、示例工程解析、编码与写入保护，以及 Codex CLI 0.171.0 的只读会话和模型列表。实际模型权限和编译结果取决于本机账号、编译器及授权。没有在所有 Keil 版本或不同电脑上实测。
