using System;
using System.Management;

namespace TrueRes
{
    /// <summary>
    /// 檢查裝置管理員「監視器」的停用狀態：
    /// 用 WMI（Win32_PnPEntity，PNPClass='Monitor'）查詢所有監視器 PnP 裝置，
    /// ConfigManagerErrorCode == 22 表示該裝置已在裝置管理員中被「停用」。
    /// 燈號語意：全部停用＝綠燈、部分未停用＝黃燈、全部未停用＝紅燈、
    /// 查詢失敗或偵測不到監視器＝灰燈。
    /// 注意：本檔案用 C# 5 語法（內建 csc.exe 只支援到 C# 5）。
    /// </summary>
    public static class MonitorCheck
    {
        public const int StateGray = -1;     // 查詢失敗或偵測不到監視器
        public const int StateGreen = 0;     // 全部已停用
        public const int StateYellow = 1;    // 尚有未停用
        public const int StateRed = 2;       // 全部未停用

        /// <summary>ConfigManagerErrorCode 值 22 = 「這個裝置已被停用」（裝置管理員的停用狀態）。</summary>
        public const int DeviceDisabledCode = 22;

        public static int TotalCount;
        public static int DisabledCount;
        public static int State = StateGray;
        public static string LastError;

        /// <summary>重新查詢一次監視器停用狀態（WMI 查詢，約數百毫秒內完成）。</summary>
        public static void Refresh()
        {
            TotalCount = 0;
            DisabledCount = 0;
            LastError = null;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE PNPClass='Monitor'"))
                using (ManagementObjectCollection coll = searcher.Get())
                {
                    foreach (ManagementObject mo in coll)
                    {
                        TotalCount++;
                        object code = mo["ConfigManagerErrorCode"];
                        int c = -1;
                        if (code != null)
                        {
                            try { c = Convert.ToInt32(code); }
                            catch { c = -1; }
                        }
                        if (c == DeviceDisabledCode) DisabledCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                State = StateGray;
                return;
            }

            if (TotalCount == 0) State = StateGray;
            else if (DisabledCount == TotalCount) State = StateGreen;
            else if (DisabledCount == 0) State = StateRed;
            else State = StateYellow;
        }
    }
}