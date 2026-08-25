// dsh-launcher.cs — DSH 轻量启动器（单文件，不依赖 PowerShell）
//
// 功能：
//   1. 定位 deepseek-harness-master 母文件夹：
//      a) 本程序所在文件夹位于 deepseek-harness-master 内部时自动发现；
//      b) 否则读取同目录 dsh.config.json 中的 harnessRoot；
//      c) 仍无效则弹出文件夹选择框询问用户，选中后写入配置。
//   2. 确保 DSH 服务器运行（node apps\cli\lib\bin.js --profile web --no-open，隐藏窗口）。
//   3. 打开 DSH 网页并驻留托盘：
//      托盘双击 / 菜单"打开 DSH" → 打开网页；菜单"退出" → 停止服务器并退出。
//   4. 单实例互斥：已运行时再次启动只打开网页。
//
// 命令行（配置管理，不启动托盘）：
//   dsh-launcher.exe --set-root <path>     写入母文件夹位置
//   dsh-launcher.exe --set-workdir <path>  写入 DSH 服务器工作目录
//
// 编译：运行 build.cmd（或参考其中 csc 命令）。

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class DshApp
{
    static string ExeDir;
    static string CfgPath;
    static Cfg config;
    static NotifyIcon notify;
    static Mutex mutex;
    static Process serverProc; // 本程序拉起的服务器进程（保持引用防止重定向事件被 GC）

    class Cfg
    {
        public string harnessRoot = "";
        public string workDir = "";
        public string nodePath = "";
        public int port = 3080;
    }

    // ---------------- 日志 ----------------
    static void Log(string msg)
    {
        try
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + Environment.NewLine;
            File.AppendAllText(Path.Combine(ExeDir, "dsh-launcher.log"), line);
        }
        catch { }
    }

    // ---------------- 配置 ----------------
    static void LoadCfg()
    {
        config = new Cfg();
        if (File.Exists(CfgPath))
        {
            try
            {
                string t = File.ReadAllText(CfgPath);
                config.harnessRoot = ReadJsonField(t, "harnessRoot");
                config.workDir = ReadJsonField(t, "workDir");
                config.nodePath = ReadJsonField(t, "nodePath");
                string port = ReadJsonField(t, "port");
                if (port != "")
                {
                    int p;
                    if (int.TryParse(port, out p) && p > 0) config.port = p;
                }
            }
            catch { }
        }
    }

    static string ReadJsonField(string json, string name)
    {
        string key = "\"" + name + "\"";
        int i = json.IndexOf(key, StringComparison.Ordinal);
        if (i < 0) return "";
        int j = json.IndexOf(':', i);
        if (j < 0) return "";
        j++;
        while (j < json.Length && (json[j] == ' ' || json[j] == '\t' || json[j] == '\r' || json[j] == '\n')) j++;
        if (j < json.Length && json[j] == '"')
        {
            j++;
            StringBuilder sb = new StringBuilder();
            while (j < json.Length && json[j] != '"')
            {
                if (json[j] == '\\' && j + 1 < json.Length) { j++; }
                sb.Append(json[j]);
                j++;
            }
            return sb.ToString();
        }
        StringBuilder sb2 = new StringBuilder();
        while (j < json.Length && json[j] != ',' && json[j] != '}' && json[j] != '\r' && json[j] != '\n')
        {
            sb2.Append(json[j]);
            j++;
        }
        return sb2.ToString().Trim();
    }

    static void SaveCfg()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"harnessRoot\": " + Q(config.harnessRoot) + ",");
        sb.AppendLine("  \"workDir\": " + Q(config.workDir) + ",");
        sb.AppendLine("  \"nodePath\": " + Q(config.nodePath) + ",");
        sb.AppendLine("  \"port\": " + config.port);
        sb.AppendLine("}");
        File.WriteAllText(CfgPath, sb.ToString());
    }

    static string Q(string s)
    {
        return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    // ---------------- 定位母文件夹 ----------------
    static string FindHarnessRootByWalk()
    {
        try
        {
            DirectoryInfo dir = new DirectoryInfo(ExeDir);
            while (dir != null)
            {
                if (string.Equals(dir.Name, "deepseek-harness-master", StringComparison.OrdinalIgnoreCase))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }
        catch { }
        return null;
    }

    static bool IsValidHarnessRoot(string root)
    {
        try
        {
            if (string.IsNullOrEmpty(root)) return false;
            return File.Exists(Path.Combine(root, "apps", "cli", "lib", "bin.js"));
        }
        catch { return false; }
    }

    static bool EnsureHarnessRoot()
    {
        string auto = FindHarnessRootByWalk();
        if (IsValidHarnessRoot(auto))
        {
            config.harnessRoot = auto;
            SaveCfg();
            Log("harness root auto-detected: " + auto);
            return true;
        }
        if (IsValidHarnessRoot(config.harnessRoot))
        {
            Log("harness root from config: " + config.harnessRoot);
            return true;
        }
        Log("harness root not found; prompting user");
        using (FolderBrowserDialog dlg = new FolderBrowserDialog())
        {
            dlg.Description = "请选择 deepseek-harness-master 母文件夹（内含 apps\\cli\\lib\\bin.js）";
            dlg.ShowNewFolderButton = false;
            while (true)
            {
                if (dlg.ShowDialog() != DialogResult.OK)
                {
                    MessageBox.Show("未选择母文件夹，程序退出。", "DSH");
                    return false;
                }
                if (IsValidHarnessRoot(dlg.SelectedPath))
                {
                    config.harnessRoot = dlg.SelectedPath;
                    SaveCfg();
                    Log("harness root selected: " + dlg.SelectedPath);
                    return true;
                }
                MessageBox.Show("该文件夹不是有效的 deepseek-harness-master（缺少 apps\\cli\\lib\\bin.js），请重新选择。",
                    "DSH", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    // ---------------- Node.js ----------------
    static string FindNode()
    {
        if (!string.IsNullOrEmpty(config.nodePath) && File.Exists(config.nodePath)) return config.nodePath;
        string env = Environment.GetEnvironmentVariable("PATH") ?? "";
        string[] paths = env.Split(';');
        foreach (string p in paths)
        {
            try
            {
                string c = Path.Combine(p.Trim().Trim('"'), "node.exe");
                if (File.Exists(c)) return c;
            }
            catch { }
        }
        string fb = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe");
        if (File.Exists(fb)) return fb;
        return null;
    }

    // ---------------- 服务器 ----------------
    static bool PortOpen(int port)
    {
        try
        {
            TcpClient c = new TcpClient();
            IAsyncResult ar = c.BeginConnect("127.0.0.1", port, null, null);
            bool ok = ar.AsyncWaitHandle.WaitOne(300, false);
            bool connected = ok && c.Connected;
            c.Close();
            return connected;
        }
        catch { return false; }
    }

    static void EnsureServer()
    {
        if (PortOpen(config.port))
        {
            Log("server already running on port " + config.port);
            return;
        }
        string node = FindNode();
        if (node == null)
        {
            MessageBox.Show("未找到 node.exe。请安装 Node.js，或在 dsh.config.json 中设置 nodePath。",
                "DSH", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        string bin = Path.Combine(config.harnessRoot, "apps", "cli", "lib", "bin.js");
        string work = string.IsNullOrEmpty(config.workDir) ? ExeDir : config.workDir;
        if (!Directory.Exists(work)) work = ExeDir;
        ProcessStartInfo psi = new ProcessStartInfo();
        psi.FileName = node;
        psi.Arguments = "\"" + bin + "\" --profile web --no-open";
        psi.WorkingDirectory = work;
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WindowStyle = ProcessWindowStyle.Hidden;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        try
        {
            serverProc = Process.Start(psi);
            serverProc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null)
                {
                    try { File.AppendAllText(Path.Combine(ExeDir, "dsh-server.log"), e.Data + Environment.NewLine); }
                    catch { }
                }
            };
            serverProc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null)
                {
                    try { File.AppendAllText(Path.Combine(ExeDir, "dsh-server.err.log"), e.Data + Environment.NewLine); }
                    catch { }
                }
            };
            serverProc.BeginOutputReadLine();
            serverProc.BeginErrorReadLine();
            Log("server starting: " + node + " " + psi.Arguments + " (workdir: " + work + ")");
        }
        catch (Exception ex)
        {
            Log("failed to start server: " + ex.Message);
            MessageBox.Show("启动 DSH 服务器失败：\n" + ex.Message, "DSH", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        for (int i = 0; i < 60; i++)
        {
            if (PortOpen(config.port))
            {
                Log("server ready");
                return;
            }
            Thread.Sleep(1000);
        }
        Log("warn: server not ready within 60s");
    }

    static void StopServer()
    {
        Log("stopping server on port " + config.port);
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("netstat", "-ano");
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.CreateNoWindow = true;
            Process p = Process.Start(psi);
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            string[] lines = output.Split('\n');
            foreach (string line in lines)
            {
                if (line.IndexOf(":" + config.port, StringComparison.Ordinal) >= 0 &&
                    line.IndexOf("LISTENING", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 5)
                    {
                        int pid;
                        if (int.TryParse(parts[parts.Length - 1], out pid) && pid > 0)
                        {
                            try
                            {
                                Process.GetProcessById(pid).Kill();
                                Log("server pid " + pid + " stopped");
                            }
                            catch (Exception ex) { Log("failed to stop pid " + pid + ": " + ex.Message); }
                        }
                    }
                }
            }
        }
        catch (Exception ex) { Log("netstat failed: " + ex.Message); }
    }

    // ---------------- 托盘 ----------------
    static void OpenPage()
    {
        try
        {
            Process.Start("http://127.0.0.1:" + config.port);
            Log("opening http://127.0.0.1:" + config.port);
        }
        catch (Exception ex) { Log("open page failed: " + ex.Message); }
    }

    static void ShowTray()
    {
        string icoPath = Path.Combine(ExeDir, "deepseek-icon-light.ico");
        try
        {
            object v = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            int light = (v is int) ? (int)v : 1;
            icoPath = Path.Combine(ExeDir, light == 1 ? "deepseek-icon-light.ico" : "deepseek-icon-dark.ico");
        }
        catch { }
        Icon icon = null;
        try { if (File.Exists(icoPath)) icon = new Icon(icoPath); } catch { }

        notify = new NotifyIcon();
        notify.Icon = (icon != null) ? icon : SystemIcons.Application;
        notify.Text = "DSH - DeepSeek Harness";
        notify.Visible = true;

        ContextMenuStrip menu = new ContextMenuStrip();
        ToolStripMenuItem miOpen = new ToolStripMenuItem("打开 DSH");
        miOpen.Click += delegate { OpenPage(); };
        ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
        miExit.Click += delegate { ExitApp(); };
        menu.Items.Add(miOpen);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(miExit);
        notify.ContextMenuStrip = menu;
        notify.DoubleClick += delegate { OpenPage(); };

        notify.BalloonTipTitle = "DSH";
        notify.BalloonTipText = "DSH 已在后台运行：双击打开界面，右键退出";
        notify.ShowBalloonTip(2500);
        Log("tray icon shown");
    }

    static void ExitApp()
    {
        Log("exit clicked");
        try { notify.Visible = false; notify.Dispose(); } catch { }
        StopServer();
        Application.Exit();
    }

    // ---------------- 入口 ----------------
    [STAThread]
    static void Main(string[] args)
    {
        ExeDir = AppDomain.CurrentDomain.BaseDirectory;
        CfgPath = Path.Combine(ExeDir, "dsh.config.json");
        LoadCfg();

        if (args.Length >= 2 && args[0] == "--set-root")
        {
            config.harnessRoot = args[1];
            SaveCfg();
            Log("config set: harnessRoot=" + args[1]);
            return;
        }
        if (args.Length >= 2 && args[0] == "--set-workdir")
        {
            config.workDir = args[1];
            SaveCfg();
            Log("config set: workDir=" + args[1]);
            return;
        }

        bool isFirst;
        mutex = new Mutex(true, "DSH_Launcher_SingleInstance", out isFirst);
        if (!isFirst)
        {
            Log("second instance; opening page only");
            OpenPage();
            return;
        }

        try
        {
            if (!EnsureHarnessRoot()) return;
            EnsureServer();
            OpenPage();
            ShowTray();
            Log("entering message loop");
            Application.Run();
        }
        catch (Exception ex)
        {
            Log("FATAL: " + ex.ToString());
            try
            {
                MessageBox.Show("DSH 启动器错误：\n" + ex.Message, "DSH", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
        finally
        {
            try { mutex.ReleaseMutex(); } catch { }
            try { mutex.Dispose(); } catch { }
        }
    }
}
