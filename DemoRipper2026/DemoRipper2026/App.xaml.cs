using System.Windows;

namespace DemoRipper2026
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var window = new MainWindow();
            window.Show();
            if (SoundDevices.Pending) window.RepairSoundDevices();
        }
    }
}
