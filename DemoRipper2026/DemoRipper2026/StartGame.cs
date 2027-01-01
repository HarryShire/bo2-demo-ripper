using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;

namespace DemoRipper2026
{
    /// <summary>Start BO2: through Steam, with the extra sound devices off until it is up (SoundDevices.cs).</summary>
    public partial class MainWindow
    {
        private const string SteamUrl = "steam://rungameid/202990";
        private const int GameUpSeconds = 15;      // it closes within about 11 s when it is going to
        public const string HelperArgument = "--sound-back-on";
        private bool _startingGame, _startGameAsked;

        private async void StartGameButton_Click(object sender, RoutedEventArgs e)
        {
            if (_startingGame) return;
            if (Process.GetProcessesByName("t6mp").Length > 0) { StatusText.Text = "BO2 is already running."; return; }
            if (Process.GetProcessesByName("steam").Length == 0)
            {
                // the devices would be off for as long as Steam takes to open
                try { Process.Start("steam://open/main"); StatusText.Text = "Opening Steam. Press Start BO2 again once it is up."; }
                catch (Exception ex) { StatusText.Text = "Couldn't open Steam: " + ex.Message; }
                return;
            }
            if (!_startGameAsked)
            {
                var ok = MessageBox.Show(this,
                    "BO2 can close by itself while starting when Windows has many sound devices turned on.\n\n"
                    + "Start BO2 turns off all of them but your default speakers and microphone, starts the game through Steam, and turns "
                    + "them back on about " + (GameUpSeconds + 5) + " seconds later.\n\n"
                    + "Don't use it during a call, while something is recording sound, or with a sound mixer that plays through another device: "
                    + "they can lose their sound.\n\nStart BO2 now?",
                    "Start BO2", MessageBoxButton.OKCancel, MessageBoxImage.Information);
                if (ok != MessageBoxResult.OK) return;
                _startGameAsked = true;
            }

            _startingGame = true;
            StartGameButton.IsEnabled = false;
            bool up = false; int missing = 0; string error = null;
            try
            {
                int off = await Task.Run(() => SoundDevices.TurnOffExtras());
                // if this app is closed or ends before they are back, the helper turns them on
                Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                    HelperArgument + " " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
                StatusText.Text = "Starting BO2. " + off + " sound devices are off for a moment.";
                Process.Start(SteamUrl);
                up = await GameStaysUp();
            }
            catch (Exception ex) { error = ex.Message; }
            try { missing = await Task.Run(() => SoundDevices.TurnBackOn()); }
            catch (Exception ex) { error = error ?? ex.Message; }

            _startingGame = false;
            StartGameButton.IsEnabled = true;
            string sound = missing == 0 ? " Your sound devices are back on."
                : " " + missing + " sound devices didn't come back on: turn them on in Windows' Sound settings.";
            StatusText.Text = (error != null ? "Couldn't start BO2: " + error + "." : up ? "BO2 is running." : "BO2 didn't stay open.") + sound;
        }

        /// <summary>Waits for the game, then until it has run for a while. False when it never came or closed.</summary>
        private static async Task<bool> GameStaysUp()
        {
            var clock = Stopwatch.StartNew();
            while (Process.GetProcessesByName("t6mp").Length == 0)
            {
                if (clock.Elapsed.TotalSeconds > 45) return false;     // Steam may have to update it first
                await Task.Delay(250);
            }
            clock.Restart();
            while (clock.Elapsed.TotalSeconds < GameUpSeconds)
            {
                await Task.Delay(250);
                if (Process.GetProcessesByName("t6mp").Length == 0) return false;
            }
            return true;
        }
    }
}
