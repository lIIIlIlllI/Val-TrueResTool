using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// 版本戳記：與「文件\Val-TrueRes」已安裝副本比對、以及 GitHub 更新檢查用
[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.3.0.0")]

namespace TrueRes
{
    static class Program
    {
        [DllImport("kernel32.dll")]
        static extern bool AttachConsole(int dwProcessId);
        const int ATTACH_PARENT_PROCESS = -1;

        /// <summary>目前軟體版本號（與 GitHub Release tag 比對用）。</summary>
        public const string AppVersion = "1.3.0";

        [STAThread]
        static int Main(string[] args)
        {
            // 語言初始化：第一次啟動偵測系統語系，之後沿用 save_settings.json 的選擇
            I18n.Init();
            // GitHub API 需要 TLS 1.2+；本 exe 無 TargetFramework 屬性，.NET 預設走舊 TLS，必須顯式設定
            try
            {
                System.Net.ServicePointManager.SecurityProtocol =
                    System.Net.SecurityProtocolType.Tls12 |
                    System.Net.SecurityProtocolType.Tls11 |
                    System.Net.SecurityProtocolType.Tls;
            }
            catch
            {
            }

            // 當機防護：UI 執行緒與其它執行緒的未處理例外都彈窗提示後再結束
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate (object sender, ThreadExceptionEventArgs e)
            {
                ShowCrashDialog(e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e)
            {
                ShowCrashDialog(e.ExceptionObject as Exception);
            };

            // CLI 模式：TrueRes.exe --info | TrueRes.exe <寬> <高> [更新率]
            // 更新率省略時 = 自動偵測該解析度下主螢幕支援的最高更新率
            if (args.Length >= 1)
            {
                AttachConsole(ATTACH_PARENT_PROCESS);
                try
                {
                    if (args[0] == "--info" || args[0] == "-i")
                    {
                        PrintInfo();
                        return 0;
                    	}
                    if (args[0] == "--selftest-layout")
                    {
                        using (var f = new MainForm())
                            Console.WriteLine(f.SelfTestLayoutReport());
                        return 0;
                    }
                    int w, h;
                    if (args.Length >= 2 &&
                        int.TryParse(args[0], out w) && int.TryParse(args[1], out h))
                    {
                        int hz = 0; // 0 = 自動偵測
                        if (args.Length >= 3) int.TryParse(args[2], out hz);
                        string msg;
                        int code = ApplyResolution(w, h, hz > 0, hz, out msg);
                        Console.WriteLine(msg);
                        return code == 0 ? 0 : 1;
                    }
                    Console.Error.WriteLine("Usage: TrueRes.exe --info | TrueRes.exe <width> <height> [refreshRate]");
                    return 2;
                }
                finally
                {
                    try { Console.Out.Flush(); } catch { }
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // 自遷移：若「文件\Val-TrueRes」已有副本，直接啟動那邊的 exe 並結束自己
            // （同版＝直接使用；舊版＝先覆蓋複製過去再啟動）；未安裝則維持現行流程
            if (TryRelocateToInstallDir()) return 0;
            // 第一次啟動：先彈語言選擇窗（無 X、必選），選完寫入設定檔；
            // 提醒彈窗在主視窗 Shown 時才跑，所以一定排在語言選擇之後
            if (I18n.FirstRun) ShowLanguageChooser();
            FileLog("INFO", string.Format(
                "=== session start: v{0}, culture={1}, os={2}, 64bit={3}, base={4}",
                AppVersion, I18n.Code, Environment.OSVersion, Environment.Is64BitProcess,
                AppDomain.CurrentDomain.BaseDirectory));
            Application.Run(new MainForm());
            FileLog("INFO", "=== session end ===");
            return 0;
        }

        /// <summary>安裝目錄（文件\Val-TrueRes）；環境变量 TRUE_RES_INSTALL_DIR 可覆蓋（測試用）。</summary>
        static string InstallDir()
        {
            string env = Environment.GetEnvironmentVariable("TRUE_RES_INSTALL_DIR");
            if (!string.IsNullOrEmpty(env)) return env;
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return string.IsNullOrEmpty(docs) ? null : System.IO.Path.Combine(docs, "Val-TrueRes");
        }

        /// <summary>啟動時自遷移：安裝目錄已有副本→先啟動那邊再結束自己（舊版先覆蓋複製）；回傳 true 表示自己應結束。</summary>
        static bool TryRelocateToInstallDir()
        {
            try
            {
                string dir = InstallDir();
                if (string.IsNullOrEmpty(dir)) return false;
                string selfExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string dstExe = System.IO.Path.Combine(dir, "TrueRes.exe");
                if (string.Equals(System.IO.Path.GetFullPath(selfExe), System.IO.Path.GetFullPath(dstExe),
                    StringComparison.OrdinalIgnoreCase))
                    return false;   // 已經是在安裝目錄中執行，不需要遷移
                if (System.IO.File.Exists(dstExe))
                {
                    // 版本比較：安裝副本不老於自己→直接啟動；較舊→先覆蓋複製再啟動
                    Version installed = ParseVersion(
                        System.Diagnostics.FileVersionInfo.GetVersionInfo(dstExe).FileVersion);
                    bool copied = installed == null || CompareVersion(installed, ParseVersion(AppVersion)) < 0;
                    if (copied)
                        System.IO.File.Copy(selfExe, dstExe, true);
                    FileLog("INFO", "relocate: launching installed copy " + dstExe
                        + (copied ? " (self copied over older version)" : ""));
                    var psi = new ProcessStartInfo(dstExe) { WorkingDirectory = dir, UseShellExecute = true };
                    Process.Start(psi);
                    System.Threading.Thread.Sleep(300);   // 先讓那邊開起來，再結束自己
                    return true;
                }
                return false;   // 未安裝：維持現行提醒流程
            }
            catch (Exception ex)
            {
                // 最常見原因：安裝目錄副本正在執行、檔案被鎖住，覆蓋複製被擋→
                // 退回直接執行自己（使用者按的那份新版本照常運行，但不自殺），
                // 留 WARN 供診斷（否則失敗無從追查）
                FileLog("WARN", "relocate failed, running self instead: "
                    + (ex == null ? "(null)" : ex.GetType().Name + ": " + ex.Message));
                return false;
            }
        }

        // ── 檔案 log：所有軟體訊息（正面／負面、含等級與時間戳）寫到 exe 同目錄，
        //    每次啟動新開一份 TrueRes_yyyyMMdd_HHmmss.log，總共只保留最新 5 份
        //    （優先刪最舊的）；exe 目錄不可寫時退到系統暫存目錄。
        //    使用者遇到問題時可直接搜檔、複製內容回報。──
        static readonly object FileLogLock = new object();
        static string fileLogPath;

        public static void FileLog(string level, string msg)
        {
            string text = (msg ?? "").Replace("\r\n", " | ").Replace("\n", " | ").Replace("\r", " | ");
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss.fff}] [{1}] {2}{3}",
                DateTime.Now, level, text, Environment.NewLine);
            lock (FileLogLock)
            {
                try
                {
                    if (fileLogPath == null)
                    {
                        string stem = "TrueRes_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                        fileLogPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, stem + ".log");
                        try { System.IO.File.CreateText(fileLogPath).Dispose(); }
                        catch
                        {
                            // exe 目錄不可寫：退到系統暫存目錄
                            fileLogPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), stem + ".log");
                        }
                    }
                    System.IO.File.AppendAllText(fileLogPath, line, System.Text.Encoding.UTF8);
                    // 保留：連同當份總共只留 5 個 log 檔，優先刪最舊的
                    string dir = System.IO.Path.GetDirectoryName(fileLogPath);
                    string[] files = System.IO.Directory.GetFiles(dir, "TrueRes_*.log");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);   // 檔名含時間戳→字典序＝時間序
                    for (int i = 0; i + 5 < files.Length; i++)
                    {
                        try { System.IO.File.Delete(files[i]); }
                        catch { }
                    }
                }
                catch
                {
                    // log 失敗絕不影響主流程
                }
            }
        }

        /// <summary>當機彈窗：把例外訊息顯示給使用者（best-effort，自身出錯則靜默）；同時寫入檔案 log。</summary>
        static void ShowCrashDialog(Exception ex)
        {
            FileLog("ERROR", "crash: " + (ex == null ? "(unknown)" : ex.ToString()));
            try
            {
                string body = ex == null ? "(unknown)" : ex.Message;
                MessageBox.Show(string.Format(I18n.T("crash_body"), body), I18n.T("crash_title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
            }
        }

        /// <summary>GitHub 儲存庫網址（更新檢查與下載連結用）。</summary>
        public const string RepoUrl = "https://github.com/lIIIlIlllI/Val-TrueResTool";

        /// <summary>解析 "v1.0.0"／"1.2.3.4" 這類版本字串；失敗回傳 null。</summary>
        public static Version ParseVersion(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string t = s.Trim().TrimStart('v', 'V');
            Version v;
            return Version.TryParse(t, out v) ? v : null;
        }

        /// <summary>逐段比較版本（缺段補 0）；回傳 -1／0／1。</summary>
        public static int CompareVersion(Version a, Version b)
        {
            if (a == null && b == null) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            int[] pa = { a.Major, a.Minor, a.Build, a.Revision };
            int[] pb = { b.Major, b.Minor, b.Build, b.Revision };
            for (int i = 0; i < 4; i++)
                if (pa[i] != pb[i]) return pa[i] < pb[i] ? -1 : 1;
            return 0;
        }

        /// <summary>抓 GitHub 最新 Release 的 tag（如 "v1.0.1"）；網路或解析失敗回傳 null。</summary>
        public static string FetchLatestReleaseTag()
        {
            try
            {
                var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/lIIIlIlllI/Val-TrueResTool/releases/latest");
                req.Timeout = 8000;
                req.UserAgent = "TrueRes-UpdateCheck";   // User-Agent 是受限標頭，只能用屬性，Headers.Add 會拋 ArgumentException
                string json;
                using (var resp = req.GetResponse())
                using (var reader = new System.IO.StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8))
                    json = reader.ReadToEnd();
                Match m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value : null;
            }
            catch (Exception ex)
            {
                FileLog("ERROR", "update fetch exception: " + (ex == null ? "(null)" : ex.GetType().Name + ": " + ex.Message));
                return null;
            }
        }

        /// <summary>首次啟動的語言選擇窗：按鈕直接顯示各語言原生名稱，無右上角 X、必須點一個才能繼續；
        /// 偵測到的系統語言作為 Enter 預設項。選完經 I18n.Set 寫入 save_settings.json，只彈這一次。</summary>
        static void ShowLanguageChooser()
        {
            Form dlg = new Form();
            dlg.Text = "Select language / 請選擇語言";
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.ControlBox = false;
            dlg.MinimizeBox = false;
            dlg.MaximizeBox = false;
            dlg.StartPosition = FormStartPosition.CenterScreen;
            dlg.ClientSize = new Size(440, 245);
            dlg.ShowInTaskbar = false;
            dlg.Font = new Font("Microsoft JhengHei UI", 13F);

            Label lbl = new Label
            {
                Left = 20, Top = 16, Width = 400, Height = 30,
                Text = "請選擇語言 / Please select your language:",
                ForeColor = Color.DarkBlue
            };
            dlg.Controls.Add(lbl);

            Button btnZh = new Button { Left = 30, Top = 60, Width = 180, Height = 70, Text = "繁體中文" };
            Button btnEn = new Button { Left = 230, Top = 60, Width = 180, Height = 70, Text = "English (US)" };
            Button btnJa = new Button { Left = 30, Top = 145, Width = 180, Height = 70, Text = "日本語" };
            Button btnKo = new Button { Left = 230, Top = 145, Width = 180, Height = 70, Text = "한국어" };
            btnZh.Click += delegate { I18n.Set("zh-TW"); dlg.Close(); };
            btnEn.Click += delegate { I18n.Set("en-US"); dlg.Close(); };
            btnJa.Click += delegate { I18n.Set("ja-JP"); dlg.Close(); };
            btnKo.Click += delegate { I18n.Set("ko-KR"); dlg.Close(); };
            dlg.Controls.Add(btnZh);
            dlg.Controls.Add(btnEn);
            dlg.Controls.Add(btnJa);
            dlg.Controls.Add(btnKo);

            // 偵測到的系統語言作為 Enter 預設項
            string detected = I18n.Detect();
            dlg.AcceptButton = detected == "zh-TW" ? btnZh
                : detected == "ja-JP" ? btnJa
                : detected == "ko-KR" ? btnKo
                : btnEn;
            Theme.ApplyToDialog(dlg);
            MainForm.ScaleDialog(dlg);
            dlg.ShowDialog();
        }

        public static string DevLabel(string dev)
        {
            return dev.Length == 0 ? I18n.T("default_display") : dev;
        }

        /// <summary>Hz 單位寫法：日文=ヘルツ (Hz)、韓文=헤르츠、其他=Hz。</summary>
        static string HzUnit()
        {
            if (I18n.Code == "ja-JP") return "ヘルツ (Hz)";
            if (I18n.Code == "ko-KR") return "헤르츠";
            return "Hz";
        }

        static void PrintInfo()
        {
            string dev = DisplayHelper.GetPrimaryDeviceName();
            DisplayHelper.DEVMODE dm;
            if (!DisplayHelper.GetCurrent(dev, out dm))
            {
                Console.WriteLine(string.Format("[{0}] {1}", DevLabel(dev), I18n.T("rc_read_fail")));
                return;
            }
            Console.WriteLine(string.Format(I18n.T("info_current"),
                DevLabel(dev), dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency));
        }

        /// <summary>
        /// 核心：把主螢幕切換到指定解析度。
        /// useManual=false：自動偵測該解析度下主螢幕支援的最高更新率
        ///   （另對列舉清單漏列的自訂模式逐一探測常見高更新率階梯）；
        /// useManual=true ：使用指定的 manualHz（優先取不高於它的模式，否則取最接近者；
        ///   若列舉清單沒有該更新率，先以 CDS_TEST 驗證驅動程式支援，通過則覆蓋套用）。
        /// 若偵測不到相符模式，仍以目前設定為基底強制套用（best-effort）。
        /// </summary>
        public static int ApplyResolution(int width, int height, bool useManual, int manualHz, out string message)
        {
            string dev = DisplayHelper.GetPrimaryDeviceName();
            string devLabel = DevLabel(dev);
            List<DisplayHelper.DEVMODE> modes = DisplayHelper.EnumModes(dev);

            int targetHz;
            string hzSource;
            if (useManual && manualHz > 0)
            {
                targetHz = manualHz;
                hzSource = string.Format(I18n.T("rc_manual_hz"), manualHz);
            }
            else
            {
                targetHz = int.MaxValue; // 自動：挑該解析度下支援的最高更新率
                hzSource = I18n.T("rc_auto_hz");
            }

            DisplayHelper.DEVMODE target;
            string how;
            DisplayHelper.DEVMODE best;
            if (DisplayHelper.TryFindBestMatch(modes, width, height, targetHz, out best))
            {
                target = best;
                // 驅動程式表存在、但列舉清單漏列的模式（例如 NVIDIA 控制面板自訂解析度）：
                // 手動模式驗證指定更新率、自動模式探測常見高更新率階梯；CDS_TEST 通過即覆蓋套用。
                int overrideHz = 0;
                if (useManual && manualHz > 0 && manualHz > best.dmDisplayFrequency)
                {
                    if (DisplayHelper.TestMode(dev, width, height, manualHz, best)) overrideHz = manualHz;
                }
                else if (!useManual)
                {
                    overrideHz = ProbeHighestCustom(dev, width, height, best.dmDisplayFrequency, best);
                }
                if (overrideHz > 0)
                {
                    target = DisplayHelper.BuildOverride(best, width, height, overrideHz);
                    how = string.Format(I18n.T("rc_override_hz"), overrideHz, hzSource);
                }
                else
                {
                    how = string.Format(I18n.T("rc_found_mode"),
                        target.dmPelsWidth, target.dmPelsHeight, target.dmDisplayFrequency, hzSource);
                }
            }
            else
            {
                DisplayHelper.DEVMODE cur;
                if (!DisplayHelper.GetCurrent(dev, out cur))
                {
                    message = string.Format("[{0}] {1}", devLabel, I18n.T("rc_read_fail"));
                    return -98;
                }
                target = cur;
                target.dmPelsWidth = width;
                target.dmPelsHeight = height;
                int forceHz = (useManual && manualHz > 0) ? manualHz : DisplayHelper.MaxFrequencyOf(modes);
                if (forceHz > 0)
                {
                    target.dmDisplayFrequency = forceHz;
                    target.dmFields = DisplayHelper.DM_PELSWIDTH | DisplayHelper.DM_PELSHEIGHT
                        | DisplayHelper.DM_DISPLAYFREQUENCY;
                }
                else
                {
                    target.dmFields = DisplayHelper.DM_PELSWIDTH | DisplayHelper.DM_PELSHEIGHT;
                }
                how = string.Format(I18n.T("rc_forced"),
                    width, height, forceHz > 0 ? forceHz + HzUnit() : I18n.T("rc_wh_only"), hzSource);
            }

            int code = DisplayHelper.Apply(dev, ref target);
            message = string.Format(I18n.T("rc_result"),
                devLabel, how, DisplayHelper.DescribeReturnCode(code));
            return code;
        }

        /// <summary>常見高更新率探測階梯（Hz）：供列舉清單漏列的自訂模式使用。
        /// 含雙模螢幕／低解析度高更新率螢幕的常見值（如 1080p@480、1440p@540、720p@720）。</summary>
        static readonly int[] HzProbeLadder = { 144, 165, 175, 200, 240, 300, 360, 400, 480, 540, 600, 720 };

        /// <summary>由 startHz 之上依階梯逐級以 CDS_TEST 驗證（不改變顯示），
        /// 回傳驅動程式支援的最高一級；沒有任何通過時回傳 0。</summary>
        static int ProbeHighestCustom(string dev, int width, int height, int startHz, DisplayHelper.DEVMODE baseMode)
        {
            int found = 0;
            foreach (int hz in HzProbeLadder)
            {
                if (hz <= startHz || hz > 1000) continue;
                if (DisplayHelper.TestMode(dev, width, height, hz, baseMode)) found = hz;
            }
            return found;
        }
    }
    /// <summary>
    /// 各解析度「歷史偵測到最高更新率」快取：save_detected_hz.json（格式 {"1920x1440":360,...}）。
    /// 只取較大值（保留歷史）：切換後套用的更新率高於歷史偵測時不提醒、低於時彈窗提醒。
    /// </summary>
    public class DetHzStore
    {
        public static Dictionary<string, int> Map = new Dictionary<string, int>();

        static DetHzStore()
        {
            Load();
        }

        static string JsonPath()
        {
            return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "save_detected_hz.json");
        }

        public static void Load()
        {
            Map = new Dictionary<string, int>();
            try
            {
                string p = JsonPath();
                if (!System.IO.File.Exists(p)) return;
                string txt = System.IO.File.ReadAllText(p, System.Text.Encoding.UTF8);
                MatchCollection ms = Regex.Matches(txt, "\"([0-9]+x[0-9]+)\"\\s*:\\s*([0-9]+)");
                foreach (Match m in ms)
                {
                    int hz;
                    if (int.TryParse(m.Groups[2].Value, out hz)) Map[m.Groups[1].Value] = hz;
                }
            }
            catch
            {
            }
        }

        public static void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("{");
                bool first = true;
                foreach (KeyValuePair<string, int> kv in Map)
                {
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append("\"" + kv.Key + "\":" + kv.Value);
                }
                sb.Append("}");
                System.IO.File.WriteAllText(JsonPath(), sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        public static int Get(int w, int h)
        {
            int v;
            return Map.TryGetValue(w + "x" + h, out v) ? v : 0;
        }

        /// <summary>Merge one detection result: only update when larger (preserve the historical maximum).</summary>
        public static void Merge(int w, int h, int hz)
        {
            string k = w + "x" + h;
            int old;
            if (!Map.TryGetValue(k, out old) || hz > old) Map[k] = hz;
        }
    }

    /// <summary>
    /// 自訂解析度儲存：存於 exe 同目錄的 save_custom_res.json，共 3 個位置。
    /// </summary>
    public class CustomResStore
    {
        public const int SlotCount = 3;
        readonly string path;
        public int[] widths = new int[SlotCount];
        public int[] heights = new int[SlotCount];
        /// <summary>最近一次存檔的錯誤訊息（null = 存檔成功）。</summary>
        public string LastError;

        public CustomResStore()
        {
            path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "save_custom_res.json");
            Load();
        }

        public bool IsEmpty(int slot) { return widths[slot] <= 0 || heights[slot] <= 0; }

        public string SlotText(int slot)
        {
            return IsEmpty(slot) ? I18n.T("slot_empty") : widths[slot] + " x " + heights[slot];
        }

        public void Load()
        {
            widths = new int[SlotCount];
            heights = new int[SlotCount];
            try
            {
                if (!System.IO.File.Exists(path)) return;
                string text = System.IO.File.ReadAllText(path);
                var matches = System.Text.RegularExpressions.Regex.Matches(text,
                    "\"width\"\\s*:\\s*(\\d+)\\s*,\\s*\"height\"\\s*:\\s*(\\d+)");
                for (int i = 0; i < matches.Count && i < SlotCount; i++)
                {
                    widths[i] = int.Parse(matches[i].Groups[1].Value);
                    heights[i] = int.Parse(matches[i].Groups[2].Value);
                }
            }
            catch
            {
                // 讀取失敗就當成空的，不影響程式運作
            }
        }

        /// <summary>把指定解析度存入第一個空位；已額滿時回傳 false。</summary>
        public bool Add(int width, int height)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (IsEmpty(i))
                {
                    widths[i] = width;
                    heights[i] = height;
                    Save();
                    return true;
                }
            }
            return false;
        }

        /// <summary>清空指定位置並存檔。</summary>
        public void Clear(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return;
            widths[slot] = 0;
            heights[slot] = 0;
            Save();
        }

        public void Save()
        {
            LastError = null;
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.Append("{\n  \"customResolutions\": [\n");
                for (int i = 0; i < SlotCount; i++)
                {
                    if (i > 0) sb.Append(",\n");
                    if (IsEmpty(i)) sb.Append("    null");
                    else sb.Append(string.Format("    {{ \"width\": {0}, \"height\": {1} }}", widths[i], heights[i]));
                }
                sb.Append("\n  ]\n}\n");
                System.IO.File.WriteAllText(path, sb.ToString());
            }
            catch (Exception ex)
            {
                // 寫入失敗（例如exe放在唯讀目錄）時不中斷程式，但記錄錯誤供介面顯示告警
                LastError = ex.Message;
            }
        }
    }
    /// <summary>主視窗：分排解析度按鈕 + 自訂儲存 + 更新率設定 + 語言切換 + 記錄。</summary>
    public class MainForm : Form
    {
        private Label lblInfo;
        private TextBox txtLog;
        private NumericUpDown numW, numH, numHz;
        private CheckBox chkManual;
        private Label lblVersion;
        private Button btnCheckUpdate;
        private System.Windows.Forms.Timer _updateTimer;
        private bool _updateChecking;
        private ComboBox cmbLang;
        private Label lblLang;
        private readonly Button[] customSlots = new Button[CustomResStore.SlotCount];
        private readonly ToolStripMenuItem[] slotMenuItems = new ToolStripMenuItem[CustomResStore.SlotCount];
        private readonly Label[] rowLabels = new Label[6];
        private Label lblHintRightClick, lblInstallHint, lblRedDesc;
        private Button btnAdd, btnInstall, btnFontMinus, btnFontPlus;
        private Label lblMonLamp, lblMonStatus, lblMonHowto;
        private Button btnTutorial;
        private CheckBox chkAutoMonitor;
        private Button btnRecheck;
        private int _monLastCheck = -1000000;
        private Panel pnlTheme;
        private Button btnThemeFollow, btnThemeLight, btnThemeDark;
        private CustomResStore store;
        private bool _themeDarkApplied;

        // _base 版面快照（字體大小變更時按比例縮放用）
        class LayoutItem
        {
            public Control C;
            public Rectangle B;
            public Font F;
            public LayoutItem(Control c) { C = c; B = c.Bounds; F = c.Font; }
        }
        readonly List<LayoutItem> _layout = new List<LayoutItem>();
        private Panel _splitter;
        private bool _splitDrag;
        private double _splitXBase = 684;   // 左右分界基準座標（基準視窗寬 1120）

        const int RowLabelX = 12, BtnX = 100, BtnW = 134, BtnH = 38, BtnGap = 6;
        static readonly string[] RowLabelKeys =
            { "row_native", "row_overscan", "row_43", "row_other", "row_custom", "row_add_custom" };

        public MainForm()
        {
            Text = I18n.T("app_title");
            FormBorderStyle = FormBorderStyle.Sizable;   // 使用者可拖曳邊框調整視窗大小
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1120, 700);
            MinimumSize = new Size(1120, 700);
            Font = new Font(I18n.FontFamily(), (float)I18n.FontSizeBase);
            store = new CustomResStore();

            lblInfo = new Label
            {
                Left = 12, Top = 8, Width = 648, Height = 30, AutoSize = false,
                Text = I18n.T("reading_info"),
                ForeColor = Color.DarkBlue,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(lblInfo);

            // 字型大小按鈕（縮小用小寫 a / 放大用大寫 A）與語言選單，排在第二列
            // 高度 30px：韓文 Malgun Gothic 行高較大，避免按鈕文字被截斷
            btnFontMinus = MakeButton("a", 684, 8, 38, 30);
            btnFontMinus.Click += delegate { ChangeFontSize(-1); };
            Controls.Add(btnFontMinus);
            btnFontPlus = MakeButton("A", 726, 8, 38, 30);
            btnFontPlus.Click += delegate { ChangeFontSize(+1); };
            Controls.Add(btnFontPlus);

            // 主題模式三按鈕（跟隨系統／淺色／深色）：單獨一排、外有長方形框，
            // 點擊直接切換；目前模式的按鈕以粗體＋高亮底色標示
            pnlTheme = new Panel
            {
                Left = 684, Top = 46, Width = 424, Height = 38,
                BorderStyle = BorderStyle.FixedSingle
            };
            btnThemeFollow = MakeButton(I18n.T("theme_follow"), 6, 4, 150, 30);
            btnThemeLight = MakeButton(I18n.T("theme_light"), 162, 4, 120, 30);
            btnThemeDark = MakeButton(I18n.T("theme_dark"), 288, 4, 120, 30);
            btnThemeFollow.Click += delegate { SetThemeMode(Theme.FollowSystem); };
            btnThemeLight.Click += delegate { SetThemeMode(Theme.Light); };
            btnThemeDark.Click += delegate { SetThemeMode(Theme.Dark); };
            pnlTheme.Controls.Add(btnThemeFollow);
            pnlTheme.Controls.Add(btnThemeLight);
            pnlTheme.Controls.Add(btnThemeDark);
            Controls.Add(pnlTheme);

            // 右上角：語言下拉式選單（預設依系統語系，可隨時切換，方便日後新增語言）
            lblLang = new Label
            {
                Left = 830, Top = 10, Width = 60, Height = 26, AutoSize = false,
                Text = I18n.T("lang_label"), ForeColor = Color.Gray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(lblLang);
            cmbLang = new ComboBox
            {
                Left = 894, Top = 10, Width = 214, Height = 26,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            List<string> codes = new List<string>(I18n.Codes);
            foreach (string c in codes) cmbLang.Items.Add(I18n.DisplayName(c));
            int sel = codes.IndexOf(I18n.Code);
            cmbLang.SelectedIndex = sel >= 0 ? sel : 0;
            cmbLang.SelectedIndexChanged += delegate
            {
                int idx = cmbLang.SelectedIndex;
                if (idx >= 0 && idx < codes.Count && codes[idx] != I18n.Code)
                {
                    I18n.Set(codes[idx]);
                    ApplyLanguage();
                }
            };
            Controls.Add(cmbLang);

            // 第一排：原生（三大原生解析度）
            AddRow(40, 0, new string[] { "1920 x 1080", "2560 x 1440", "3840 x 2160" },
                new int[][] { new[] { 1920, 1080 }, new[] { 2560, 1440 }, new[] { 3840, 2160 } });

            // 第二排：過度解析度
            AddRow(88, 1, new string[] { "1280 x 720", "1024 x 768" },
                new int[][] { new[] { 1280, 720 }, new[] { 1024, 768 } });

            // 第三排：4:3 解析度
            AddRow(136, 2, new string[] { "1440 x 1080", "1920 x 1440", "2880 x 2160" },
                new int[][] { new[] { 1440, 1080 }, new[] { 1920, 1440 }, new[] { 2880, 2160 } });

            // 第四排：其他
            AddRow(184, 3, new string[] { "1568 x 1080", "1680 x 1050", "2088 x 1440", "2090 x 1440" },
                new int[][] { new[] { 1568, 1080 }, new[] { 1680, 1050 }, new[] { 2088, 1440 }, new[] { 2090, 1440 } });

            // 第五排：自訂（3 個位置，存 save_custom_res.json）
            rowLabels[4] = MakeRowLabel(232, "row_custom", BtnH);
            for (int i = 0; i < CustomResStore.SlotCount; i++)
            {
                int slot = i;
                Button b = MakeButton(store.SlotText(i), BtnX + i * (BtnW + BtnGap), 232, BtnW, BtnH);
                b.ForeColor = store.IsEmpty(i) ? Color.Gray : Color.DarkGreen;
                b.Click += delegate
                {
                    if (store.IsEmpty(slot))
                    {
                        Log(string.Format(I18n.T("msg_slot_empty_click"), slot + 1));
                        return;
                    }
                    DoApply(store.widths[slot], store.heights[slot]);
                };
                // 右鍵選單：清除此自訂位置
                ContextMenuStrip menu = new ContextMenuStrip();
                ToolStripMenuItem miClear = new ToolStripMenuItem(I18n.T("menu_clear_slot"));
                miClear.Click += delegate
                {
                    if (store.IsEmpty(slot))
                    {
                        Log(string.Format(I18n.T("msg_clear_empty"), slot + 1));
                        return;
                    }
                    string old = store.SlotText(slot);
                    store.Clear(slot);
                    RefreshCustomSlots();
                    Log(string.Format(I18n.T("msg_slot_cleared"), slot + 1, old));
                    if (store.LastError != null) Log(string.Format(I18n.T("msg_save_failed"), store.LastError));
                    else Log(I18n.T("msg_saved"));
                };
                menu.Items.Add(miClear);
                b.ContextMenuStrip = menu;
                slotMenuItems[i] = miClear;
                customSlots[i] = b;
                Controls.Add(b);
            }
            // 加入自訂解析度（寬 x 高）：列帶高 34；數字框高度由 WinForms 於 handle 建立後自動調整，
            // 故垂直置中改於 Shown 時以實際 Height 重算（CenterNumericsInBands）
            const int Row5Y = 280, Row5Band = 34;
            rowLabels[5] = MakeRowLabel(Row5Y, "row_add_custom", Row5Band);
            numW = MakeNumeric(BtnX, Row5Y, 90, 7680, 320, 1280);
            numH = MakeNumeric(BtnX + 116, Row5Y, 90, 4320, 240, 720);
            Controls.Add(numW);
            Controls.Add(numH);
            Controls.Add(new Label { Left = BtnX + 94, Top = Row5Y + (Row5Band - 22) / 2, Width = 14, Height = 22, Text = "x", TextAlign = ContentAlignment.MiddleCenter });
            btnAdd = MakeButton(I18n.T("btn_add_custom"), BtnX + 214, Row5Y + (Row5Band - Row5Band) / 2 + 2, 150, 30);
            btnAdd.Click += delegate
            {
                int w = (int)numW.Value, h = (int)numH.Value;
                if (store.Add(w, h))
                {
                    RefreshCustomSlots();
                    Log(string.Format(I18n.T("msg_added"), w, h));
                    if (store.LastError != null) Log(string.Format(I18n.T("msg_write_failed"), store.LastError));
                    else Log(I18n.T("msg_write_ok"));
                }
                else
                {
                    Log(I18n.T("msg_slots_full"));
                }
            };
            Controls.Add(btnAdd);
            lblHintRightClick = new Label
            {
                Left = BtnX + 372, Top = Row5Y + (Row5Band - 22) / 2, Width = 190, Height = 22, AutoSize = false,
                Text = I18n.T("hint_right_click"),
                ForeColor = Color.Gray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(lblHintRightClick);

            // 更新率設定：勾選 = 手動指定；不勾 = 自動偵測最高更新率
            // 勾選狀態與輸入數值存於 save_settings.json，跨啟動保留（不會自動取消勾選）
            chkManual = new CheckBox
            {
                Left = 12, Top = 322, Width = 500, Height = 30, AutoSize = false,
                Text = I18n.T("chk_manual"),
                Checked = I18n.ManualChecked
            };
            Controls.Add(chkManual);
            numHz = MakeNumeric(540, 322, 80, 1000, 24, I18n.ManualHz);
            Controls.Add(numHz);
            chkManual.CheckedChanged += delegate
            {
                I18n.ManualChecked = chkManual.Checked;
                I18n.SaveSettings();
            };
            numHz.ValueChanged += delegate
            {
                I18n.ManualHz = (int)numHz.Value;
                I18n.SaveSettings();
            };
            Controls.Add(new Label { Left = 624, Top = 322 + (30 - 22) / 2, Width = 34, Height = 22, Text = "Hz", TextAlign = ContentAlignment.MiddleLeft });

            // 紅色說明（緊接在「手動指定更新率」下方）
            lblRedDesc = new Label
            {
                Left = 12, Top = 364, Width = 648, Height = 118, AutoSize = false,
                ForeColor = Color.Red,
                Text = I18n.T("red_desc")
            };
            Controls.Add(lblRedDesc);

            // 一鍵安裝：複製到文件\Val-TrueRes + 建立開始選單捷徑（右上區塊）
            btnInstall = MakeButton(I18n.T("btn_install"), 684, 96, 424, 34);
            btnInstall.Click += delegate { InstallToStartMenu(); };
            Controls.Add(btnInstall);

            // 安裝按鈕的作用與後續開啟方式提示（高度由 RelayoutRightBottom 拉伸填滿右側中段）
            lblInstallHint = new Label
            {
                Left = 684, Top = 136, Width = 424, Height = 200, AutoSize = false,
                ForeColor = Color.DarkSlateGray,
                Text = Tt("install_hint")
            };
            Controls.Add(lblInstallHint);

            // 右下區塊（燈號列／自動檢查＋重新檢查／文字教學列／教學按鈕）的實際座標
            // 由 RelayoutRightBottom() 錨定視窗底部計算，這裡只給基準佔位值
            // 監視器停用檢查燈號列：綠＝全部已停用／黃＝尚有未停用／紅＝全部未停用／灰＝查詢失敗或偵測不到
            lblMonLamp = new Label
            {
                Left = 684, Top = 534, Width = 26, Height = 28,
                Text = "\u25CF",
                Font = new Font(I18n.FontFamily(), 18F),
                ForeColor = Color.Gray
            };
            Controls.Add(lblMonLamp);
            lblMonStatus = new Label
            {
                Left = 716, Top = 537, Width = 392, Height = 24, AutoSize = false,
                Text = "",
                ForeColor = Color.DarkSlateGray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(lblMonStatus);

            // 燈號下方的文字教學列（僅黃燈／紅燈時顯示：如何到裝置管理員停用監視器）
            lblMonHowto = new Label
            {
                Left = 684, Top = 568, Width = 424, Height = 46, AutoSize = false,
                Text = I18n.T("mon_disable_howto"),
                ForeColor = Color.DarkSlateGray,
                Visible = false
            };
            Controls.Add(lblMonHowto);

            // 自動檢查勾選框（預設勾選：啟動與視窗取得焦點時自動更新燈號；狀態存入 save_settings.json）
            // ＋手動「重新檢查」按鈕（不受勾選影響，隨時可強制重查一次）
            chkAutoMonitor = new CheckBox
            {
                Left = 684, Top = 620, Width = 150, Height = 26, AutoSize = false,
                Text = I18n.T("chk_auto_monitor"),
                Checked = I18n.AutoCheck
            };
            chkAutoMonitor.CheckedChanged += delegate
            {
                I18n.AutoCheck = chkAutoMonitor.Checked;
                I18n.SaveSettings();
            };
            Controls.Add(chkAutoMonitor);
            btnRecheck = MakeButton(I18n.T("btn_recheck"), 988, 620, 120, 30);
            btnRecheck.Click += delegate { RefreshMonitorLamp(true); };
            Controls.Add(btnRecheck);

            // 当前版本＋手動檢查更新按鈕（右下區塊最底列；位置由 RelayoutRightBottom 錨定）
            lblVersion = new Label
            {
                Left = 684, Top = 692, Width = 280, Height = 30, AutoSize = false,
                Text = Tf("ver_label", Program.AppVersion),
                ForeColor = Color.DarkSlateGray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(lblVersion);
            btnCheckUpdate = MakeButton(I18n.T("btn_check_update"), 988, 692, 120, 30);
            btnCheckUpdate.Click += delegate { CheckUpdate(false); };
            Controls.Add(btnCheckUpdate);

            // 真實拉伸教學按鈕：開啟可翻頁的文字教學彈窗
            btnTutorial = MakeButton(I18n.T("btn_tutorial"), 684, 656, 424, 34);
            btnTutorial.Click += delegate { ShowTutorialDialog(); };
            Controls.Add(btnTutorial);

            txtLog = new TextBox
            {
                Left = 12, Top = 494, Width = 648, Height = 196,
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White, TabStop = false,
                Font = new Font(I18n.FontFamily(), 12.75F)
            };
            Controls.Add(txtLog);

            // 左右分界欄（可拖曳調整左右區塊寬度、有最小底線）：先於快照建立，一併納入基準版面
            _splitter = new Panel { Left = 672, Top = 0, Width = 24, Height = 700, Cursor = Cursors.SizeWE };
            _splitter.MouseDown += delegate { _splitDrag = true; _splitter.Capture = true; };
            _splitter.MouseMove += delegate (object snd, MouseEventArgs e)
            {
                if (!_splitDrag) return;
                double kx = ClientSize.Width / 1120.0;
                double b = e.X / kx;
                if (b < 672) b = 672;   // 左側最小底線
                if (b > 748) b = 748;   // 右側最小底線
                _splitXBase = b;
                ApplyLayout();
            };
            _splitter.MouseUp += delegate { _splitDrag = false; _splitter.Capture = false; };
            Controls.Add(_splitter);

            // 快照基準版面，再套用已保存的字體大小與目前視窗大小
            SnapshotLayout();
            ApplyLayout();
            Log("ui font size: " + I18n.FontSize.ToString("0.#") + "pt");

            // 主題：套用已保存的模式（含跟隨系統偵測）並更新三按鈕顯示
            ApplyTheme();
            UpdateThemeButtons();

            Shown += delegate
            {
                RefreshInfo(); CheckConfigWritable(); CheckInstalledReminder();
                if (I18n.AutoCheck) RefreshMonitorLamp(true);
                Log(I18n.T("msg_translation_note"));
                // 把各解析度「歷史偵測最高更新率」合併進快取（套用值低於歷史偵測時提醒用）
                MergeDetectedHzCache();
                // 數字框高度在 handle 建立後才定案：以實際 Height 把數字框在列帶內垂直置中
                CenterNumericsInBands();
                // 更新檢查：啟動時查一次＋之後每一小時查一次（自動模式：網路失敗靜默）
                _updateTimer = new System.Windows.Forms.Timer { Interval = 3600000 };
                _updateTimer.Tick += delegate { CheckUpdate(true); };
                _updateTimer.Start();
                CheckUpdate(true);
            };
            // 「跟隨系統」模式：視窗取得焦點時重新檢查系統主題，被變更就跟著換
            Activated += delegate
            {
                if (Theme.Mode == Theme.FollowSystem && Theme.IsDark() != _themeDarkApplied)
                {
                    ApplyTheme();
                    UpdateThemeButtons();
                }
                if (I18n.AutoCheck) RefreshMonitorLamp(false);   // 節流 3 秒：從裝置管理員切換監視器停用狀態後回到本窗，燈號自動更新（「自動檢查」關閉時不自動更新，可改按「重新檢查」）
            };
        }

        /// <summary>快照所有控制件的基準位置與字型（字體大小變更時按比例縮放用；含面板內的子控制件）。</summary>
        void SnapshotLayout()
        {
            _layout.Clear();
            foreach (Control c in Controls)
            {
                _layout.Add(new LayoutItem(c));
                foreach (Control cc in c.Controls) _layout.Add(new LayoutItem(cc));
            }
        }

        /// <summary>A-/A+：字體大小調整，級距 1pt、範圍 6~40pt（預設 12pt），存入設定檔；
        /// 所有文字與按鈕、框框、間距、行距一起按比例縮放。</summary>
        void ChangeFontSize(int dir)
        {
            double next = I18n.FontSize + dir * 1.0;
            if (next < I18n.FontSizeMin) next = I18n.FontSizeMin;
            if (next > I18n.FontSizeMax) next = I18n.FontSizeMax;
            if (System.Math.Abs(next - I18n.FontSize) < 0.01) return;
            I18n.SaveFontSize(next);
            ApplyLayout();
        }

        /// <summary>統一版面入口：字級純由設定驅動（6~40pt、預設 12pt）——
        /// 所有控制件字型＝基準設計字級×s（s＝FontSize／FontSizeBase）、表單字型＝設定值；
        /// 控制件座標／尺寸依視窗比例縮放（視窗處於最小尺寸時比例即等於 s，
        /// 亦即按鈕、框框、間距、行距隨字級一起變）；使用者放大視窗時仍等比填滿；
        /// 內容超過目前視窗時自動放大視窗，MinimumSize 隨字級比例。</summary>
        void ApplyLayout()
        {
            double s = I18n.FontSize / I18n.FontSizeBase;
            int needW = (int)System.Math.Round(1120 * s);
            int needH = (int)System.Math.Round(700 * s);
            if (ClientSize.Width < needW || ClientSize.Height < needH)
            {
                ClientSize = new Size(
                    System.Math.Max(ClientSize.Width, needW),
                    System.Math.Max(ClientSize.Height, needH));
            }
            MinimumSize = new Size(needW, needH);
            double kx = ClientSize.Width / 1120.0;
            double ky = ClientSize.Height / 700.0;
            Font = new Font(I18n.FontFamily(), (float)I18n.FontSize);
            foreach (LayoutItem item in _layout)
            {
                item.C.Bounds = new Rectangle(
                    (int)System.Math.Round(item.B.X * kx),
                    (int)System.Math.Round(item.B.Y * ky),
                    (int)System.Math.Round(item.B.Width * kx),
                    (int)System.Math.Round(item.B.Height * ky));
                item.C.Font = new Font(I18n.FontFamily(), (float)(item.F.Size * s));
            }
            PlaceSplitter();
            UpdateThemeButtons();   // 主題三按鈕的文字/粗體/高亮隨狀態而異，縮放後重設
            RelayoutLog();
            RelayoutRightBottom();
        }

        /// <summary>整數比例縮放 helper：基準像素×s 後四捨五入（對話框／教學頁幾何縮放用）。</summary>
        static int Scl(int v, double s)
        {
            return (int)System.Math.Round(v * s);
        }

        /// <summary>對話框一次性等比縮放：以構築時的版面／字型／視窗大小為基準，
        /// 全部乘上目前 UI 字級比例 s（各控制件 bounds 與字型大小、對話框字型與 ClientSize）；
        /// 於 ShowDialog 前呼叫一次。對話框每次顯示都是新建構的，故不需快照快取。</summary>
        internal static void ScaleDialog(Form dlg)
        {
            double s = I18n.FontSize / I18n.FontSizeBase;
            if (System.Math.Abs(s - 1.0) < 0.001) return;
            List<Control> all = new List<Control>();
            CollectControls(dlg.Controls, all);
            foreach (Control c in all)
            {
                c.Bounds = new Rectangle(
                    Scl(c.Bounds.X, s), Scl(c.Bounds.Y, s),
                    Scl(c.Bounds.Width, s), Scl(c.Bounds.Height, s));
                c.Font = new Font(c.Font.FontFamily, (float)(c.Font.Size * s));
            }
            dlg.Font = new Font(dlg.Font.FontFamily, (float)(dlg.Font.Size * s));
            dlg.ClientSize = new Size(Scl(dlg.ClientSize.Width, s), Scl(dlg.ClientSize.Height, s));
        }

        static void CollectControls(Control.ControlCollection cc, List<Control> into)
        {
            foreach (Control c in cc)
            {
                into.Add(c);
                CollectControls(c.Controls, into);
            }
        }

        /// <summary>左右分界欄：位置由 _splitXBase 決定、寬度為左右區塊中間的間隙，游標為水平雙箭頭。</summary>
        void PlaceSplitter()
        {
            if (_splitter == null) return;
            double kx = ClientSize.Width / 1120.0;
            int gw = (int)System.Math.Round(24 * kx);
            int x = (int)System.Math.Round(_splitXBase * kx);
            _splitter.Bounds = new Rectangle(x - gw / 2, 0, gw, ClientSize.Height);
        }

        /// <summary>記錄區永遠填滿左下剩餘空間（視窗調整大小或拖曳左右分界時跟著拉伸）。</summary>
        void RelayoutLog()
        {
            if (txtLog == null) return;
            double kx = ClientSize.Width / 1120.0;
            double ky = ClientSize.Height / 700.0;
            int splitX = (int)System.Math.Round(_splitXBase * kx);
            int left = (int)System.Math.Round(12 * kx);
            int top = (int)System.Math.Round(494 * ky);
            int w = splitX - left - (int)System.Math.Round(12 * kx);
            int h = ClientSize.Height - top - (int)System.Math.Round(10 * ky);
            if (w < 100) w = 100;
            if (h < 40) h = 40;
            txtLog.Bounds = new Rectangle(left, top, w, h);
        }

        /// <summary>右下區塊（版本列／教學按鈕／自動檢查＋重新檢查／黃紅燈說明列／燈號列）錨定視窗右下；
        /// 安裝提示欄拉伸填滿右側中段。黃紅燈說明列隱藏時，燈號列與按鈕組自動上移補位。
        /// 左邊界 rx 由左右分界（_splitXBase）決定、寬度 rw 由視窗剩餘寬度決定。</summary>
        void RelayoutRightBottom()
        {
            if (lblMonLamp == null || btnTutorial == null) return;
            double kx = ClientSize.Width / 1120.0;
            double ky = ClientSize.Height / 700.0;
            int rx = (int)System.Math.Round(_splitXBase * kx);
            int rw = ClientSize.Width - rx - (int)System.Math.Round(12 * kx);
            int bottom = ClientSize.Height - (int)System.Math.Round(10 * ky);

            // 最底：当前版本＋檢查更新按鈕
            int verY = bottom - (int)System.Math.Round(30 * ky);
            if (lblVersion != null)
                lblVersion.Bounds = new Rectangle(rx, verY, rw - (int)System.Math.Round(130 * kx), (int)System.Math.Round(30 * ky));
            if (btnCheckUpdate != null)
                btnCheckUpdate.Bounds = new Rectangle(rx + rw - (int)System.Math.Round(120 * kx), verY,
                    (int)System.Math.Round(120 * kx), (int)System.Math.Round(30 * ky));

            // 上一步：真實拉伸教學按鈕
            int tutY = verY - (int)System.Math.Round(6 * ky) - (int)System.Math.Round(34 * ky);
            btnTutorial.Bounds = new Rectangle(rx, tutY, rw, (int)System.Math.Round(34 * ky));

            // 上一步：自動檢查勾選框＋重新檢查按鈕
            int row3Y = tutY - (int)System.Math.Round(6 * ky) - (int)System.Math.Round(30 * ky);
            if (chkAutoMonitor != null)
                chkAutoMonitor.Bounds = new Rectangle(rx, row3Y + (int)System.Math.Round(2 * ky),
                    (int)System.Math.Round(150 * kx), (int)System.Math.Round(26 * ky));
            if (btnRecheck != null)
                btnRecheck.Bounds = new Rectangle(rx + rw - (int)System.Math.Round(120 * kx), row3Y,
                    (int)System.Math.Round(120 * kx), (int)System.Math.Round(30 * ky));

            // 再上：黃紅燈說明列（可見時才留空間）
            int above = row3Y - (int)System.Math.Round(6 * ky);
            if (lblMonHowto != null && lblMonHowto.Visible)
            {
                int howtoH = (int)System.Math.Round(46 * ky);
                lblMonHowto.Bounds = new Rectangle(rx, above - howtoH, rw, howtoH);
                above -= howtoH + (int)System.Math.Round(6 * ky);
            }

            // 最上：燈號＋狀態文字
            int lampY = above - (int)System.Math.Round(28 * ky);
            lblMonLamp.Bounds = new Rectangle(rx, lampY, (int)System.Math.Round(26 * kx), (int)System.Math.Round(28 * ky));
            if (lblMonStatus != null)
                lblMonStatus.Bounds = new Rectangle(rx + (int)System.Math.Round(32 * kx),
                    lampY,
                    rw - (int)System.Math.Round(32 * kx), (int)System.Math.Round(28 * ky));

            // 安裝提示欄：從右上區塊下方拉伸到燈號列上方
            if (lblInstallHint != null)
            {
                int hintY = (int)System.Math.Round(136 * ky);
                int hintH = lampY - (int)System.Math.Round(10 * ky) - hintY;
                if (hintH < 60) hintH = 60;
                lblInstallHint.Bounds = new Rectangle(rx, hintY, rw, hintH);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyLayout();
        }

        /// <summary>關閉時寫入所有使用者選項（語言／字型大小／深淺色／自動檢查／手動更新率等）。</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            I18n.SaveSettings();
            base.OnFormClosing(e);
        }

        /// <summary>--selftest-layout 用：把視窗設為 1.5 倍後驗證控制件座標隨視窗比例縮放、
        /// 字型純由設定字級驅動（不隨視窗比例漂移）與分界欄位置。</summary>
        internal string SelfTestLayoutReport()
        {
            StringBuilder sb = new StringBuilder();
            ClientSize = new Size(1680, 1050);
            ApplyLayout();
            double kx = ClientSize.Width / 1120.0;
            double ky = ClientSize.Height / 700.0;
            Rectangle expBtn = new Rectangle(
                (int)System.Math.Round(684 * kx), (int)System.Math.Round(96 * ky),
                (int)System.Math.Round(424 * kx), (int)System.Math.Round(34 * ky));
            sb.AppendLine("btnInstall bounds " + btnInstall.Bounds + " expect " + expBtn +
                (btnInstall.Bounds == expBtn ? " PASS" : " FAIL"));
            double fsExp = I18n.FontSize;   // 字級純由設定驅動：不隨視窗比例漂移
            sb.AppendLine("btnInstall font " + btnInstall.Font.Size + " expect " + fsExp +
                (System.Math.Abs(btnInstall.Font.Size - fsExp) < 0.01 ? " PASS" : " FAIL"));
            int gw = (int)System.Math.Round(24 * kx);
            Rectangle expSplit = new Rectangle((int)System.Math.Round(684 * kx) - gw / 2, 0, gw, ClientSize.Height);
            sb.AppendLine("splitter " + _splitter.Bounds + " expect " + expSplit +
                (_splitter.Bounds == expSplit ? " PASS" : " FAIL"));
            // 分界拖曳底線：基準座標夹在 672~748
            sb.AppendLine("splitXBase " + _splitXBase + (_splitXBase >= 672 && _splitXBase <= 748 ? " PASS" : " FAIL"));
            return sb.ToString();
        }

        /// <summary>更新檢查入口：背景抓 GitHub 最新 Release tag，回 UI 執行緒處理結果（防重入）。</summary>
        void CheckUpdate(bool auto)
        {
            if (_updateChecking) return;
            _updateChecking = true;
            bool isAuto = auto;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string tag = Program.FetchLatestReleaseTag();
                try
                {
                    if (IsHandleCreated && !IsDisposed)
                        BeginInvoke(new Action(delegate
                        {
                            _updateChecking = false;
                            ShowUpdateResult(tag, isAuto);
                        }));
                    else
                        _updateChecking = false;
                }
                catch
                {
                    _updateChecking = false;
                }
            });
        }

        /// <summary>更新檢查結果處理：有新版本且未被跳過→彈窗（含跳過勾勾）；相同或較舊→手動彈「已最新」、自動靜默；抓取失敗→手動彈失敗提示。</summary>
        void ShowUpdateResult(string tag, bool auto)
        {
            Version remote = Program.ParseVersion(tag);
            Version mine = Program.ParseVersion(Program.AppVersion);
            if (remote == null)
            {
                Program.FileLog("ERROR", "update check: fetch failed (no latest release tag)");
                if (!auto) ShowUpdateDialog(I18n.T("upd_fail"), null, false);
                return;
            }
            if (Program.CompareVersion(remote, mine) <= 0)
            {
                Program.FileLog("INFO", "update check: already latest v" + Program.AppVersion);
                if (!auto) ShowUpdateDialog(string.Format(I18n.T("upd_uptodate"), Program.AppVersion), null, false);
                return;
            }
            string rv = tag.Trim().TrimStart('v', 'V');
            if (string.Equals(rv, I18n.SkipVersion, StringComparison.OrdinalIgnoreCase))
            {
                Program.FileLog("INFO", "update check: new version v" + rv + " skipped by user");
                return;
            }
            Program.FileLog("INFO", "update check: new version available v" + rv);
            ShowUpdateDialog(string.Format(I18n.T("upd_avail"), rv, Program.AppVersion), rv, true);
        }

        /// <summary>更新通知彈窗：訊息＋（有新版本時）「不再提醒(跳過)此版本」勾勾＋[前往下載]/[關閉]；勾勾後按任一粒鈕都會記錄被跳過的版本號。</summary>
        void ShowUpdateDialog(string msg, string skipTag, bool withSkip)
        {
            Form dlg = new Form
            {
                Text = I18n.T("upd_title"),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false,
                MinimizeBox = false,
                MaximizeBox = false,
                Font = new Font(I18n.FontFamily(), 12F)
            };
            int w = 560;
            Label lbl = new Label { Left = 20, Top = 16, Width = w - 40, Height = 72, Text = msg };
            dlg.Controls.Add(lbl);
            CheckBox chk = null;
            int btnY = 16 + 72 + 8;
            if (withSkip)
            {
                chk = new CheckBox { Left = 20, Top = btnY, Width = w - 40, Height = 26, Text = I18n.T("upd_skip") };
                dlg.Controls.Add(chk);
                btnY += 26 + 8;
            }
            else btnY += 8;
            Button close = new Button { Left = w - 160, Top = btnY, Width = 120, Height = 34, Text = I18n.T("upd_close") };
            close.DialogResult = DialogResult.OK;
            dlg.Controls.Add(close);
            dlg.AcceptButton = close;
            if (withSkip)
            {
                Button go = new Button { Left = w - 160 - 8 - 120, Top = btnY, Width = 120, Height = 34, Text = I18n.T("upd_go") };
                dlg.Controls.Add(go);
                go.Click += delegate
                {
                    if (chk != null && chk.Checked && !string.IsNullOrEmpty(skipTag))
                    {
                        I18n.SkipVersion = skipTag;
                        I18n.SaveSettings();
                    }
                    dlg.Close();
                    try { Process.Start(Program.RepoUrl + "/releases/tag/" + skipTag); } catch { }
                };
            }
            close.Click += delegate
            {
                if (chk != null && chk.Checked && !string.IsNullOrEmpty(skipTag))
                {
                    I18n.SkipVersion = skipTag;
                    I18n.SaveSettings();
                }
            };
            dlg.ClientSize = new Size(w, btnY + 34 + 14);
            ScaleDialog(dlg);
            dlg.ShowDialog(this);
        }

        /// <summary>全表單套用深淺色（淺色模式還原原本設計配色）。</summary>
        void ApplyTheme()
        {
            bool dark = Theme.IsDark();
            _themeDarkApplied = dark;
            BackColor = dark ? Theme.FormBack : SystemColors.Control;
            ForeColor = dark ? Theme.FormFore : SystemColors.ControlText;
            if (_splitter != null) _splitter.BackColor = BackColor;

            // 所有按鈕（解析度、自訂、安裝、加入、a/A、主題）
            foreach (Control c in Controls)
            {
                Button b = c as Button;
                if (b == null) continue;
                if (dark) { b.BackColor = Theme.CtrlBack; b.ForeColor = Theme.FormFore; }
                else { b.ResetBackColor(); b.ResetForeColor(); }
            }
            // 自訂位置按鈕文字色（空=灰 / 有值=綠）個別設定
            for (int i = 0; i < customSlots.Length; i++)
            {
                if (customSlots[i] == null) continue;
                customSlots[i].ForeColor = store.IsEmpty(i)
                    ? (dark ? Theme.SlotEmptyFore : Color.Gray)
                    : (dark ? Theme.SlotOkFore : Color.DarkGreen);
                // 右鍵選單底色
                if (customSlots[i].ContextMenuStrip != null)
                {
                    if (dark) customSlots[i].ContextMenuStrip.BackColor = Theme.MenuBack;
                    else customSlots[i].ContextMenuStrip.ResetBackColor();
                }
            }

            if (lblInfo != null) lblInfo.ForeColor = dark ? Theme.InfoFore : Color.DarkBlue;
            for (int i = 0; i < rowLabels.Length; i++)
                if (rowLabels[i] != null) rowLabels[i].ForeColor = dark ? Theme.MutedFore : Color.DarkSlateGray;
            if (lblLang != null) lblLang.ForeColor = dark ? Theme.MutedFore : Color.Gray;
            if (lblHintRightClick != null) lblHintRightClick.ForeColor = dark ? Theme.MutedFore : Color.Gray;
            if (lblRedDesc != null) lblRedDesc.ForeColor = dark ? Theme.RedFore : Color.Red;
            if (lblInstallHint != null) lblInstallHint.ForeColor = dark ? Theme.MutedFore : Color.DarkSlateGray;
            if (lblMonStatus != null) lblMonStatus.ForeColor = dark ? Theme.MutedFore : Color.DarkSlateGray;
            if (lblVersion != null) lblVersion.ForeColor = dark ? Theme.LampGreenDark : Theme.LampGreenLight;
            if (lblMonHowto != null) lblMonHowto.ForeColor = dark ? Theme.MutedFore : Color.DarkSlateGray;
            UpdateMonitorLampVisual();   // 深淺色切換時重上色燈號（不重新查詢 WMI）

            if (chkManual != null)
            {
                if (dark) { chkManual.BackColor = Theme.FormBack; chkManual.ForeColor = Theme.FormFore; }
                else { chkManual.ResetBackColor(); chkManual.ResetForeColor(); }
            }
            if (chkAutoMonitor != null)
            {
                if (dark) { chkAutoMonitor.BackColor = Theme.FormBack; chkAutoMonitor.ForeColor = Theme.FormFore; }
                else { chkAutoMonitor.ResetBackColor(); chkAutoMonitor.ResetForeColor(); }
            }
            if (pnlTheme != null) pnlTheme.BackColor = dark ? Theme.FormBack : SystemColors.Control;
            StyleInput(dark, numW);
            StyleInput(dark, numH);
            StyleInput(dark, numHz);
            if (cmbLang != null)
            {
                if (dark) { cmbLang.BackColor = Theme.CtrlBack; cmbLang.ForeColor = Theme.FormFore; }
                else { cmbLang.ResetBackColor(); cmbLang.ResetForeColor(); }
            }
            if (txtLog != null)
            {
                txtLog.BackColor = dark ? Theme.LogBack : Color.White;
                txtLog.ForeColor = dark ? Theme.LogFore : Color.Black;
            }
            // 右鍵選單項目文字/底色
            foreach (ToolStripMenuItem mi in slotMenuItems)
            {
                if (mi == null) continue;
                mi.BackColor = dark ? Theme.MenuBack : Color.Empty;
                mi.ForeColor = dark ? Theme.MenuFore : Color.Empty;
            }
        }

        static void StyleInput(bool dark, NumericUpDown n)
        {
            if (n == null) return;
            if (dark) { n.BackColor = Theme.CtrlBack; n.ForeColor = Theme.FormFore; }
            else { n.ResetBackColor(); n.ResetForeColor(); }
        }

        /// <summary>主題三按鈕顯示：皆為文字標籤；目前模式的按鈕以粗體＋高亮底色標示（深淺色各一種）。</summary>
        void UpdateThemeButtons()
        {
            if (btnThemeFollow == null) return;
            bool dark = Theme.IsDark();
            Button[] btns = new Button[] { btnThemeFollow, btnThemeLight, btnThemeDark };
            int[] modes = new int[] { Theme.FollowSystem, Theme.Light, Theme.Dark };
            string[] keys = new string[] { "theme_follow", "theme_light", "theme_dark" };
            Font baseF = new Font(I18n.FontFamily(), (float)I18n.FontSize);
            for (int i = 0; i < btns.Length; i++)
            {
                btns[i].Text = I18n.T(keys[i]);
                bool active = Theme.Mode == modes[i];
                btns[i].Font = active ? new Font(baseF, FontStyle.Bold) : baseF;
                if (dark) btns[i].ForeColor = Theme.FormFore;
                else btns[i].ResetForeColor();
                if (active) btns[i].BackColor = dark ? Theme.ActiveBackDark : Theme.ActiveBackLight;
                else if (dark) btns[i].BackColor = Theme.CtrlBack;
                else btns[i].ResetBackColor();
            }
        }

        /// <summary>設定主題模式並立即更新（存檔 → 全窗重新套色 → 三按鈕高亮重設）。</summary>
        void SetThemeMode(int mode)
        {
            Theme.Mode = mode;   // setter 直接寫入 I18n.ThemeMode
            I18n.SaveSettings();
            ApplyTheme();
            UpdateThemeButtons();
        }

        /// <summary>取翻譯并把 {SHORTCUT} 占位符換成目前語言的捷徑名稱。</summary>
        static string Tt(string key)
        {
            return I18n.T(key).Replace("{SHORTCUT}", I18n.T("shortcut_name"));
        }

        static string Tf(string key, params object[] args)
        {
            // 先換掉 {SHORTCUT} 再 Format：順序反了的話，字串模板裡的 {SHORTCUT}
            // 會被 string.Format 視為無效格式項而拋 FormatException（輸入字串格式不正確）
            string s = I18n.T(key).Replace("{SHORTCUT}", I18n.T("shortcut_name"));
            return string.Format(s, args);
        }

        void AddRow(int y, int labelIndex, string[] texts, int[][] res)
        {
            rowLabels[labelIndex] = MakeRowLabel(y, RowLabelKeys[labelIndex]);
            for (int i = 0; i < texts.Length; i++)
            {
                int w = res[i][0], h = res[i][1];
                Button b = MakeButton(texts[i], BtnX + i * (BtnW + BtnGap), y, BtnW, BtnH);
                b.Click += delegate { DoApply(w, h); };
                Controls.Add(b);
            }
        }

        Label MakeRowLabel(int y, string key)
        {
            return MakeRowLabel(y, key, BtnH);
        }

        Label MakeRowLabel(int y, string key, int band)
        {
            Label l = new Label
            {
                Left = RowLabelX, Top = y, Width = 84, Height = band, AutoSize = false,
                Text = I18n.T(key), ForeColor = Color.DarkSlateGray,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(l);
            return l;
        }

        Button MakeButton(string text, int x, int y, int w, int h)
        {
            return new Button { Text = text, Left = x, Top = y, Width = w, Height = h };
        }

        NumericUpDown MakeNumeric(int x, int y, int w, int max, int min, int val)
        {
            return new NumericUpDown
            {
                Left = x, Top = y, Width = w,
                Minimum = min, Maximum = max, Value = val
            };
        }
        /// <summary>切換語言後：重設所有含文字的控件（解析度按鈕與 Hz 等中性文字不動）。</summary>
        void ApplyLanguage()
        {
            Text = I18n.T("app_title");
            // 切換語系時，UI 字型家族跟著換（中文/英文→正黑體、日文→Meiryo、韓文→Malgun）
            Font = new Font(I18n.FontFamily(), (float)I18n.FontSize);
            for (int i = 0; i < rowLabels.Length; i++)
            {
                if (rowLabels[i] != null) rowLabels[i].Text = I18n.T(RowLabelKeys[i]);
            }
            for (int i = 0; i < slotMenuItems.Length; i++)
            {
                if (slotMenuItems[i] != null) slotMenuItems[i].Text = I18n.T("menu_clear_slot");
            }
            if (lblLang != null) lblLang.Text = I18n.T("lang_label");
            if (btnAdd != null) btnAdd.Text = I18n.T("btn_add_custom");
            if (btnInstall != null) btnInstall.Text = I18n.T("btn_install");
            if (chkManual != null) chkManual.Text = I18n.T("chk_manual");
            if (lblVersion != null) lblVersion.Text = Tf("ver_label", Program.AppVersion);
            if (lblHintRightClick != null) lblHintRightClick.Text = I18n.T("hint_right_click");
            if (lblInstallHint != null) lblInstallHint.Text = Tt("install_hint");
            if (lblRedDesc != null) lblRedDesc.Text = I18n.T("red_desc");
            if (btnTutorial != null) btnTutorial.Text = I18n.T("btn_tutorial");
            if (chkAutoMonitor != null) chkAutoMonitor.Text = I18n.T("chk_auto_monitor");
            if (btnRecheck != null) btnRecheck.Text = I18n.T("btn_recheck");
            if (lblMonHowto != null) lblMonHowto.Text = I18n.T("mon_disable_howto");
            RefreshMonitorLamp(true);   // 燈號狀態文字隨新語言更新
            // 記錄區字型家族跟隨語言（大小隨目前字級比例）
            if (txtLog != null)
                txtLog.Font = new Font(I18n.FontFamily(), 12.75F * (float)(I18n.FontSize / I18n.FontSizeBase));
            UpdateThemeButtons();
            ApplyLayout();   // 切換語系後字型家族隨語言改變：以基準快照重設所有控制件的字型家族／大小
            // 語言選單停在目前語系
            List<string> codes = new List<string>(I18n.Codes);
            int idx = codes.IndexOf(I18n.Code);
            if (idx >= 0) cmbLang.SelectedIndex = idx;
            RefreshCustomSlots();
            RefreshInfo();
            // 語言切換後：若已安裝，把開始選單裡的捷徑名稱改成新語言版本
            RenameInstalledShortcut();
        }

        void DoApply(int w, int h)
        {
            string msg;
            int code = Program.ApplyResolution(w, h, chkManual.Checked, (int)numHz.Value, out msg);
            Log(msg);
            if (code != 0)
                Program.FileLog("ERROR", string.Format("apply {0}x{1} failed, code={2}", w, h, code));
            RefreshInfo();
            // 更新率提醒：成功切換後讀回實際套用更新率，與該解析度歷史偵測比較，偏低則彈窗提醒；
            // 失敗時也給出排查方向（自訂解析度／CVT-RB 計時／手動更新率／各解析度差異）
            if (code == 0 || code == -1)
            {
                DisplayHelper.DEVMODE cur;
                if (DisplayHelper.GetCurrent(DisplayHelper.GetPrimaryDeviceName(), out cur))
                {
                    int cached = DetHzStore.Get(w, h);
                    int actual = cur.dmDisplayFrequency;
                    if (cached > 0 && actual > 0 && actual < cached)
                        ShowHzHintDialog(string.Format(I18n.T("rem_hz_short"), cached, actual));
                }
            }
            else
            {
                ShowHzHintDialog(msg + "\r\n" + I18n.T("rem_hz_tip"));
            }
        }

        /// <summary>更新率提醒對話框：情況說明＋排查建議；顯示 1 秒後自動關閉（不需使用者點擊），
        /// 內容同時寫入檔案 log，關閉後仍可隨時查閱。</summary>
        void ShowHzHintDialog(string body)
        {
            Program.FileLog("WARN", body);
            Form dlg = new Form
            {
                Text = I18n.T("rem_hz_title"),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false,
                MinimizeBox = false,
                MaximizeBox = false,
                Font = new Font(I18n.FontFamily(), 12F)
            };
            Label lbl = new Label { Left = 20, Top = 16, Width = 560, Height = 240, Text = body };
            dlg.Controls.Add(lbl);
            Button ok = new Button { Left = 240, Top = 264, Width = 120, Height = 34, Text = I18n.T("btn_ok") };
            ok.DialogResult = DialogResult.OK;
            dlg.Controls.Add(ok);
            dlg.AcceptButton = ok;
            dlg.ClientSize = new Size(600, 264 + 34 + 14);
            ScaleDialog(dlg);
            // 1 秒自動關閉；[確定] 鈕仍可按來提前關閉
            System.Windows.Forms.Timer autoClose = new System.Windows.Forms.Timer();
            autoClose.Interval = 1000;
            autoClose.Tick += delegate
            {
                autoClose.Stop();
                if (!dlg.IsDisposed) dlg.Close();
            };
            dlg.Shown += delegate { autoClose.Start(); };
            dlg.ShowDialog(this);
            autoClose.Stop();
            autoClose.Dispose();
        }

        /// <summary>列舉一次所有模式，把各解析度的最高更新率合併進 DetHzStore（只取較大值、保留歷史）。</summary>
        void MergeDetectedHzCache()
        {
            try
            {
                string dev = DisplayHelper.GetPrimaryDeviceName();
                List<DisplayHelper.DEVMODE> modes = DisplayHelper.EnumModes(dev);
                foreach (DisplayHelper.DEVMODE m in modes)
                {
                    if ((m.dmDisplayFlags & DisplayHelper.DM_INTERLACED) != 0) continue;
                    if (m.dmDisplayFrequency <= 0) continue;
                    DetHzStore.Merge(m.dmPelsWidth, m.dmPelsHeight, m.dmDisplayFrequency);
                }
                DetHzStore.Save();
            }
            catch
            {
            }
        }

        /// <summary>數字框（寬/高/Hz）在 handle 建立、字型定案後以實際 Height 在列帶內垂直置中，並回寫版面快照。</summary>
        void CenterNumericsInBands()
        {
            CenterNumericInBand(numW, 280, 34);
            CenterNumericInBand(numH, 280, 34);
            CenterNumericInBand(numHz, 322, 30);
        }

        void CenterNumericInBand(NumericUpDown n, int bandY, int band)
        {
            if (n == null) return;
            n.Top = bandY + (band - n.Height) / 2;
            foreach (LayoutItem item in _layout)
            {
                if (item.C != n) continue;
                item.B = new Rectangle(item.B.X, n.Top, item.B.Width, n.Height);
            }
        }

        /// <summary>一鍵安裝：把 exe + 自訂設定檔複製到「文件\Val-TrueRes」，並在使用者開始選單建立「.Val拉伸工具」捷徑（無需管理員權限）。</summary>
        void InstallToStartMenu()
        {
            string step = I18n.T("step_init");
            try
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(docs)) { Log(I18n.T("install_nodocs")); return; }
                string targetDir = System.IO.Path.Combine(docs, "Val-TrueRes");

                step = string.Format(I18n.T("step_dir"), targetDir);
                System.IO.Directory.CreateDirectory(targetDir);

                step = I18n.T("step_copy_exe");
                string srcExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string dstExe = System.IO.Path.Combine(targetDir, "TrueRes.exe");
                System.IO.File.Copy(srcExe, dstExe, true);

                step = I18n.T("step_copy_json");
                string srcJson = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "save_custom_res.json");
                if (System.IO.File.Exists(srcJson))
                    System.IO.File.Copy(srcJson, System.IO.Path.Combine(targetDir, "save_custom_res.json"), true);

                step = Tt("step_shortcut");
                string lnkDir = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
                string lnkPath = System.IO.Path.Combine(lnkDir, I18n.T("shortcut_name") + ".lnk");
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(t);
                dynamic lnk = shell.CreateShortcut(lnkPath);
                lnk.TargetPath = dstExe;
                lnk.WorkingDirectory = targetDir;
                lnk.Description = "VAL TrueRes";
                lnk.Save();
                Marshal.ReleaseComObject(lnk);
                Marshal.ReleaseComObject(shell);

                Log(Tf("install_ok", targetDir));
            }
            catch (UnauthorizedAccessException)
            {
                Log(string.Format(I18n.T("install_deny"), step));
            }
            catch (Exception ex)
            {
                Log(string.Format(I18n.T("install_fail"), step, ex.Message));
            }
        }

        /// <summary>語言切換後：若開始選單已存在捷徑（已安裝過），把它改名為目前語言的捷徑名稱。</summary>
        void RenameInstalledShortcut()
        {
            try
            {
                string lnkDir = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
                if (!System.IO.Directory.Exists(lnkDir)) return;

                string currentName = I18n.T("shortcut_name");
                string currentPath = System.IO.Path.Combine(lnkDir, currentName + ".lnk");

                // 找其他語言名稱的舊捷徑
                string oldPath = null;
                foreach (string code in I18n.Codes)
                {
                    string n = I18n.TFor(code, "shortcut_name") + ".lnk";
                    if (n == currentName + ".lnk") continue;
                    string p = System.IO.Path.Combine(lnkDir, n);
                    if (System.IO.File.Exists(p)) { oldPath = p; break; }
                }
                if (oldPath == null) return; // 未安裝、或名稱已是目前語言 → 不動

                // 讀取舊捷徑標的，用新名稱重建後刪除舊檔
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(t);
                dynamic oldLnk = shell.CreateShortcut(oldPath);
                string target = oldLnk.TargetPath;
                string workdir = oldLnk.WorkingDirectory;
                string desc = oldLnk.Description;
                Marshal.ReleaseComObject(oldLnk);

                if (System.IO.File.Exists(currentPath)) System.IO.File.Delete(currentPath);
                dynamic newLnk = shell.CreateShortcut(currentPath);
                newLnk.TargetPath = target;
                if (!string.IsNullOrEmpty(workdir)) newLnk.WorkingDirectory = workdir;
                if (!string.IsNullOrEmpty(desc)) newLnk.Description = desc;
                newLnk.Save();
                Marshal.ReleaseComObject(newLnk);
                Marshal.ReleaseComObject(shell);

                System.IO.File.Delete(oldPath);
                Log(Tf("msg_shortcut_renamed", currentName));
            }
            catch (Exception ex)
            {
                Log(string.Format(I18n.T("msg_shortcut_rename_failed"), ex.Message));
            }
        }
        /// <summary>
        /// 開機檢查：只有「文件\Val-TrueRes」資料夾完全不存在時，
        /// 才連彈兩個提醒對話框，說明安裝的作用與未來開啟方式；按「我知道了」後才繼續使用。
        /// （資料夾存在但裡面找不到 exe 時不彈）
        /// </summary>
        void CheckInstalledReminder()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string targetDir = string.IsNullOrEmpty(docs) ? null : System.IO.Path.Combine(docs, "Val-TrueRes");
            if (targetDir != null && System.IO.Directory.Exists(targetDir))
            {
                Log(string.Format(I18n.T("remind_log_ok"), targetDir));
                return;
            }
            Log(string.Format(I18n.T("remind_log_check"), targetDir ?? "(Documents)"));
            string exeName = System.Reflection.Assembly.GetExecutingAssembly().GetName().Name + ".exe";
            try
            {
                ShowReminderDialog(targetDir ?? "(Documents)", exeName, 1);
                ShowReminderDialog(targetDir ?? "(Documents)", exeName, 2);
            }
            catch (Exception ex)
            {
                Log(string.Format(I18n.T("msg_reminder_failed"), ex.Message));
            }
        }

        /// <summary>單一提醒對話框：無關閉按鈕，只能按「我知道了」才能繼續。</summary>
        void ShowReminderDialog(string targetDir, string exeName, int which)
        {
            Program.FileLog("INFO", "reminder dialog shown: which=" + which);
            Form dlg = new Form();
            dlg.Text = which == 1 ? I18n.T("remind_title1") : I18n.T("remind_title2");
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.ControlBox = false;          // 拿掉右上角 X，只能按按鈕關閉
            dlg.MinimizeBox = false;
            dlg.MaximizeBox = false;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.ShowInTaskbar = false;
            dlg.Font = new Font(I18n.FontFamily(), 12F);

            Label lbl = new Label
            {
                Left = 16, Top = 12, Width = 588, Height = 280, AutoSize = false,
                Text = Tf("remind_body", targetDir, exeName, which.ToString()),
                ForeColor = Color.DarkBlue
            };
            dlg.Controls.Add(lbl);

            // 量測文字在 588px 寬度下的實際高度，自動調整對話框高度（日/韓文長文也不截斷）
            Size pref = TextRenderer.MeasureText(lbl.Text, lbl.Font, new Size(588, 0),
                TextFormatFlags.WordBreak);
            int dlgH = 12 + pref.Height + 6 + 13 + 40 + 12;
            lbl.Height = pref.Height;
            dlg.ClientSize = new Size(620, dlgH);

            Button ok = new Button { Text = I18n.T("btn_ok"), Left = 250, Top = dlgH - 52, Width = 120, Height = 40 };
            ok.DialogResult = DialogResult.OK;
            dlg.Controls.Add(ok);
            dlg.AcceptButton = ok;
            Theme.ApplyToDialog(dlg);
            ScaleDialog(dlg);
            dlg.ShowDialog(this);
        }

        /// <summary>教學頁數（四語系一致：tut_p1_title/body ... tut_p8_title/body）。</summary>
        const int TutPageCount = 8;

        /// <summary>重新查詢監視器停用狀態並更新燈號（force=false 時節流：最多每 3 秒查一次）。</summary>
        void RefreshMonitorLamp(bool force)
        {
            if (lblMonLamp == null) return;
            if (!force && Environment.TickCount - _monLastCheck < 3000) return;
            _monLastCheck = Environment.TickCount;
            MonitorCheck.Refresh();
            UpdateMonitorLampVisual();
        }

        /// <summary>依 MonitorCheck.State 設定燈號顏色、狀態文字與說明列可見性（不重新查詢）。</summary>
        void UpdateMonitorLampVisual()
        {
            if (lblMonLamp == null || lblMonStatus == null || lblMonHowto == null) return;
            bool dark = Theme.IsDark();
            Color lamp;
            string text;
            bool showHowto = false;
            switch (MonitorCheck.State)
            {
                case MonitorCheck.StateGreen:
                    lamp = dark ? Theme.LampGreenDark : Theme.LampGreenLight;
                    text = Tf("mon_all_disabled", MonitorCheck.DisabledCount.ToString(), MonitorCheck.TotalCount.ToString());
                    break;
                case MonitorCheck.StateYellow:
                    lamp = dark ? Theme.LampYellowDark : Theme.LampYellowLight;
                    text = Tf("mon_some_disabled", MonitorCheck.DisabledCount.ToString(), MonitorCheck.TotalCount.ToString());
                    showHowto = true;
                    break;
                case MonitorCheck.StateRed:
                    lamp = dark ? Theme.LampRedDark : Theme.LampRedLight;
                    text = Tf("mon_none_disabled", MonitorCheck.DisabledCount.ToString(), MonitorCheck.TotalCount.ToString());
                    showHowto = true;
                    break;
                default:
                    lamp = Theme.LampGray;
                    text = MonitorCheck.LastError != null
                        ? I18n.T("mon_check_error")
                        : I18n.T("mon_none_found");
                    break;
            }
            lblMonLamp.ForeColor = lamp;
            lblMonStatus.ForeColor = dark ? Theme.MutedFore : Color.DarkSlateGray;
            lblMonStatus.Text = text;
            lblMonHowto.Visible = showHowto;
            RelayoutRightBottom();   // 說明列可見性改變後，右下區塊重新錨定底部
        }

        /// <summary>真實拉伸教學彈窗：可翻頁的文字教學（內容整理自 x3Nyan 兩部中文教學影片），
        /// 每頁自動量測高度調整視窗大小；Enter＝下一頁（末頁＝關閉）。
        /// 本文中的 http(s) 連結以 LinkLabel 算繪成可點擊超連結（以系統預設瀏覽器開啟）。</summary>
        void ShowTutorialDialog()
        {
            Form dlg = new Form();
            dlg.Text = I18n.T("tut_title");
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MinimizeBox = false;
            dlg.MaximizeBox = false;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.ShowInTaskbar = false;
            dlg.Font = new Font(I18n.FontFamily(), (float)I18n.FontSize);
            // 幾何隨 UI 字級比例縮放（字型本身已是設定 pt 值，不再乘 s）
            double s = I18n.FontSize / I18n.FontSizeBase;
            dlg.ClientSize = new Size(Scl(620, s), Scl(480, s));

            Font baseF = dlg.Font;
            Label lblTitle = new Label
            {
                Left = Scl(16, s), Top = Scl(12, s), Width = Scl(588, s), Height = Scl(30, s), AutoSize = false,
                Font = new Font(baseF, FontStyle.Bold),
                ForeColor = Theme.IsDark() ? Theme.InfoFore : Color.DarkBlue
            };
            dlg.Controls.Add(lblTitle);

            Label lblPage = new Label
            {
                Left = Scl(146, s), Top = 0, Width = Scl(180, s), Height = Scl(38, s), AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.IsDark() ? Theme.MutedFore : Color.Gray
            };
            Button btnPrev = MakeButton(I18n.T("tut_prev"), Scl(16, s), 0, Scl(110, s), Scl(38, s));
            Button btnNext = MakeButton(I18n.T("tut_next"), Scl(346, s), 0, Scl(110, s), Scl(38, s));
            Button btnClose = MakeButton(I18n.T("tut_close"), Scl(476, s), 0, Scl(128, s), Scl(38, s));
            dlg.Controls.Add(lblPage);
            dlg.Controls.Add(btnPrev);
            dlg.Controls.Add(btnNext);
            dlg.Controls.Add(btnClose);

            // 主題先套到標題/按鈕（此時還沒有本文段落），段落標籤之後自行上色
            Theme.ApplyToDialog(dlg);
            lblTitle.ForeColor = Theme.IsDark() ? Theme.InfoFore : Color.DarkBlue;
            lblPage.ForeColor = Theme.IsDark() ? Theme.MutedFore : Color.Gray;

            Font warnFont = new Font(baseF, FontStyle.Bold);
            Color warnFore = Theme.IsDark() ? Theme.RedFore : Color.Red;
            Color bodyFore = Theme.IsDark() ? Theme.FormFore : SystemColors.ControlText;
            List<Label> segLabels = new List<Label>();

            int[] cur = new int[] { 0 };
            Action<int> showPage = null;
            showPage = delegate(int i)
            {
                if (i < 0) i = 0;
                if (i > TutPageCount - 1) i = TutPageCount - 1;
                cur[0] = i;
                string key = "tut_p" + (i + 1).ToString();
                lblTitle.Text = I18n.T(key + "_title");
                // 移除上一頁的本文段落
                foreach (Label sl in segLabels) dlg.Controls.Remove(sl);
                segLabels.Clear();
                // 解析本文：以「!!」開行的列為紅字粗體警告，其餘為一般文字；連續同類型列併成一個段落
                string[] lines = I18n.T(key + "_body").Split('\n');
                Size tsize = TextRenderer.MeasureText(lblTitle.Text, lblTitle.Font,
                    new Size(Scl(588, s), 0), TextFormatFlags.WordBreak);
                lblTitle.Height = tsize.Height;
                int top = Scl(12, s) + tsize.Height + Scl(8, s);
                int li = 0;
                while (li < lines.Length)
                {
                    bool warn = lines[li].StartsWith("!!");
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    while (li < lines.Length && lines[li].StartsWith("!!") == warn)
                    {
                        string ln = lines[li];
                        if (warn) ln = ln.Substring(2).TrimStart();
                        if (sb.Length > 0) sb.Append("\n");
                        sb.Append(ln);
                        li++;
                    }
                    string seg = sb.ToString();
                    Size bsize = TextRenderer.MeasureText(seg, warn ? warnFont : baseF,
                        new Size(Scl(588, s), 0), TextFormatFlags.WordBreak);
                    // 用 LinkLabel 取代 Label：把本文中的 http(s) 連結變成可點擊超連結
                    LinkLabel sl = new LinkLabel
                    {
                        Left = Scl(16, s), Top = top, Width = Scl(588, s), Height = bsize.Height, AutoSize = false,
                        Text = seg,
                        Font = warn ? warnFont : baseF,
                        ForeColor = warn ? warnFore : bodyFore,
                        LinkColor = warn ? warnFore : (Theme.IsDark() ? Theme.InfoFore : Color.FromArgb(0, 102, 204))
                    };
                    MatchCollection urlMatches = Regex.Matches(seg, @"https?://[A-Za-z0-9\-._~:/?#\[\]@!$&'()*+,;=%]+");
                    foreach (Match m in urlMatches)
                    {
                        string url = m.Value;
                        // 去掉尾巴的标点（全形／半形逗號、句號、括號等），避免把標點併進連結
                        while (url.Length > 0 && "。,、！；：？）」』】》.,;:!?)]}>\"'".IndexOf(url[url.Length - 1]) >= 0)
                            url = url.Substring(0, url.Length - 1);
                        if (url.Length > 8) sl.Links.Add(m.Index, url.Length, url);
                    }
                    sl.LinkClicked += delegate(object sender2, LinkLabelLinkClickedEventArgs e2)
                    {
                        string u = e2.Link.LinkData as string;
                        if (u == null) return;
                        try { Process.Start(u); }   // 以使用者預設的瀏覽器開啟
                        catch { }
                    };
                    dlg.Controls.Add(sl);
                    segLabels.Add(sl);
                    top += bsize.Height + Scl(6, s);
                }
                int btnY = top + Scl(8, s);
                lblPage.Top = btnY; btnPrev.Top = btnY; btnNext.Top = btnY; btnClose.Top = btnY;
                dlg.ClientSize = new Size(Scl(620, s), btnY + Scl(38, s) + Scl(14, s));
                lblPage.Text = Tf("tut_page", (i + 1).ToString(), TutPageCount.ToString());
                btnPrev.Enabled = i > 0;
                btnNext.Enabled = i < TutPageCount - 1;
                dlg.AcceptButton = btnNext.Enabled ? btnNext : btnClose;
            };
            btnPrev.Click += delegate { showPage(cur[0] - 1); };
            btnNext.Click += delegate { showPage(cur[0] + 1); };
            btnClose.Click += delegate { dlg.Close(); };
            showPage(0);
            dlg.ShowDialog(this);
        }

        void RefreshCustomSlots()
        {
            for (int i = 0; i < customSlots.Length; i++)
            {
                if (customSlots[i] == null) continue;
                customSlots[i].Text = store.SlotText(i);
                customSlots[i].ForeColor = store.IsEmpty(i) ? Color.Gray : Color.DarkGreen;
            }
        }

        void RefreshInfo()
        {
            string dev = DisplayHelper.GetPrimaryDeviceName();
            DisplayHelper.DEVMODE dm;
            if (DisplayHelper.GetCurrent(dev, out dm))
            {
                lblInfo.Text = string.Format(I18n.T("info_current"),
                    Program.DevLabel(dev), dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency);
                lblInfo.ForeColor = Theme.IsDark() ? Theme.InfoFore : Color.DarkBlue;
            }
            else
            {
                lblInfo.Text = string.Format(I18n.T("info_read_failed"), Program.DevLabel(dev));
                lblInfo.ForeColor = Theme.IsDark() ? Theme.RedFore : Color.Red;
            }
        }
        /// <summary>啟動時檢查 save_custom_res.json 能否寫入；不能寫入時用白話訊息告警。</summary>
        void CheckConfigWritable()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string jsonPath = System.IO.Path.Combine(dir, "save_custom_res.json");
            string testFile = System.IO.Path.Combine(dir, "save_custom_res.json.write_test");
            try
            {
                if (System.IO.File.Exists(testFile)) System.IO.File.Delete(testFile);
                System.IO.File.WriteAllText(testFile, "test");
                System.IO.File.Delete(testFile);
            }
            catch (Exception ex)
            {
                bool readOnlyDir = false;
                try
                {
                    readOnlyDir = (new System.IO.DirectoryInfo(dir).Attributes
                        & System.IO.FileAttributes.ReadOnly) == System.IO.FileAttributes.ReadOnly;
                }
                catch { }
                if (readOnlyDir || ex is System.UnauthorizedAccessException)
                {
                    Log(Tf("cfg_dir_warn", dir));
                    MessageBox.Show(this, Tf("cfg_dir_warn", dir),
                        I18n.T("app_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    Log(string.Format(I18n.T("cfg_readonly_warn"), jsonPath, dir));
                    MessageBox.Show(this, string.Format(I18n.T("cfg_readonly_warn"), jsonPath, dir),
                        I18n.T("app_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            // 目錄可寫：實際存檔一次，確認 json 本身沒有被設成唯讀
            store.Save();
            if (store.LastError != null)
            {
                Log(string.Format(I18n.T("cfg_readonly_warn"), jsonPath, dir));
                MessageBox.Show(this, string.Format(I18n.T("cfg_readonly_warn"), jsonPath, dir),
                    I18n.T("app_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                Log(string.Format(I18n.T("cfg_ok"), dir));
            }
        }

        void Log(string msg)
        {
            if (txtLog.TextLength > 0) txtLog.AppendText("\r\n");
            txtLog.AppendText(msg);
            Program.FileLog("INFO", msg);
        }
    }
}