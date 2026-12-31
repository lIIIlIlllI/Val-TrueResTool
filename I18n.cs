using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Resources;
using System.Text;
using System.Windows.Forms;

namespace TrueRes
{
    /// <summary>
    /// i18n 模組：多語言資源載入與語言／設定管理。
    ///
    /// 翻譯資料：i18n\Lang.&lt;culture&gt;.resx（標準 .NET resx 格式，可用 Visual Studio
    /// 的資源編輯器開啟修改）。build.ps1 以 csc /resource 將 .resx 原樣嵌入 exe
    /// （資源名 TrueRes.i18n.&lt;culture&gt;.resx），執行期由 ResXResourceReader 解析並快取。
    /// 不用 resgen／附屬組件（satellite assemblies）：維持單一 exe 可攜、且建置只依賴內建 csc.exe。
    ///
    /// 語言字串一律經 T(key) 取用；找不到的鍵依「目前語系 → en-US → 鍵本身」fallback。
    /// 語言代碼、字型大小、主題模式存於 exe 旁 save_settings.json。
    ///
    /// 新增語言：① 在 i18n\ 新增 Lang.&lt;culture&gt;.resx ② build.ps1 的 $cultures 加該代碼
    /// ③ 下方 Cultures 陣列登記（顯示名稱／UI 字型）。
    ///
    /// 注意：本專案以內建 csc.exe 編譯，僅支援 C# 5 語法（不可使用 ?./字串內插等）。
    /// </summary>
    public static class I18n
    {
        /// <summary>語系中繼資料：代碼、顯示名稱（native 寫法）、UI 字型家族。</summary>
        public class LocaleInfo
        {
            public readonly string Code;
            public readonly string Name;
            public readonly string Font;
            public LocaleInfo(string code, string name, string font)
            {
                Code = code; Name = name; Font = font;
            }
        }

        // 順序即語言選單／下拉式選單的顯示順序
        static readonly LocaleInfo[] Cultures = new LocaleInfo[]
        {
            new LocaleInfo("zh-TW", "繁體中文", "Microsoft JhengHei UI"),
            new LocaleInfo("en-US", "English (US)", "Microsoft JhengHei UI"),
            new LocaleInfo("ja-JP", "日本語", "Meiryo UI"),
            new LocaleInfo("ko-KR", "한국어", "Malgun Gothic"),
        };

        /// <summary>fallback 語系（任何鍵找不到時的最後資源來源）。</summary>
        public const string Fallback = "en-US";

        /// <summary>目前語系代碼。</summary>
        public static string Code = "en-US";

        /// <summary>是否第一次執行（尚未產生 save_settings.json）。</summary>
        public static bool FirstRun;

        /// <summary>UI 字型大小（PT）：預設 12、最小 6、最大 40；a/A 按鈕級距 1pt。</summary>
        public const double FontSizeBase = 12;
        public const double FontSizeMin = 6;
        public const double FontSizeMax = 40;
        public static double FontSize = FontSizeBase;

        /// <summary>主題模式：0=跟隨系統、1=淺色、2=深色（見 Theme.cs）。</summary>
        public static int ThemeMode;

        /// <summary>是否自動檢查監視器停用狀態（預設勾選：啟動與視窗取得焦點時自動更新燈號；存於 save_settings.json）。</summary>
        public static bool AutoCheck = true;

        /// <summary>「手動指定更新率」是否勾選（存於 save_settings.json；跨啟動保留，不會自動取消勾選）。</summary>
        public static bool ManualChecked = false;

        /// <summary>手動指定更新率輸入框的數值（存於 save_settings.json；範圍 24~1000）。</summary>
        public static int ManualHz = 60;

        /// <summary>使用者勾選「不再提醒」後跳過的 GitHub 版本號（空＝沒有跳過任何版本；新版本出現會再提醒）。</summary>
        public static string SkipVersion = "";

        static readonly Dictionary<string, Dictionary<string, string>> Cache =
            new Dictionary<string, Dictionary<string, string>>();

