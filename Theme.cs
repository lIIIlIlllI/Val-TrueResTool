using System;
using System.Drawing;
using System.Windows.Forms;

namespace TrueRes
{
    /// <summary>
    /// 深淺色主題：跟隨系統（預設）/ 淺色 / 深色。
    /// - 跟隨系統：讀 Windows 登錄 AppsUseLightTheme（HKCU\...\Themes\Personalize），0=深色、1=淺色。
    /// - 模式存於 save_settings.json（I18n.ThemeMode）；視窗取得焦點時會重新檢查系統主題並跟隨。
    /// - 注意：本檔案用 C# 5 語法（內建 csc.exe 只支援到 C# 5，不能用 ?. 或模式匹配）。
    /// </summary>
    public static class Theme
    {
        public const int FollowSystem = 0;
        public const int Light = 1;
        public const int Dark = 2;

        /// <summary>目前模式（0/1/2），直接代理 I18n.ThemeMode（讀寫與存檔都在 I18n）。</summary>
        public static int Mode
        {
            get { return I18n.ThemeMode; }
            set { I18n.ThemeMode = value; }
        }

        // 深色模式用色常數：背景全黑＋淺色（非純白）字體——避免純白刺眼，且保持足夠對比易讀
        public static readonly Color FormBack = Color.FromArgb(0, 0, 0);
        public static readonly Color FormFore = Color.FromArgb(225, 225, 225);
        public static readonly Color CtrlBack = Color.FromArgb(55, 55, 58);   // 按鈕/組合盒/數字輸入
        public static readonly Color LogBack = Color.FromArgb(30, 30, 30);
        public static readonly Color LogFore = Color.FromArgb(220, 220, 220);
        public static readonly Color InfoFore = Color.FromArgb(110, 190, 255);   // 天藍色（主螢幕資訊列，黑底清楚可見）
        public static readonly Color RedFore = Color.FromArgb(255, 110, 110);
        public static readonly Color MutedFore = Color.FromArgb(165, 165, 165);
        public static readonly Color SlotEmptyFore = Color.FromArgb(145, 145, 145);
        public static readonly Color SlotOkFore = Color.FromArgb(120, 200, 120);
        public static readonly Color MenuBack = Color.FromArgb(45, 45, 48);
        public static readonly Color MenuFore = Color.FromArgb(225, 225, 225);
        public static readonly Color ActiveBackLight = Color.FromArgb(178, 178, 184);  // 主題三按鈕選中態底色（淺色）
        public static readonly Color ActiveBackDark = Color.FromArgb(100, 100, 106);   // 主題三按鈕選中態底色（深色）

        // 監視器停用檢查燈號用色（淺色/深色模式各一種；灰燈＝查詢失敗或偵測不到監視器）
        public static readonly Color LampGreenLight = Color.FromArgb(0, 150, 0);
        public static readonly Color LampYellowLight = Color.FromArgb(204, 153, 0);
        public static readonly Color LampRedLight = Color.FromArgb(204, 0, 0);
        public static readonly Color LampGreenDark = Color.FromArgb(90, 220, 90);
        public static readonly Color LampYellowDark = Color.FromArgb(255, 205, 60);
        public static readonly Color LampRedDark = Color.FromArgb(255, 100, 100);
        public static readonly Color LampGray = Color.FromArgb(150, 150, 150);

        /// <summary>目前是否實際套用深色（依模式與系統設定決定）。</summary>
        public static bool IsDark()
        {
            if (I18n.ThemeMode == Light) return false;
            if (I18n.ThemeMode == Dark) return true;
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("AppsUseLightTheme");
                        if (v is int) return (int)v == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>把深淺色套用到對話框（語言選擇窗、提醒窗等：表單底色 + 按鈕 + 標籤文字色）。</summary>
        public static void ApplyToDialog(Form dlg)
        {
            bool dark = IsDark();
            dlg.BackColor = dark ? FormBack : SystemColors.Control;
            dlg.ForeColor = dark ? FormFore : SystemColors.ControlText;
            foreach (Control c in dlg.Controls)
            {
                if (c is Button)
                {
                    if (dark) { c.BackColor = CtrlBack; c.ForeColor = FormFore; }
                    else { c.ResetBackColor(); c.ResetForeColor(); }
                }
                else if (c is Label)
                {
                    // 資訊類標籤：淺色模式保留建立時的深藍，深色模式用亮藍
                    if (dark) c.ForeColor = InfoFore;
                }
            }
        }
    }
}