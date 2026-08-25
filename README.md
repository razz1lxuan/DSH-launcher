# DSH Launcher

DeepSeek Harness 轻量启动器 —— 单文件 exe，双击即用，托盘驻留后台。

## 功能

- **自动定位母文件夹**：把本文件夹放进 `deepseek-harness-master` 内，运行即自动发现并启动 DSH（无需任何配置）。
- **放外面也能用**：读取 `dsh.config.json` 中的 `harnessRoot`；没有则弹出窗口询问母文件夹位置，选择后写入配置。
- **轻量**：单文件 ~28KB，常驻内存 ~45MB，无 PowerShell 依赖（仅需 .NET Framework 4.x，Windows 10/11 自带）。
- **托盘后台运行**：双击打开网页；右键菜单「打开 DSH / 退出」；「退出」会同时停止 DSH 服务器。
- **单实例**：托盘已在运行时再次启动，只打开网页，不重复驻留。
- 服务器以 `--profile web --no-open` 隐藏窗口启动（页面统一由托盘打开，不会重复弹页）。

## 使用方法

1. 将整个 `dsh-launcher` 文件夹复制到 `deepseek-harness-master` 目录内；
2. 双击 `dsh-launcher.exe`（或创建快捷方式）；
3. 首次运行会打开 DSH 网页并驻留右下角托盘。

### 不放在母文件夹内时

程序按以下顺序定位 `deepseek-harness-master`：

1. 自动发现（本文件夹位于其内部时）；
2. 读取 `dsh.config.json` 的 `harnessRoot`；
3. 弹出文件夹选择框询问。

### 命令行（配置管理，不启动托盘）

```
dsh-launcher.exe --set-root <路径>     手动指定母文件夹位置
dsh-launcher.exe --set-workdir <路径>  指定 DSH 服务器工作目录
```

## 配置说明

复制 `dsh.config.json.example` 为 `dsh.config.json` 后编辑：

| 字段 | 说明 |
|---|---|
| `harnessRoot` | deepseek-harness-master 的路径（留空则自动发现/询问） |
| `workDir` | DSH 服务器工作目录（决定 DSH 的工作区；留空使用启动器目录） |
| `nodePath` | node.exe 路径（留空则从 PATH / Program Files 查找） |
| `port` | 监听端口（默认 3080） |

## 重新编译

运行 `build.cmd`（需要 .NET Framework 4.x 的 csc.exe，Windows 自带）。

## 图标

`deepseek-icon.svg` 为图标源文件；重新生成 .ico 请运行 `node make-icons.cjs`（需要 Node.js 与 sharp）。

## 运行日志

`dsh-launcher.log`（托盘日志）、`dsh-server.log` / `dsh-server.err.log`（服务器输出）自动生成于本文件夹。

## 许可证

MIT
