using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Omr225.Core;
using Omr225.Windows;

namespace Omr225.App
{
    /// <summary>
    /// Small application allowlist over the transport. No arbitrary report UI,
    /// pairing, factory reset, or firmware/IAP operation is exposed here.
    /// </summary>
    internal static class DeviceController
    {
        private static readonly object Transaction = new object();
        private static byte sequence;
        private const int AcknowledgementReads = 4;

        private static HidEndpoint ConfigurationEndpoint(IEnumerable<HidEndpoint> endpoints)
        {
            List<HidEndpoint> candidates = endpoints.Where(e => e.IdentityVerified && string.IsNullOrEmpty(e.Error)
                && e.UsagePage == 0x000a
                && HasReport(e.FeatureReports, 0x05) && HasReport(e.FeatureReports, 0x06)
                && DeviceIdentity.IsOmr225Path(e.Path)).ToList();
            if (candidates.Count != 1)
                throw new InvalidOperationException(candidates.Count == 0
                    ? UiLanguage.T("尚未取得已核對的設定介面。請查看裝置資訊，再重新偵測。")
                    : UiLanguage.T("發現多個設定介面，尚無足夠資料判定用途；未選用任一介面。"));
            return candidates[0];
        }

        private static bool HasReport(IDictionary<byte, int> reports, byte id)
        {
            int length;
            return reports != null && reports.TryGetValue(id, out length) && length == BekenProtocol.ReportLength;
        }

        private static bool ReadOnline(HidConnection connection)
        {
            byte[] response = connection.GetFeature(BekenProtocol.CreateOnlineStatusReadBuffer());
            bool online;
            if (!BekenProtocol.TryParseOnlineStatus(response, out online))
                throw new InvalidOperationException(UiLanguage.T("裝置回覆不符合已確認的 OMR225 狀態格式。"));
            return online;
        }

        public static string SetButtons(IEnumerable<HidEndpoint> endpoints, IList<ButtonMapping> mappings)
        {
            lock (Transaction)
            {
                byte[] packet = ButtonProtocol.CreateWrite(mappings, sequence);
                using (HidConnection connection = HidConnection.Open(ConfigurationEndpoint(endpoints), true))
                {
                    if (!ReadOnline(connection))
                        throw new InvalidOperationException(UiLanguage.T("滑鼠目前離線。"));
                    connection.SetFeature(packet);
                    sequence = unchecked((byte)(sequence + 1));
                    try
                    {
                        Thread.Sleep(60);
                        byte[] reply = connection.GetFeature(BekenProtocol.CreateAcknowledgementReadBuffer());
                        if (reply.Length == BekenProtocol.ReportLength && reply[0] == 0x06 && reply[1] != 0)
                            return UiLanguage.T("滑鼠已回覆按鍵設定指令。請逐鍵確認實際行為。");
                    }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        // The report was already sent. An ACK failure is not a rollback.
                    }
                    catch (InvalidOperationException) { }
                    return UiLanguage.T("已傳送按鍵配置，尚未取得滑鼠確認。");
                }
            }
        }

        public static string ReadOnlineStatus(IEnumerable<HidEndpoint> endpoints)
        {
            lock (Transaction)
                using (HidConnection connection = HidConnection.Open(ConfigurationEndpoint(endpoints), false))
                    return ReadOnline(connection) ? UiLanguage.T("滑鼠已回覆：目前在線。") : UiLanguage.T("滑鼠已回覆：目前離線。");
        }

        public static bool SetMacro(IEnumerable<HidEndpoint> endpoints, IList<MacroStep> steps, IList<ButtonMapping> mappings)
        {
            lock (Transaction)
            {
                IList<byte[]> frames = OnboardMacroProtocol.CreateUpload(steps, sequence);
                byte[] binding = ButtonProtocol.CreateWrite(mappings, unchecked((byte)(sequence + frames.Count)));
                using (HidConnection connection = HidConnection.Open(ConfigurationEndpoint(endpoints), true))
                {
                    if (!ReadOnline(connection))
                        throw new InvalidOperationException(UiLanguage.T("滑鼠目前離線。"));

                    try
                    {
                        // Stop when a frame stays unacknowledged. Resending an initialization
                        // could erase data again, and an ACK cannot verify flash storage.
                        if (!SendMacroFrame(connection, frames[0], 60)) return false;
                        Thread.Sleep(10);
                        for (int i = 1; i < frames.Count; i++)
                            if (!SendMacroFrame(connection, frames[i], 120)) return false;
                        return SendMacroFrame(connection, binding, 60);
                    }
                    catch (System.ComponentModel.Win32Exception) { return false; }
                    catch (InvalidOperationException) { return false; }
                }
            }
        }

        private static bool SendMacroFrame(HidConnection connection, byte[] packet, int waitMilliseconds)
        {
            connection.SetFeature(packet);
            sequence = unchecked((byte)(sequence + 1));
            return BekenProtocol.WaitForAcknowledgement(() => ReadReply(connection),
                () => Thread.Sleep(waitMilliseconds), AcknowledgementReads);
        }

