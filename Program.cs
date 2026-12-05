using System;
using System.Windows.Forms;

namespace SteelSeriesCompatibleTool
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                MessageBox.Show("予期しないエラーが発生しました。\r\n" + e.Exception.Message,
                    "Aerox 3 Wireless ユーティリティ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            try
            {
                IDeviceService device = new DeviceService();
                Application.Run(new MainForm(device));
            }
            catch (Exception ex)
            {
                MessageBox.Show("アプリケーションを起動できませんでした。\r\n" + ex.Message,
                    "Aerox 3 Wireless ユーティリティ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
