using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SteelSeriesCompatibleTool
{
    // Contract shared with the device layer. Unsupported reads/writes are represented
    // explicitly; the UI never invents values or reports an unsuccessful write as saved.
    public enum ButtonAction
    {
        None, LeftClick, RightClick, MiddleClick, Back, Forward, ScrollUp, ScrollDown, DpiCycle,
        KeyA, KeyB, KeyC, KeyD, KeyE, KeyF, KeyG, KeyH, KeyI, KeyJ, KeyK, KeyL, KeyM,
        KeyN, KeyO, KeyP, KeyQ, KeyR, KeyS, KeyT, KeyU, KeyV, KeyW, KeyX, KeyY, KeyZ,
        Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9,
        Escape, Enter, Space, Tab, Backspace, Delete, Insert, Home, End, PageUp, PageDown,
        Up, Down, Left, Right, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12
    }

    public sealed class ButtonMapping
    {
        public int ButtonIndex { get; set; }
        public string DisplayName { get; set; }
        public ButtonAction Action { get; set; }
        public bool IsWritable { get; set; }
    }

    public sealed class DeviceSnapshot
    {
        public bool IsConnected { get; set; }
        public string DeviceName { get; set; }
        public int? BatteryPercent { get; set; }
        public bool? IsCharging { get; set; }
        public int? CurrentDpi { get; set; }
        public IList<ButtonMapping> ButtonMappings { get; set; }
        public bool ButtonMappingsReadable { get; set; }
        public string StatusMessage { get; set; }
        public bool CanReadBattery { get; set; }
        public bool CanReadDpi { get; set; }
        public bool CanWriteDpi { get; set; }
    }

    public interface IDeviceService
    {
        event EventHandler StateChanged;
        DeviceSnapshot GetSnapshot();
        void Refresh();
        bool TrySetDpi(int dpi, out string error);
        bool TrySetLighting(bool enabled, out string error);
        bool TrySetButtonMappings(IList<ButtonMapping> mappings, out string error);
    }

    public sealed class MainForm : Form
    {
        private readonly IDeviceService _device;
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _trayMenu;
        private readonly Label _status, _battery, _dpiReadout;
        private readonly Label _lightingReadout;
        private readonly TextBox _dpiValue;
        private readonly ComboBox _mappingButtons, _mappingActions;
        private readonly ListBox _mappingOverview;
        private readonly Button _applyDpi, _applyMapping, _refresh;
        private readonly Button _lightingOn, _lightingOff;
        private readonly CheckBox _startup;
        private readonly Timer _pollTimer;
        private DeviceSnapshot _snapshot;
        private Icon _batteryIcon;
        private bool _draftMappingsLoaded;
        private bool _lightingPending;
        private bool _closing;

        public MainForm(IDeviceService device)
        {
            if (device == null) throw new ArgumentNullException("device");
            _device = device;
            Text = "Aerox 3 Wireless ユーティリティ";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(650, 710);
            Size = new Size(680, 730);
            Font = new Font("Yu Gothic UI", 9F);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 6 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 245));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            _status = new Label { Dock = DockStyle.Fill, Font = new Font(Font, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Text = "デバイス状態を確認しています…" };
            layout.Controls.Add(_status, 0, 0);

            var info = new GroupBox { Text = "デバイス情報", Dock = DockStyle.Fill };
            var infoFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), WrapContents = false };
            _battery = new Label { AutoSize = true, Margin = new Padding(4, 7, 24, 4), Text = "バッテリー: 未対応" };
            _dpiReadout = new Label { AutoSize = true, Margin = new Padding(4, 7, 4, 4), Text = "現在の DPI: 読み取り不可" };
            infoFlow.Controls.Add(_battery); infoFlow.Controls.Add(_dpiReadout); info.Controls.Add(infoFlow); layout.Controls.Add(info, 0, 1);

            var dpiBox = new GroupBox { Text = "DPI", Dock = DockStyle.Fill };
            var dpiFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), WrapContents = true };
            _dpiValue = new TextBox { Width = 120, Enabled = false };
            _applyDpi = new Button { Text = "DPIを設定", AutoSize = true, Enabled = false };
            _applyDpi.Click += ApplyDpi;
            dpiFlow.Controls.Add(new Label { Text = "DPI:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) }); dpiFlow.Controls.Add(_dpiValue); dpiFlow.Controls.Add(_applyDpi);
            dpiFlow.Controls.Add(new Label { Text = "適用すると既存の DPI 段階を置き換え、1 段階にします。", AutoSize = true, Margin = new Padding(8, 7, 3, 3) });
            dpiBox.Controls.Add(dpiFlow); layout.Controls.Add(dpiBox, 0, 2);

            var lightingBox = new GroupBox { Text = "ライティング", Dock = DockStyle.Fill };
            var lightingFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 3, 8, 3), WrapContents = false };
            _lightingReadout = new Label { AutoSize = true, Margin = new Padding(3, 7, 12, 3), Text = "状態: 不明（適用時は効果を上書き）" };
            _lightingOn = new Button { Text = "ライト ON（虹色）", AutoSize = true, Enabled = false };
            _lightingOff = new Button { Text = "ライト OFF", AutoSize = true, Enabled = false };
            _lightingOn.Click += delegate { SetLighting(true); };
            _lightingOff.Click += delegate { SetLighting(false); };
            lightingFlow.Controls.Add(_lightingReadout); lightingFlow.Controls.Add(_lightingOn); lightingFlow.Controls.Add(_lightingOff);
            lightingBox.Controls.Add(lightingFlow); layout.Controls.Add(lightingBox, 0, 3);

            var mapBox = new GroupBox { Text = "ボタン割り当て", Dock = DockStyle.Fill };
            var mapFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), WrapContents = true };
            _mappingButtons = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 145, Enabled = false };
            _mappingActions = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 145, Enabled = false };
            foreach (ButtonAction action in Enum.GetValues(typeof(ButtonAction))) _mappingActions.Items.Add(ActionLabel(action));
            _applyMapping = new Button { Text = "割り当てを設定", AutoSize = true, Enabled = false };
            _applyMapping.Click += ApplyMapping;
            mapFlow.Controls.Add(_mappingButtons); mapFlow.Controls.Add(_mappingActions); mapFlow.Controls.Add(_applyMapping);
            _mappingOverview = new ListBox { Width = 570, Height = 140, IntegralHeight = false };
            mapFlow.Controls.Add(_mappingOverview);
            mapFlow.Controls.Add(new Label { Text = "現在の割り当ては読み取れません。適用すると全ボタンが上書きされます。左クリックを最低1つ残してください。", AutoSize = true, MaximumSize = new Size(570, 0) });
            mapBox.Controls.Add(mapFlow); layout.Controls.Add(mapBox, 0, 4);

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0), WrapContents = false };
            _refresh = new Button { Text = "状態を更新", AutoSize = true };
            _refresh.Click += delegate { try { _device.Refresh(); } catch (Exception ex) { ShowServiceError("状態を更新できませんでした。", ex); } RefreshState(); };
            _startup = new CheckBox { Text = "Windows 起動時に起動", AutoSize = true, Margin = new Padding(16, 7, 4, 4) };
            _startup.Checked = IsStartupEnabled();
            _startup.CheckedChanged += StartupChanged;
            bottom.Controls.Add(_refresh); bottom.Controls.Add(_startup); layout.Controls.Add(bottom, 0, 5);

            _trayMenu = new ContextMenuStrip();
            _trayMenu.Items.Add("ウィンドウを表示", null, delegate { ShowWindow(); });
            _trayMenu.Items.Add("状態を更新", null, delegate { try { _device.Refresh(); } catch (Exception ex) { ShowServiceError("状態を更新できませんでした。", ex); } RefreshState(); });
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add("終了", null, delegate { ExitApplication(); });
            _tray = new NotifyIcon { Text = "Aerox 3 Wireless: 状態を確認中", Icon = SystemIcons.Application, ContextMenuStrip = _trayMenu, Visible = true };
            _tray.DoubleClick += delegate { ShowWindow(); };
            FormClosing += OnFormClosing;
            _device.StateChanged += DeviceStateChanged;
            _pollTimer = new Timer { Interval = 60000 };
            _pollTimer.Tick += delegate { try { _device.Refresh(); } catch { } };
            _pollTimer.Start();
            _mappingButtons.SelectedIndexChanged += delegate { if (_snapshot != null) UpdateMappingControls(_snapshot); };
            _mappingActions.SelectedIndexChanged += delegate
            {
                ButtonMapping selected = _mappingButtons.SelectedItem as ButtonMapping;
                if (selected != null && selected.IsWritable && _mappingActions.SelectedIndex >= 0) { selected.Action = (ButtonAction)_mappingActions.SelectedIndex; UpdateMappingOverview(); }
            };
            Shown += delegate { try { _device.Refresh(); } catch (Exception ex) { ShowServiceError("デバイスの検索を開始できませんでした。", ex); } RefreshState(); };
            RefreshState();
        }

        private void RefreshState()
        {
            DeviceSnapshot s;
            try { s = _device.GetSnapshot(); }
            catch (Exception ex) { ShowServiceError("デバイス状態を取得できませんでした。", ex); return; }
            if (s == null) { _status.Text = "デバイス状態を取得できません。"; return; }
            _snapshot = s;

            string name = String.IsNullOrWhiteSpace(s.DeviceName) ? "Aerox 3 Wireless" : s.DeviceName;
            _status.Text = (s.IsConnected ? "レシーバー検出: " : "利用不可: ") + name + (String.IsNullOrWhiteSpace(s.StatusMessage) ? "" : " — " + s.StatusMessage);
            _battery.Text = !s.CanReadBattery ? "バッテリー: 未対応" : (s.BatteryPercent.HasValue ? "バッテリー: " + s.BatteryPercent.Value + "%" + (s.IsCharging == true ? " (充電中)" : "") : "バッテリー: 取得できません");
            _dpiReadout.Text = !s.CanReadDpi ? "現在の DPI: 読み取り不可" : (s.CurrentDpi.HasValue ? "現在の DPI: " + s.CurrentDpi.Value : "現在の DPI: 取得できません");
            if (s.CurrentDpi.HasValue) _dpiValue.Text = s.CurrentDpi.Value.ToString(CultureInfo.InvariantCulture);
            _dpiValue.Enabled = s.IsConnected && s.CanWriteDpi;
            _applyDpi.Enabled = _dpiValue.Enabled;
            _lightingOn.Enabled = s.IsConnected && !_lightingPending;
            _lightingOff.Enabled = s.IsConnected && !_lightingPending;

            if (s.ButtonMappingsReadable || !_draftMappingsLoaded)
            {
                _mappingButtons.Items.Clear();
                foreach (ButtonMapping m in (s.ButtonMappings ?? new List<ButtonMapping>()).Where(x => x != null)) _mappingButtons.Items.Add(m);
                _mappingButtons.DisplayMember = "DisplayName";
                if (_mappingButtons.Items.Count > 0) _mappingButtons.SelectedIndex = 0;
                _draftMappingsLoaded = _mappingButtons.Items.Count > 0;
                UpdateMappingOverview();
            }
            _mappingButtons.Enabled = s.IsConnected && _mappingButtons.Items.Count > 0;
            UpdateMappingControls(s);
            if (!s.ButtonMappingsReadable) _status.Text += " (割り当ての現在値は未読み取りです。初期案を確認してください)";
            UpdateTray(s, name);
        }

        private void UpdateMappingControls(DeviceSnapshot s)
        {
            ButtonMapping selected = _mappingButtons.SelectedItem as ButtonMapping;
            bool enabled = s.IsConnected && selected != null && selected.IsWritable;
            _mappingActions.Enabled = enabled; _applyMapping.Enabled = enabled;
            if (selected != null) _mappingActions.SelectedIndex = (int)selected.Action;
            else if (_mappingActions.Items.Count > 0) _mappingActions.SelectedIndex = 0;
        }

        private void UpdateTray(DeviceSnapshot s, string name)
        {
            string battery = !s.CanReadBattery ? "電池情報は未対応" : (s.BatteryPercent.HasValue ? s.BatteryPercent.Value + "%" : "電池情報を取得できません");
            _tray.Text = (s.IsConnected ? "レシーバー検出" : "利用不可") + " - " + battery;
            // NotifyIcon tooltip length is limited on older Windows versions.
            if (_tray.Text.Length > 63) _tray.Text = _tray.Text.Substring(0, 63);
            Icon updated = CreateBatteryIcon(s.CanReadBattery ? s.BatteryPercent : null);
            Icon previous = _batteryIcon;
            _batteryIcon = updated;
            _tray.Icon = updated;
            if (previous != null) previous.Dispose();
        }

        private static Icon CreateBatteryIcon(int? percent)
        {
            using (var bitmap = new Bitmap(32, 32))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (var border = new Pen(Color.White, 2F))
            using (var fill = new SolidBrush(percent.HasValue && percent.Value <= 20 ? Color.Firebrick : Color.SeaGreen))
            using (var font = new Font("Arial", 9F, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var textBrush = new SolidBrush(Color.White))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.FillRectangle(fill, 3, 7, 25, 18);
                graphics.DrawRectangle(border, 3, 7, 25, 18);
                graphics.FillRectangle(Brushes.White, 28, 12, 3, 8);
                string label = percent.HasValue ? percent.Value + "%" : "?";
                SizeF size = graphics.MeasureString(label, font);
                graphics.DrawString(label, font, textBrush, Math.Max(1, (32 - size.Width) / 2), Math.Max(1, (32 - size.Height) / 2));
                IntPtr handle = bitmap.GetHicon();
                try { using (Icon source = Icon.FromHandle(handle)) return (Icon)source.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private void ApplyDpi(object sender, EventArgs e)
        {
            if (!_dpiValue.Enabled) return;
            int dpi;
            if (!Int32.TryParse(_dpiValue.Text, NumberStyles.None, CultureInfo.InvariantCulture, out dpi) || dpi < 100 || dpi > 18000 || dpi % 100 != 0)
            { MessageBox.Show(this, "DPI は 100～18000 の範囲で、100 刻みの整数を入力してください。", "入力を確認してください", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (MessageBox.Show(this, "DPI を " + dpi + " に設定します。既存の DPI 段階は置き換えられ、1 段階になります。続行しますか？", "DPI の設定", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string error;
            try { if (!_device.TrySetDpi(dpi, out error)) MessageBox.Show(this, String.IsNullOrWhiteSpace(error) ? "DPIを設定できませんでした。" : error, "設定できません", MessageBoxButtons.OK, MessageBoxIcon.Warning); else RefreshState(); }
            catch (Exception ex) { ShowServiceError("DPIを設定できませんでした。", ex); }
        }

        private void SetLighting(bool enabled)
        {
            if (_lightingPending) return;
            _lightingPending = true;
            _lightingOn.Enabled = false;
            _lightingOff.Enabled = false;
            Task.Run(() =>
            {
                string error = null;
                Exception failure = null;
                bool succeeded = false;
                try { succeeded = _device.TrySetLighting(enabled, out error); }
                catch (Exception ex) { failure = ex; }
                if (IsDisposed) return;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (IsDisposed) return;
                        _lightingPending = false;
                        _lightingOn.Enabled = _snapshot != null && _snapshot.IsConnected;
                        _lightingOff.Enabled = _snapshot != null && _snapshot.IsConnected;
                        if (failure != null) ShowServiceError("ライトを設定できませんでした。", failure);
                        else if (!succeeded) MessageBox.Show(this, String.IsNullOrWhiteSpace(error) ? "ライトを設定できませんでした。" : error, "設定できません", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        else _lightingReadout.Text = (enabled ? "ON" : "OFF") + "を送信済み（実状態は不明）";
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        private void ApplyMapping(object sender, EventArgs e)
        {
            if (_mappingButtons.Items.Count == 0 || !_mappingActions.Enabled || _mappingActions.SelectedIndex < 0) return;
            ButtonMapping selected = _mappingButtons.SelectedItem as ButtonMapping;
            if (selected == null || !selected.IsWritable) return;
            selected.Action = (ButtonAction)_mappingActions.SelectedIndex;
            var draft = new List<ButtonMapping>();
            foreach (ButtonMapping m in _mappingButtons.Items) draft.Add(new ButtonMapping { ButtonIndex = m.ButtonIndex, DisplayName = m.DisplayName, Action = m.Action, IsWritable = m.IsWritable });
            if (!draft.Any(m => m.Action == ButtonAction.LeftClick)) { MessageBox.Show(this, "少なくとも1つのボタンに左クリックを割り当ててください。", "割り当て", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            string review = String.Join(Environment.NewLine, draft.Select(m => m.DisplayName + " → " + ActionLabel(m.Action)).ToArray());
            if (MessageBox.Show(this, "次の全割り当てをデバイスへ送信し、既存の割り当てをすべて置き換えます。\r\n\r\n" + review + "\r\n\r\n続行しますか？", "全割り当ての上書き", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            string error;
            try { if (!_device.TrySetButtonMappings(draft, out error)) MessageBox.Show(this, String.IsNullOrWhiteSpace(error) ? "ボタン割り当てを設定できませんでした。" : error, "設定できません", MessageBoxButtons.OK, MessageBoxIcon.Warning); else RefreshState(); }
            catch (Exception ex) { ShowServiceError("ボタン割り当てを設定できませんでした。", ex); }
        }

        private void StartupChanged(object sender, EventArgs e)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true))
                {
                    if (key == null) throw new InvalidOperationException("スタートアップ設定を開けません。");
                    if (_startup.Checked) key.SetValue("Aerox3WirelessUtility", "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue("Aerox3WirelessUtility", false);
                }
            }
            catch (Exception ex)
            {
                _startup.CheckedChanged -= StartupChanged; _startup.Checked = !_startup.Checked; _startup.CheckedChanged += StartupChanged;
                ShowServiceError("Windows 起動時の設定を変更できませんでした。", ex);
            }
        }

        private static bool IsStartupEnabled()
        {
            try { using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run")) return key != null && key.GetValue("Aerox3WirelessUtility") != null; }
            catch { return false; }
        }

        private void DeviceStateChanged(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((MethodInvoker)RefreshState); } catch (InvalidOperationException) { } }
            else RefreshState();
        }
        private void ShowWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); }
        private void ExitApplication() { _closing = true; Close(); }
        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_closing && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            _device.StateChanged -= DeviceStateChanged; _pollTimer.Stop(); _pollTimer.Dispose(); _tray.Visible = false; _tray.Dispose(); _trayMenu.Dispose(); if (_batteryIcon != null) _batteryIcon.Dispose();
        }
        private void ShowServiceError(string message, Exception ex) { MessageBox.Show(this, message + "\r\n" + ex.Message, "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        private static string ActionLabel(ButtonAction action)
        {
            switch (action)
            {
                case ButtonAction.None: return "なし";
                case ButtonAction.LeftClick: return "左クリック";
                case ButtonAction.RightClick: return "右クリック";
                case ButtonAction.MiddleClick: return "中央クリック";
                case ButtonAction.Back: return "戻る";
                case ButtonAction.Forward: return "進む";
                case ButtonAction.ScrollUp: return "スクロール上";
                case ButtonAction.ScrollDown: return "スクロール下";
                case ButtonAction.DpiCycle: return "DPI 切替";
                default: return action.ToString().Replace("Key", "").Replace("Digit", "");
            }
        }
        private void UpdateMappingOverview()
        {
            _mappingOverview.Items.Clear();
            foreach (ButtonMapping m in _mappingButtons.Items) _mappingOverview.Items.Add(m.DisplayName + "  →  " + ActionLabel(m.Action));
        }
    }
}