        // A mouse busy with its flash can fail a read. Treat that as "no reply yet".
        private static byte[] ReadReply(HidConnection connection)
        {
            try { return connection.GetFeature(BekenProtocol.CreateAcknowledgementReadBuffer()); }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        private static MouseRuntimeStatus ReadRuntime(IEnumerable<HidEndpoint> endpoints)
        {
            List<HidEndpoint> inputs = endpoints.Where(e => e.IdentityVerified && string.IsNullOrEmpty(e.Error)
                && e.UsagePage == 0x000a && HasReport(e.InputReports, BekenProtocol.RuntimeInputReportId)
                && DeviceIdentity.IsOmr225Path(e.Path)).ToList();
            if (inputs.Count != 1) throw new InvalidOperationException(UiLanguage.T("尚未確認唯一的即時狀態介面，無法驗證硬體設定。"));
            using (HidConnection input = HidConnection.Open(inputs[0], false))
            {
                MouseRuntimeStatus status;
                if (!BekenProtocol.TryParseRuntimeStatus(input.GetInputReport(BekenProtocol.RuntimeInputReportId, BekenProtocol.ReportLength), out status)
                    || !status.PollingRateHertz.HasValue)
                    throw new InvalidOperationException(UiLanguage.T("尚未取得有效的滑鼠即時狀態。"));
                return status;
            }
        }

        public static string ReadRuntimeStatus(IEnumerable<HidEndpoint> endpoints)
        {
            lock (Transaction)
            {
                MouseRuntimeStatus status = ReadRuntime(endpoints);
                return UiLanguage.T("滑鼠回報：") + status.PollingRateHertz + UiLanguage.T(" Hz · 電量 ") + status.BatteryPercent
                    + UiLanguage.T("% · DPI 檔位 ") + (status.ActiveDpiIndex + 1) + (status.ChargingState == 1 ? UiLanguage.T(" · 充電中") : "");
            }
        }

        public static string SetLighting(IEnumerable<HidEndpoint> endpoints, byte mode, int brightness, int speed, uint? rgb)
        {
            lock (Transaction)
            {
                byte[] packet = LightingProtocol.CreateWrite(mode, brightness, speed, sequence);
                byte[] palette = null;
                if (rgb.HasValue)
                {
                    if ((mode != LightingProtocol.Steady && mode != LightingProtocol.Breathing) || rgb.Value > 0xffffff)
                        throw new ArgumentException(UiLanguage.T("請在單色常亮或呼吸模式指定 RGB 顏色。"));
                    uint color = rgb.Value;
                    palette = LightingProtocol.CreateUniformDpiPaletteWrite(
                        (byte)(color >> 16), (byte)(color >> 8), (byte)color, unchecked((byte)(sequence + 1)));
                }
                using (HidConnection connection = HidConnection.Open(ConfigurationEndpoint(endpoints), true))
                {
                    if (!ReadOnline(connection))
                        throw new InvalidOperationException(UiLanguage.T("滑鼠目前離線。"));
                    connection.SetFeature(packet);
                    sequence = unchecked((byte)(sequence + 1));
                    if (palette != null)
                    {
                        // Match the original interval between setting reports.
                        Thread.Sleep(60);
                        try
                        {
                            connection.SetFeature(palette);
                            sequence = unchecked((byte)(sequence + 1));
                        }
                        catch (Exception exception)
                        {
                            return UiLanguage.T("已傳送燈效指令，顏色更新失敗。 ") + UiLanguage.T(exception.Message);
                        }
                    }
                }

                // A runtime report can confirm the effect ID, but it does not
                // expose the brightness or speed setting.
                try
                {
                    Thread.Sleep(100);
                    if (ReadRuntime(endpoints).LightingModeCode == mode)
                        return UiLanguage.T("滑鼠回報的燈效與選擇相符。顏色、亮度與速度請看實際燈光確認。");
                }
                catch (Exception)
                {
                    // Some firmware only sends runtime status on its interrupt endpoint.
                }
                return UiLanguage.T("燈效指令已傳送，請看滑鼠燈光確認結果。");
            }
        }

        public static string SetPollingRate(IEnumerable<HidEndpoint> endpoints, int hertz)
        {
            lock (Transaction)
            {
                // Validate before opening hardware, and require a readable
                // baseline before the first write. Unsupported devices stop here.
                byte[] packet = BekenProtocol.CreatePollingRateWrite(hertz, sequence);
                HidEndpoint endpoint = ConfigurationEndpoint(endpoints);
                MouseRuntimeStatus before = ReadRuntime(endpoints);
                if (before.PollingRateHertz == hertz) return UiLanguage.T("滑鼠回報的回報率已是 ") + hertz + UiLanguage.T(" Hz，無需修改。");
                using (HidConnection connection = HidConnection.Open(endpoint, true))
                {
                    if (!ReadOnline(connection)) throw new InvalidOperationException(UiLanguage.T("滑鼠未在線，未傳送設定。"));
                    connection.SetFeature(packet);
                    sequence = unchecked((byte)(sequence + 1));
                    // A successful SetFeature means transport success only.
                    // The original app's weak ACK is deliberately not used as
                    // proof that the setting changed or persisted in flash.
                    try
                    {
                        Thread.Sleep(100);
                        MouseRuntimeStatus after = ReadRuntime(endpoints);
                        return after.PollingRateHertz == hertz
                            ? UiLanguage.T("已傳送設定，並由滑鼠狀態確認為 ") + hertz + UiLanguage.T(" Hz（未驗證斷電保存）。")
                            : UiLanguage.T("設定已傳送，但滑鼠仍回報 ") + after.PollingRateHertz + UiLanguage.T(" Hz；未確認套用成功。");
                    }
                    catch (Exception)
                    {
                        return UiLanguage.T("設定已傳送，但無法讀回驗證。請使用原軟體確認目前回報率。");
                    }
                }
            }
        }
    }
}
