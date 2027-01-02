using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;

namespace DemoRipper2026
{
    /// <summary>
    /// Start BO2, through Steam. If it closes by itself while starting, a card says what usually helps. The app
    /// changes nothing on the computer for it: the steps are the user's, or their own AI agent's.
    /// </summary>
    public partial class MainWindow
    {
        private const string SteamUrl = "steam://rungameid/202990";
        private const string GameProcess = "t6mp";
        private const int ComesUpSeconds = 120;    // Steam may have to open or update it first
        private const int StaysUpSeconds = 30;     // when it is going to close, it does so within about 11 s
        private bool _startingGame;

        private enum GameStart { NeverCame, Closed, Running }

        private async void StartGameButton_Click(object sender, RoutedEventArgs e)
        {
            if (_startingGame) return;
            if (GameIsUp()) { StatusText.Text = "BO2 is already running."; return; }

            _startingGame = true;
            StartGameButton.IsEnabled = false;
            bool followedCard = CrashPanel.Visibility == Visibility.Visible && SoundSettingsButton.Visibility == Visibility.Visible;
            CrashPanel.Visibility = Visibility.Collapsed;
            try
            {
                StatusText.Text = "Starting BO2 through Steam.";
                Process.Start(SteamUrl);
                GameStart result = await WatchGameStart(ComesUpSeconds, StaysUpSeconds);
                if (result == GameStart.Closed) ShowCrashPanel(SoundDevicesOn());
                StatusText.Text = result == GameStart.Running
                        ? "BO2 is running." + (followedCard ? " If you turned sound devices off, you can turn them back on now." : "")
                    : result == GameStart.Closed ? "BO2 closed while it was starting. What can help is at the top of this window."
                    : "BO2 hasn't started yet. Steam may be updating it or asking you something.";
            }
            catch (Exception ex) { StatusText.Text = "Couldn't start BO2: " + ex.Message; }
            finally
            {
                _startingGame = false;
                StartGameButton.IsEnabled = true;
            }
        }

        /// <summary>Once, for someone whose sound devices version 1.3.0 turned off and never turned back on.</summary>
        internal async void RepairSoundDevices()
        {
            bool all = false;
            try { all = await Task.Run(() => SoundDevices.TurnBackOn()) == 0; } catch { }
            StatusText.Text = all ? "Checked the sound devices version 1.3.0 had turned off: they are on."
                : "Some sound devices that version 1.3.0 turned off didn't come back on. Turn them on in Windows' Sound settings.";
        }

        private static int SoundDevicesOn() { try { return SoundDevices.ActiveCount; } catch { return 0; } }

        private static bool GameIsUp()
        {
            Process[] all = Process.GetProcessesByName(GameProcess);
            foreach (Process p in all) p.Dispose();
            return all.Length > 0;
        }

        /// <summary>Waits for the game to come up, then until it has run for a while or is gone.</summary>
        private static async Task<GameStart> WatchGameStart(int comesUpSeconds, int staysUpSeconds)
        {
            var clock = Stopwatch.StartNew();
            while (!GameIsUp())
            {
                if (clock.Elapsed.TotalSeconds > comesUpSeconds) return GameStart.NeverCame;
                await Task.Delay(250);
            }
            clock.Restart();
            while (clock.Elapsed.TotalSeconds < staysUpSeconds)
            {
                await Task.Delay(250);
                if (GameIsUp()) continue;
                await Task.Delay(3000);            // gone for good, or only started again?
                if (!GameIsUp()) return GameStart.Closed;
            }
            return GameStart.Running;
        }

        // ---- when it closed ----

        private int _soundDevicesOn;

        private void ShowCrashPanel(int soundDevicesOn)
        {
            _soundDevicesOn = soundDevicesOn;
            bool few = soundDevicesOn <= 2;        // it has started with two
            CrashText.Text = few
                ? "Did you close it yourself? Then ignore this. If not, let Steam check its files: right-click BO2 in Steam, Properties, "
                  + "Installed Files, Verify integrity of game files."
                : "Did you close it yourself? Then ignore this. If not, a possible reason is the sound devices: Windows has " + soundDevicesOn
                  + " turned on, and BO2 can close while starting when there are many. It only looks at them while it starts.\n\n"
                  + "Turn off the ones you don't use in Windows' Sound settings, start BO2, and turn them back on once it runs. "
                  + "(If they are gone from the list, right-click in it and tick Show Disabled Devices.) Keep your speakers on, or BO2 stays silent. "
                  + "Don't do it during a call, a recording, or with a sound mixer running.\n\n"
                  + "If that doesn't help, let Steam verify BO2's files. This app doesn't change any of it for you.";
            SoundSettingsButton.Visibility = few ? Visibility.Collapsed : Visibility.Visible;
            CopyForAgentButton.Visibility = SoundSettingsButton.Visibility;
            CrashPanel.Visibility = Visibility.Visible;
            CrashPanel.BringIntoView();
        }

        private void SoundSettingsButton_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start("control.exe", "mmsys.cpl"); }
            catch (Exception ex) { StatusText.Text = "Couldn't open the Sound settings: " + ex.Message; }
        }

        private void CopyForAgentButton_Click(object sender, RoutedEventArgs e)
        {
            try { Clipboard.SetText(AgentText(_soundDevicesOn)); StatusText.Text = "Copied. Paste it to your AI agent."; }
            catch (Exception ex) { StatusText.Text = "Couldn't copy: " + ex.Message; }
        }

        private void CrashCloseButton_Click(object sender, RoutedEventArgs e) { CrashPanel.Visibility = Visibility.Collapsed; }

        private static string AgentText(int soundDevicesOn)
        {
            return string.Join("\r\n", new[]
            {
                "Call of Duty: Black Ops II multiplayer (Steam, t6mp.exe) closes by itself a few seconds after starting on this PC. Ask me whether it showed an error message; if it did, start from that.",
                "",
                "A possible reason: Windows has " + soundDevicesOn + " sound devices turned on, playback and recording together. BO2 has closed this way with 20 "
                    + "turned on and started with 2. The exact limit isn't known. It only looks at them while it starts, so they can all go back on afterwards.",
                "",
                "Please help me start it, in this order:",
                "1. List the playback and recording devices that are turned on, and which are the defaults. Ask me which ones may go off for a minute. Change nothing before I answer.",
                "2. Ask me whether I'm in a call, recording, or using a sound mixer such as Voicemeeter. If I am, wait until I say it's fine: those can lose their sound.",
                "3. Before changing anything, save the names and ids of the devices you'll turn off, and every default device, to a file, and tell me where it is.",
                "4. Turn off only the ones I agreed to, the way Disable does in Windows' Sound window. Don't uninstall devices or drivers. Keep my default speakers on: "
                    + "with no playback device BO2 starts but stays silent.",
                "5. Open steam://rungameid/202990 and wait until t6mp.exe has been running for 30 seconds.",
                "6. Whether it worked or not, turn every device in the file back on, set the same defaults again, compare with the file, and ask me whether I can hear sound. "
                    + "A mixer may need its audio engine restarted.",
                "",
                "If BO2 still closes with only a few devices on, sound devices probably aren't the reason. Then suggest Steam's \"Verify integrity of game files\"."
            });
        }
    }
}
