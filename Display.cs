using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TrueRes
{
    /// <summary>
    /// 顯示相關的 P/Invoke 與輔助邏輯（移植自 Set-Res.ps1 的 DisplayHelper，
    /// 並增加：列舉所有支援模式、最佳模式比對、原生解析度偵測）。
    /// </summary>
    public class DisplayHelper
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        public static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        public static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        public static extern int ChangeDisplaySettingsEx(string lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        public const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;
        public const int ENUM_CURRENT_SETTINGS = -1;
        public const int DM_PELSWIDTH = 0x80000;
        public const int DM_PELSHEIGHT = 0x100000;
        public const int DM_DISPLAYFREQUENCY = 0x400000;
        public const int DM_INTERLACED = 0x2;
        public const uint CDS_UPDATEREGISTRY = 0x01;
        public const uint CDS_TEST = 0x02;

        /// <summary>取得主螢幕裝置名稱（如 \\.\DISPLAY1）；找不到時回傳空字串（NULL=預設顯示器）。</summary>
        public static string GetPrimaryDeviceName()
        {
            DISPLAY_DEVICE d = new DISPLAY_DEVICE();
            d.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            for (uint i = 0; EnumDisplayDevices(null, i, ref d, 0); i++)
            {
                if ((d.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0)
                {
                    return d.DeviceName;
                }
                d.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            }
            return string.Empty;
        }

        /// <summary>取得目前顯示設定。</summary>
        public static bool GetCurrent(string deviceName, out DEVMODE dm)
        {
            dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            if (string.IsNullOrEmpty(deviceName)) deviceName = null;
            return EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref dm);
        }

        /// <summary>列舉該顯示器所有支援的顯示模式。</summary>
        public static List<DEVMODE> EnumModes(string deviceName)
        {
            List<DEVMODE> modes = new List<DEVMODE>();
            if (string.IsNullOrEmpty(deviceName)) deviceName = null;
            for (int i = 0; ; i++)
            {
                DEVMODE dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (!EnumDisplaySettings(deviceName, i, ref dm)) break;
                modes.Add(dm);
            }
            return modes;
        }

        /// <summary>
        /// 從模式中挑出符合指定解析度的最佳模式：
        /// 優先取「不高於目標更新率」中更新率最高者；若全都高於目標則取最高更新率。
        /// 找不到任何相符模式時回傳 false。
        /// </summary>
        public static bool TryFindBestMatch(List<DEVMODE> modes, int width, int height, int targetHz, out DEVMODE best)
        {
            best = new DEVMODE();
            bool found = false;
            int bestUnder = -1, bestAny = -1;
            DEVMODE underMode = best, anyMode = best;
            foreach (DEVMODE dm in modes)
            {
                if (dm.dmPelsWidth != width || dm.dmPelsHeight != height) continue;
                if ((dm.dmDisplayFlags & DM_INTERLACED) != 0) continue;
                int freq = dm.dmDisplayFrequency;
                if (freq <= 0) continue;
                if (freq <= targetHz && freq > bestUnder) { bestUnder = freq; underMode = dm; found = true; }
                if (freq > bestAny) { bestAny = freq; anyMode = dm; }
            }
            if (found) { best = underMode; return true; }
            if (bestAny > 0) { best = anyMode; return true; }
            return false;
        }

        /// <summary>
        /// 找出原生解析度（面積最大的模式；相同面積取先出現者，通常即驅動程式排序的最高模式）。
        /// </summary>
        public static bool TryFindNative(List<DEVMODE> modes, out DEVMODE best)
        {
            best = new DEVMODE();
            long bestArea = -1;
            foreach (DEVMODE dm in modes)
            {
                if ((dm.dmDisplayFlags & DM_INTERLACED) != 0) continue;
                long area = (long)dm.dmPelsWidth * dm.dmPelsHeight;
                if (area <= 0) continue;
                if (area > bestArea)
                {
                    bestArea = area;
                    best = dm;
                }
            }
            return bestArea > 0;
        }

        /// <summary>以指定模式呼叫 ChangeDisplaySettingsEx 套用。</summary>
        public static int Apply(string deviceName, ref DEVMODE dm)
        {
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            if (string.IsNullOrEmpty(deviceName)) deviceName = null;
            return ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
        }

        /// <summary>
        /// 以 baseMode 為基底構造「覆蓋模式」：只標明解析度＋更新率（dmFields 僅 PELS/FREQ），
        /// 時序交由驅動程式內部模式表查詢（列舉清單漏列的自訂模式靠這條路套用）。
        /// </summary>
        public static DEVMODE BuildOverride(DEVMODE baseMode, int width, int height, int hz)
        {
            DEVMODE dm = baseMode;
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            dm.dmPelsWidth = width;
            dm.dmPelsHeight = height;
            dm.dmDisplayFrequency = hz;
            dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;
            return dm;
        }

        /// <summary>
        /// CDS_TEST 驗證（不改變顯示）：驅動程式模式表是否支援指定解析度＋更新率。
        /// 用於偵測 EnumDisplaySettings 列舉清單漏列、但驅動程式表存在的模式
        /// （例如 NVIDIA 控制面板新增的自訂解析度更新率）。
        /// </summary>
        public static bool TestMode(string deviceName, int width, int height, int hz, DEVMODE baseMode)
        {
            DEVMODE dm = BuildOverride(baseMode, width, height, hz);
            if (string.IsNullOrEmpty(deviceName)) deviceName = null;
            return ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero) == 0;
        }

        /// <summary>取所有模式中最大的更新率（沒有任何有效模式時回傳 0）。</summary>
        public static int MaxFrequencyOf(List<DEVMODE> modes)
        {
            int max = 0;
            foreach (DEVMODE dm in modes)
            {
                if (dm.dmDisplayFrequency > max) max = dm.dmDisplayFrequency;
            }
            return max;
        }

        /// <summary>把 Win32 回傳碼轉成目前語言的說明。</summary>
        public static string DescribeReturnCode(int code)
        {
            switch (code)
            {
                case 0: return I18n.T("rc_success");
                case -1: return I18n.T("rc_restart");
                case -2: return I18n.T("rc_badmode");
                case -3: return I18n.T("rc_badflags");
                case -4: return I18n.T("rc_badparam");
                case -5: return I18n.T("rc_failed");
                case -6: return I18n.T("rc_notapplied");
                default: return string.Format(I18n.T("rc_unknown"), code);
            }
        }
    }
}