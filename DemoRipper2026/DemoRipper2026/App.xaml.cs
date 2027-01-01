using System.Threading.Tasks;
using System.Windows;

namespace DemoRipper2026
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // The helper Start BO2 leaves beside it: no window. It waits for the app to end, and turns the sound
            // devices back on if the app didn't get to.
            int parent;
            if (e.Args.Length == 2 && e.Args[0] == DemoRipper2026.MainWindow.HelperArgument && int.TryParse(e.Args[1], out parent))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Task.Run(() => SoundDevices.Guard(parent)).ContinueWith(t => Dispatcher.BeginInvoke(new System.Action(Shutdown)));
                return;
            }

            // left off by a run that ended early
            if (SoundDevices.Pending) Task.Run(() => SoundDevices.TurnBackOn());

            new MainWindow().Show();
        }
    }
}
