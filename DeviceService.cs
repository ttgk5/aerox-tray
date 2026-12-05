using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace SteelSeriesCompatibleTool
{
    public sealed class DeviceService : IDeviceService
    {
        private readonly object gate = new object();
        private readonly object stateGate = new object();
        private int refreshing;
        private DeviceSnapshot state = NewState(false, null, null, "2.4 GHz レシーバーを確認中");
        public event EventHandler StateChanged;

        private static IList<ButtonMapping> Defaults()
        {
            string[] names = { "左クリック", "右クリック", "ホイール押下", "サイド：戻る", "サイド：進む", "DPI ボタン", "ホイール上", "ホイール下" };
            ButtonAction[] actions = { ButtonAction.LeftClick, ButtonAction.RightClick, ButtonAction.MiddleClick, ButtonAction.Back, ButtonAction.Forward, ButtonAction.DpiCycle, ButtonAction.ScrollUp, ButtonAction.ScrollDown };
            List<ButtonMapping> result = new List<ButtonMapping>();
            for (int i = 0; i < 8; i++) result.Add(new ButtonMapping { ButtonIndex = i + 1, DisplayName = names[i], Action = actions[i], IsWritable = true });
            return result;
        }
        private static DeviceSnapshot NewState(bool connected, int? battery, bool? charging, string message)
        {
            return new DeviceSnapshot { IsConnected = connected, DeviceName = "Aerox 3 Wireless", BatteryPercent = battery, IsCharging = charging,
                CanReadBattery = true, CanReadDpi = false, CanWriteDpi = connected, ButtonMappingsReadable = false, ButtonMappings = Defaults(), StatusMessage = message };
        }
        public DeviceSnapshot GetSnapshot() { lock (stateGate) return state; }
        public void Refresh()
        {
            if (Interlocked.Exchange(ref refreshing, 1) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                DeviceSnapshot next;
                try
                {
                    lock (gate)
                    {
                        IList<HidTransport.HidDeviceInfo> devices = HidTransport.FindDevices();
                        HidTransport.HidDeviceInfo selected;
                        if (!TrySelectDevice(devices, out selected))
                            next = NewState(false, null, null, devices.Count == 0 ? "2.4 GHz レシーバーが見つかりません" : "対応レシーバーが複数あります。1台だけ接続してください");
                        else
                        {
                            int pct; bool charging;
                            using (HidTransport hid = HidTransport.Open(selected))
                            {
                                byte[] reply = Exchange(hid, new byte[] { 0xd2 }, 2, 300);
                                if (AeroxProtocol.TryBattery(reply, out pct, out charging)) next = NewState(true, pct, charging, "2.4 GHz");
                                else next = NewState(true, null, null, "マウスを動かしてから再取得してください");
                            }
                        }
                    }
                }
                catch (Exception ex) { next = NewState(false, null, null, "通信エラー: " + ex.Message); }
                lock (stateGate) state = next;
                Interlocked.Exchange(ref refreshing, 0);
                EventHandler handler = StateChanged; if (handler != null) handler(this, EventArgs.Empty);
            });
        }
        internal static bool TrySelectDevice(IList<HidTransport.HidDeviceInfo> devices, out HidTransport.HidDeviceInfo selected)
        {
            selected = devices != null && devices.Count == 1 ? devices[0] : null;
            return selected != null;
        }
        // Reads until the expected opcode appears; idle and unrelated reports are ignored.
        internal static byte[] Exchange(IAeroxTransport hid, byte[] command, int attempts, int timeoutMs)
        {
            byte[] payload = new byte[64]; Array.Copy(command, payload, command.Length);
            for (int n = 0; n < attempts; n++)
            {
                hid.WriteOutputReport(payload);
                Stopwatch timer = Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < timeoutMs)
                {
                    byte[] reply;
                    int wait = Math.Max(1, timeoutMs - (int)timer.ElapsedMilliseconds);
                    if (!hid.TryReadInputReport(out reply, wait)) break;
                    if (reply != null && reply.Length > 0 && reply[0] == command[0]) return reply;
                }
            }
            return null;
        }
        private bool WriteSetting(byte[] command, out string error)
        {
            return WriteSettings(new byte[][] { command }, out error);
        }
        private bool WriteSettings(byte[][] commands, out string error)
        {
            error = null;
            try
            {
                lock (gate)
                {
                    IList<HidTransport.HidDeviceInfo> devices = HidTransport.FindDevices();
                    HidTransport.HidDeviceInfo device;
                    if (!TrySelectDevice(devices, out device))
                    { error = devices.Count == 0 ? "2.4 GHz レシーバーが見つかりません。" : "対応レシーバーが複数あります。1台だけ接続してから再試行してください。"; return false; }
                    return WriteSettingsCore(delegate { return HidTransport.Open(device); }, commands, out error);
                }
            }
            catch (Exception ex) { error = "通信できませんでした: " + ex.Message; return false; }
        }
        internal static bool WriteSettingCore(Func<IAeroxTransport> open, byte[] command, out string error)
        {
            return WriteSettingsCore(open, new byte[][] { command }, out error);
        }
        internal static bool WriteSettingsCore(Func<IAeroxTransport> open, byte[][] commands, out string error)
        {
            error = null;
            try
            {
                foreach (byte[] command in commands)
                {
                    using (IAeroxTransport hid = open())
                        if (Exchange(hid, command, 4, 1000) == null)
                        { error = "設定の応答を確認できませんでした。設定の一部が反映された可能性もあります。" + GgHint(); return false; }
                }
            }
            catch (Exception ex) { error = "設定の通信中にエラーが発生しました。設定が反映された可能性もあります: " + ex.Message + GgHint(); return false; }

            // Reopen the same receiver for the save phase. On this Aerox, the save
            // response was not delivered reliably on the handle used for the DPI write.
            try
            {
                using (IAeroxTransport hid = open())
                    if (Exchange(hid, new byte[] { 0x51, 0 }, 3, 1200) == null)
                    { error = "設定と保存の指示を送信しましたが、保存の応答を確認できませんでした。保存された可能性もあります。" + GgHint(); return false; }
            }
            catch (Exception ex) { error = "設定は送信されましたが、保存の通信中にエラーが発生しました: " + ex.Message + GgHint(); return false; }
            return true;
        }
        private static string GgHint()
        {
            Process[] engines = Process.GetProcessesByName("SteelSeriesEngine");
            bool running = engines.Length > 0;
            foreach (Process process in engines) process.Dispose();
            return running ? "\r\n\r\nSteelSeries GG が動作中です。通信が競合する場合は GG を終了してから再試行してください。" : "\r\n\r\nマウスを動かしてから再試行してください。";
        }
        public bool TrySetDpi(int dpi, out string error)
        {
            try { return WriteSetting(AeroxProtocol.Dpi(dpi), out error); }
            catch (ArgumentException) { error = "DPI は 100〜18000 の 100 刻みで指定してください。"; return false; }
        }
        public bool TrySetButtonMappings(IList<ButtonMapping> mappings, out string error)
        {
            try { return WriteSetting(AeroxProtocol.Buttons(mappings), out error); }
            catch (ArgumentException ex) { error = ex.Message; return false; }
        }
        public bool TrySetLighting(bool enabled, out string error)
        {
            return WriteSettings(AeroxProtocol.Lighting(enabled), out error);
        }
    }
}