        static string SettingsPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "save_settings.json"); }
        }
        /// <summary>語系顯示名稱（native 寫法），找不到時原樣返回。</summary>
        public static string DisplayName(string code)
        {
            foreach (LocaleInfo ci in Cultures) if (ci.Code == code) return ci.Name;
            return code;
        }

        /// <summary>目前語系的 UI 字型家族。</summary>
        public static string FontFamily()
        {
            foreach (LocaleInfo ci in Cultures) if (ci.Code == Code) return ci.Font;
            return "Microsoft JhengHei UI";
        }

        /// <summary>
        /// 載入指定語系的翻譯表（嵌入資源，解析一次後快取；失敗回傳空表）。
        /// </summary>
        static Dictionary<string, string> Load(string code)
        {
            Dictionary<string, string> cached;
            if (Cache.TryGetValue(code, out cached)) return cached;

            Dictionary<string, string> d = new Dictionary<string, string>();
            try
            {
                string resName = "TrueRes.i18n." + code + ".resx";
                Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName);
                if (st != null)
                {
                    // ResXResourceReader 需要可 Seek 的串流；嵌入資源串流不一定支援，先複製到 MemoryStream
                    MemoryStream ms = new MemoryStream();
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = st.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    st.Close();
                    ms.Position = 0;
                    using (ms)
                    using (ResXResourceReader rdr = new ResXResourceReader(ms))
                    {
                        foreach (DictionaryEntry e in rdr)
                        {
                            string k = e.Key as string;
                            string v = e.Value as string;
                            if (k != null && v != null) d[k] = v;
                        }
                    }
                }
            }
            catch
            {
                // 資源讀取失敗：保持空表，T() 會走 fallback
            }
            Cache[code] = d;
            return d;
        }

        /// <summary>取目前語系字串；找不到時 fallback 到 en-US，再找不到回傳鍵本身。</summary>
        public static string T(string key)
        {
            Dictionary<string, string> d = Load(Code);
            string v;
            if (d.TryGetValue(key, out v)) return v;
            if (Code != Fallback)
            {
                Dictionary<string, string> fb = Load(Fallback);
                if (fb.TryGetValue(key, out v)) return v;
            }
            return key;
        }

        /// <summary>以指定語系取字串（語言選單預覽用）；找不到時退回 T(key)。</summary>
        public static string TFor(string code, string key)
        {
            Dictionary<string, string> d = Load(code);
            string v;
            if (d.TryGetValue(key, out v)) return v;
            return T(key);
        }

        /// <summary>所有支援的語系代碼（順序 = 選單順序）。</summary>
        public static IEnumerable<string> Codes
        {
            get
            {
                foreach (LocaleInfo ci in Cultures) yield return ci.Code;
            }
        }
        /// <summary>切換語系並立即寫入設定檔。</summary>
        public static void Set(string code)
        {
            bool ok = false;
            foreach (LocaleInfo ci in Cultures) if (ci.Code == code) ok = true;
            if (!ok) code = Fallback;
            Code = code;
            ApplyCulture();
            SaveSettings();
        }

        /// <summary>
        /// 讓 .NET 框架訊息（例外文字、系統對話框等）跟隨目前選擇的語言。
        /// </summary>
        static void ApplyCulture()
        {
            try
            {
                System.Threading.Thread.CurrentThread.CurrentUICulture = new CultureInfo(Code);
            }
            catch
            {
            }
        }

        /// <summary>儲存字型大小並寫入設定檔。</summary>
        public static void SaveFontSize(double size)
        {
            FontSize = size < FontSizeMin ? FontSizeMin : (size > FontSizeMax ? FontSizeMax : size);
            SaveSettings();
        }

        /// <summary>把語言／字型大小／主題模式／監視器自動檢查／手動更新率寫入 save_settings.json（best-effort，失敗不影響程式）。</summary>
        public static void SaveSettings()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine("  \"language\": \"" + Code + "\",");
                sb.AppendLine("  \"fontSize\": " + FontSize.ToString("0.#", CultureInfo.InvariantCulture) + ",");
                sb.AppendLine("  \"theme\": " + ThemeMode + ",");
                sb.AppendLine("  \"autoCheck\": " + (AutoCheck ? "true" : "false") + ",");
                sb.AppendLine("  \"manualRefresh\": " + (ManualChecked ? "true" : "false") + ",");
                sb.AppendLine("  \"manualHz\": " + ManualHz + ",");
                sb.AppendLine("  \"skipVersion\": \"" + SkipVersion.Replace("\"", "") + "\"");
                sb.AppendLine("}");
                File.WriteAllText(SettingsPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        /// <summary>讀取 save_settings.json（語言／字型大小／主題模式）；語言代碼失效時改用偵測結果。</summary>
        public static void Init()
        {
            FirstRun = false;
            try
            {
                if (File.Exists(SettingsPath))
                {
                    foreach (string line in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("\"language\""))
                        {
                            // 行格式： "language": "xx-YY",  → Split('"') 後 [3] 為值
                            string[] parts = t.Split('"');
                            if (parts.Length >= 4 && parts[3].Length > 0) Code = parts[3];
                        }
                        else if (t.StartsWith("\"fontSize\""))
                        {
                            double fs;
                            int c = t.IndexOf(':');
                            if (c >= 0 && double.TryParse(t.Substring(c + 1).Trim().TrimEnd(','),
                                NumberStyles.Any, CultureInfo.InvariantCulture, out fs) && fs > 0)
                                FontSize = fs < FontSizeMin ? FontSizeMin : (fs > FontSizeMax ? FontSizeMax : fs);
                        }
                        else if (t.StartsWith("\"theme\""))
                        {
                            int c = t.IndexOf(':');
                            int tm;
                            if (c >= 0 && int.TryParse(t.Substring(c + 1).Trim().TrimEnd(','), out tm)
                                && tm >= 0 && tm <= 2)
                                ThemeMode = tm;
                        }
                        else if (t.StartsWith("\"autoCheck\""))
                        {
                            int c = t.IndexOf(':');
                            if (c >= 0)
                            {
                                string v = t.Substring(c + 1).Trim().TrimEnd(',');
                                if (v == "false") AutoCheck = false;
                                else if (v == "true") AutoCheck = true;
                            }
                        }
                        else if (t.StartsWith("\"manualRefresh\""))
                        {
                            int c = t.IndexOf(':');
                            if (c >= 0)
                            {
                                string v = t.Substring(c + 1).Trim().TrimEnd(',');
                                if (v == "false") ManualChecked = false;
                                else if (v == "true") ManualChecked = true;
                            }
                        }
                        else if (t.StartsWith("\"manualHz\""))
                        {
                            int c = t.IndexOf(':');
                            int hz;
                            if (c >= 0 && int.TryParse(t.Substring(c + 1).Trim().TrimEnd(','), out hz)
                                && hz >= 24 && hz <= 1000)
                                ManualHz = hz;
                        }
                        else if (t.StartsWith("\"skipVersion\""))
                        {
                            int c = t.IndexOf(':');
                            int q1 = c >= 0 ? t.IndexOf('"', c + 1) : -1;
                            int q2 = q1 >= 0 ? t.IndexOf('"', q1 + 1) : -1;
                            if (q1 >= 0 && q2 > q1) SkipVersion = t.Substring(q1 + 1, q2 - q1 - 1);
                        }
                    }
                    // 驗證語言代碼有效性
                    bool ok = false;
                    foreach (LocaleInfo ci in Cultures) if (ci.Code == Code) ok = true;
                    if (!ok) Code = Detect();
                }
                else
                {
                    FirstRun = true;
                }
            }
            catch
            {
            }
            ApplyCulture();
        }

        /// <summary>偵測系統 UI 語言並對應到支援的語系代碼。</summary>
        public static string Detect()
        {
            try
            {
                string name = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                if (name == "zh") return "zh-TW";
                if (name == "ja") return "ja-JP";
                if (name == "ko") return "ko-KR";
            }
            catch
            {
            }
            return "en-US";
        }
    }
}