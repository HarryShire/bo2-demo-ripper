using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DemoRipper2026
{
    /// <summary>
    /// More than one clip from one demo: each extra clip has its own pair of
    /// sliders, the folder is named "Mycelium - MAP - 2k dsr noice ns 700 - 715 - 3k scar 810 - 825",
    /// and saving jumps to the first clip, records it, then jumps to the next and records that.
    /// Clip 1 is the window's own fields and ticks; clips 2+ live here.
    /// A chain needs both ticks on every clip: each one is jumped to, recorded from its start tick
    /// and stopped at its end tick, and the takes are saved together into one folder.
    /// </summary>
    public partial class MainWindow
    {
        private const int MaxClips = 5;

        private sealed class ExtraClip
        {
            public int Number;
            public PaperCard Root;
            public TextBlock Title;
            public Canvas Bar;
            public TextBox Kills, Details;
            public TextBlock KillsHint, DetailsHint, RangeText, InText, OutText;
            public Slider StartSlider, EndSlider;
            public int MarkIn = -1, MarkOut = -1;
            public bool SettingFromMark;
            public bool Complete { get { return MarkIn >= 0 && MarkOut >= 0; } }
            public string Words
            {
                get
                {
                    var w = new List<string>();
                    foreach (string s in new[] { Kills.Text, Details.Text }) if (s.Trim().Length > 0) w.Add(s.Trim());
                    return string.Join(" ", w);
                }
            }
        }

        private readonly List<ExtraClip> _extras = new List<ExtraClip>();
        private int _chainIndex = -1;                       // -1: no chain; 0: clip 1; k: _extras[k-1]
        private readonly List<string> _chainTakes = new List<string>();
        private readonly List<string> _chainNotes = new List<string>();
        private bool _flashOn;

        private int ClipCount { get { return 1 + _extras.Count; } }

        // ---------- the clip being recorded in a chain (clip 1 otherwise) ----------
        private int CurIn() { return _chainIndex <= 0 ? In1() : InOf(_extras[_chainIndex - 1]); }
        private int CurOut() { return _chainIndex <= 0 ? Out1() : OutOf(_extras[_chainIndex - 1]); }

        // The Set start / Set end tick buttons stay hidden: a slider's time IS a tick
        // (the on-screen replay clock is tick - 1500 ms, TickSeconds). Numpad * and - still set an
        // exact tick (and move the slider); moving the slider by hand goes back to the slider's time.
        private static int SliderTick(Slider s) { return (int)s.Value * 1000 + TickClockOffsetMs; }
        private bool Clip1Ranged { get { return EndSlider.Value > StartSlider.Value; } }
        private int In1() { return _markIn >= 0 ? _markIn : Clip1Ranged ? SliderTick(StartSlider) : -1; }
        private int Out1() { return _markOut >= 0 ? _markOut : Clip1Ranged ? SliderTick(EndSlider) : -1; }
        private static bool Ranged(ExtraClip c) { return c.EndSlider.Value > c.StartSlider.Value || (c.MarkIn >= 0 && c.MarkOut > c.MarkIn); }
        private static int InOf(ExtraClip c) { return c.MarkIn >= 0 ? c.MarkIn : Ranged(c) ? SliderTick(c.StartSlider) : -1; }
        private static int OutOf(ExtraClip c) { return c.MarkOut >= 0 ? c.MarkOut : Ranged(c) ? SliderTick(c.EndSlider) : -1; }

        private bool AllClipsMarked
        {
            get { return In1() >= 0 && Out1() >= 0 && _extras.All(c => InOf(c) >= 0 && OutOf(c) >= 0); }
        }

        private static string TickLabel(int exact, int derived)
        {
            return exact >= 0 ? "exact, tick " + exact : derived >= 0 ? "" : "not set";
        }

        /// <summary>" - 3k scar 810 - 825" for every extra clip, in order.</summary>
        private string ExtraNameParts()
        {
            var sb = new StringBuilder();
            foreach (ExtraClip c in _extras)
            {
                string w = c.Words;
                sb.Append(" - ").Append((w.Length > 0 ? w + " " : "") + FolderTime((int)c.StartSlider.Value) + " - " + FolderTime((int)c.EndSlider.Value));
            }
            return sb.ToString();
        }

        // ---------- UI ----------

        private void AddClipButton_Click(object sender, RoutedEventArgs e)
        {
            if (ClipCount >= MaxClips) return;
            var c = new ExtraClip { Number = ClipCount + 1 };

            var root = new StackPanel();
            var top = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            c.Title = new TextBlock { Text = "Clip " + c.Number, Style = (Style)Resources["Title"] };
            var remove = new Button { Content = "✕", Padding = new Thickness(9, 3, 9, 3), HorizontalAlignment = HorizontalAlignment.Right, ToolTip = "Remove clip " + c.Number };
            AutomationProperties.SetName(remove, "Remove clip " + c.Number);
            top.Children.Add(c.Title); top.Children.Add(remove);
            root.Children.Add(top);

            var head = new Grid();
            foreach (var w in new[] { new GridLength(76), new GridLength(7), new GridLength(1, GridUnitType.Star) })
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            c.Kills = new TextBox(); c.Details = new TextBox();
            AutomationProperties.SetName(c.Kills, "Kills, clip " + c.Number); AutomationProperties.SetName(c.Details, "Gun and notable animation, clip " + c.Number);
            c.KillsHint = Hint("kills"); c.DetailsHint = Hint("gun, notable animation");
            Put(head, c.Kills, 0); Put(head, c.KillsHint, 0); Put(head, c.Details, 2); Put(head, c.DetailsHint, 2);
            root.Children.Add(head);

            // the same two handles as clip 1's, over a thinner bar
            c.StartSlider = Ends("StartSlider", new Thickness(0, 0, 18, 0), "Start, clip " + c.Number);
            c.EndSlider = Ends("EndSlider", new Thickness(18, 0, 0, 0), "End, clip " + c.Number);
            int from = Math.Max((int)EndSlider.Value, _extras.Count > 0 ? (int)_extras[_extras.Count - 1].EndSlider.Value : 0);
            c.StartSlider.Maximum = c.EndSlider.Maximum = StartSlider.Maximum;
            c.StartSlider.Value = from; c.EndSlider.Value = from;
            c.Bar = new Canvas { Height = 30, Margin = new Thickness(18, 1, 18, 0), VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true };
            c.Bar.SizeChanged += (s, a) => DrawExtraBar(c);
            var track = new Border { Height = 32, Margin = new Thickness(17, 0, 17, 0), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top };
            track.SetResourceReference(Border.BackgroundProperty, "BarTrack");
            track.SetResourceReference(Border.BorderBrushProperty, "FieldEdge");
            var bar = new Grid { Height = 50, Margin = new Thickness(0, 11, 0, 0) };
            bar.Children.Add(track); bar.Children.Add(c.Bar); bar.Children.Add(c.EndSlider); bar.Children.Add(c.StartSlider);
            root.Children.Add(bar);

            var marks = new Grid();
            c.InText = new TextBlock { Style = (Style)Resources["Small"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) };
            c.RangeText = new TextBlock { FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            c.OutText = new TextBlock { Style = (Style)Resources["Small"], VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            marks.Children.Add(c.InText); marks.Children.Add(c.RangeText); marks.Children.Add(c.OutText);
            root.Children.Add(marks);

            c.Root = new PaperCard { Margin = new Thickness(0, 0, 0, 12), Child = root };

            c.Kills.TextChanged += (s, a) => ExtraChanged(c);
            c.Details.TextChanged += (s, a) => ExtraChanged(c);
            c.StartSlider.ValueChanged += (s, a) =>
            {
                if (c.EndSlider.Value < c.StartSlider.Value) c.EndSlider.Value = c.StartSlider.Value;
                if (!c.SettingFromMark && c.MarkIn >= 0 && Clamp(TickSeconds(c.MarkIn)) != (int)c.StartSlider.Value) c.MarkIn = -1;
                ExtraChanged(c);
            };
            c.EndSlider.ValueChanged += (s, a) =>
            {
                if (c.EndSlider.Value < c.StartSlider.Value) c.EndSlider.Value = c.StartSlider.Value;
                if (!c.SettingFromMark && c.MarkOut >= 0 && Clamp(TickSeconds(c.MarkOut)) != (int)c.EndSlider.Value) c.MarkOut = -1;
                ExtraChanged(c);
            };
            remove.Click += (s, a) => RemoveExtra(c);

            _extras.Add(c);
            ExtraClipsPanel.Children.Add(c.Root);
            ExtraChanged(c);
            StatusText.Text = "Clip " + c.Number + " added. Drag its two handles to its start and end (numpad * and - set them exactly from the replay).";
        }

        private Slider Ends(string style, Thickness margin, string name)
        {
            var s = new Slider { Style = (Style)Resources[style], Minimum = 0, Maximum = MaxSeconds, SmallChange = 1, LargeChange = 15, Margin = margin, VerticalAlignment = VerticalAlignment.Top };
            AutomationProperties.SetName(s, name);
            return s;
        }

        /// <summary>The clip's stretch on its own bar.</summary>
        private void DrawExtraBar(ExtraClip c)
        {
            c.Bar.Children.Clear();
            double w = c.Bar.ActualWidth, a = c.StartSlider.Value / c.StartSlider.Maximum * w, b = c.EndSlider.Value / c.EndSlider.Maximum * w;
            if (w < 10 || b <= a) return;
            var span = new System.Windows.Shapes.Rectangle { Width = b - a, Height = c.Bar.Height, IsHitTestVisible = false };
            span.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "BarClip");
            Canvas.SetLeft(span, a);
            c.Bar.Children.Add(span);
        }

        private TextBlock Hint(string text)
        {
            return new TextBlock { Text = text, Style = (Style)Resources["Hint"] };
        }

        private static void Put(Grid g, UIElement e, int col) { Grid.SetColumn(e, col); g.Children.Add(e); }

        private void RemoveExtra(ExtraClip c)
        {
            if (_chainIndex >= 0 || Recording || _armed || _seeking) { Refuse("Not while the clips are recording."); return; }
            _extras.Remove(c);
            ExtraClipsPanel.Children.Remove(c.Root);
            for (int i = 0; i < _extras.Count; i++)
            {
                _extras[i].Number = i + 2;
                _extras[i].Title.Text = "Clip " + _extras[i].Number;
            }
            UpdateNamePreview();
            UpdateMultiUi();
        }

        private void ExtraChanged(ExtraClip c)
        {
            c.KillsHint.Visibility = c.Kills.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            c.DetailsHint.Visibility = c.Details.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            c.RangeText.Text = FormatTime((int)c.StartSlider.Value) + "  →  " + FormatTime((int)c.EndSlider.Value);
            c.InText.Text = TickLabel(c.MarkIn, InOf(c));
            c.OutText.Text = TickLabel(c.MarkOut, OutOf(c));
            DrawExtraBar(c);
            UpdateNamePreview();
            UpdateMultiUi();
        }

        /// <summary>A tick for an extra clip: the live replay tick, on the same demo as clip 1.</summary>
        private void SetExtraMark(ExtraClip c, bool isIn)
        {
            int tick, end;
            if (!TryReadTick(out tick, out end)) { Refuse("No replay tick to mark. Is a demo playing in BO2?"); return; }
            string demo = Mem.ReadAscii(Mem.At(OffFileName), 64);
            if (_markDemo.Length > 0 && demo != _markDemo)
            { Refuse("Clip " + c.Number + "'s ticks must be on the same demo as clip 1."); return; }

            string note = "";
            if (isIn)
            {
                c.MarkIn = tick;
                if (c.MarkOut >= 0 && c.MarkOut < tick) { c.MarkOut = -1; note = " End tick cleared: it was before this start tick."; }
            }
            else
            {
                c.MarkOut = tick;
                if (c.MarkIn >= 0 && c.MarkIn > tick) { c.MarkIn = -1; note = " Start tick cleared: it was after this end tick."; }
            }
            c.SettingFromMark = true;
            try
            {
                if (c.MarkIn >= 0) c.StartSlider.Value = Clamp(TickSeconds(c.MarkIn));
                if (c.MarkOut >= 0) { if (c.EndSlider.Value < c.StartSlider.Value) c.EndSlider.Value = c.StartSlider.Value; c.EndSlider.Value = Clamp(TickSeconds(c.MarkOut)); }
            }
            finally { c.SettingFromMark = false; }
            ExtraChanged(c);
            StatusText.Text = "Clip " + c.Number + ": " + (isIn ? "start" : "end") + " tick set at " + FormatTime(TickSeconds(tick))
                              + " (tick " + tick + ")." + note;
            MarkBeep(isIn ? MarkFeedback.In : MarkFeedback.Out);
        }

        /// <summary>Numpad * and -: the newest extra clip once there is one, clip 1 before that.</summary>
        private void SetMarkFromHotkey(bool isIn)
        {
            if (_extras.Count > 0) SetExtraMark(_extras[_extras.Count - 1], isIn);
            else SetMark(isIn);
        }

        private void ClearExtraMarks()
        {
            foreach (ExtraClip c in _extras) { c.MarkIn = -1; c.MarkOut = -1; ExtraChanged(c); }
        }

        /// <summary>The + and the green pulse on the button that records and saves everything.</summary>
        private void UpdateMultiUi()
        {
            if (AddClipButton == null || RecordButton == null) return;
            bool busy = Recording || _armed || _seeking || _recBusy || _saving || _chainIndex >= 0;
            bool lastDone = _extras.Count == 0 || (InOf(_extras[_extras.Count - 1]) >= 0 && OutOf(_extras[_extras.Count - 1]) >= 0);
            // Always visible; enabled once the last clip has a start and an end.
            bool canQueue = HasClipName && In1() >= 0 && Out1() >= 0 && lastDone && ClipCount < MaxClips && !busy;
            AddClipButton.Visibility = Visibility.Visible;
            AddClipButton.IsEnabled = canQueue;
            AddClipButton.Content = ClipCount >= MaxClips ? "Queue is full (" + MaxClips + " clips)"
                : "+  Queue for Recording   (clip " + (ClipCount + 1) + ")";
            ToolTipService.SetShowOnDisabled(AddClipButton, true);
            // The tooltip says what to do first to make it active: every step, ticked when done, so the
            // way to the button is visible.
            if (canQueue)
                AddClipButton.ToolTip = "Queue clip " + (ClipCount + 1) + " from this demo. FISH records every queued clip in turn and saves them in one folder.";
            else if (busy)
                AddClipButton.ToolTip = "Wait until the recording has finished.";
            else if (ClipCount >= MaxClips)
                AddClipButton.ToolTip = "Up to " + MaxClips + " clips per replay. Remove one with its ✕ to queue another.";
            else
            {
                var steps = new List<string> { "To queue another clip from this replay:" };
                steps.Add((HasClipName ? "  ✓  " : "  ✗  ") + "Name clip 1: type its kills or details (e.g. 2k, dsr noscope).");
                steps.Add((In1() >= 0 && Out1() >= 0 ? "  ✓  " : "  ✗  ")
                          + "Set clip 1's start and end: drag its two handles apart, or press numpad * and - while the replay plays.");
                for (int i = 0; i < _extras.Count; i++)
                    steps.Add((InOf(_extras[i]) >= 0 && OutOf(_extras[i]) >= 0 ? "  ✓  " : "  ✗  ")
                              + "Set clip " + _extras[i].Number + "'s start and end: drag its two handles apart.");
                AddClipButton.ToolTip = string.Join("\n", steps);
            }

            bool takeWaiting = !Recording && _takePath.Length > 0;
            bool ready = !busy && HasClipName && _library.Length > 0
                         && (takeWaiting || (AllClipsMarked && Mem.ModuleBase != IntPtr.Zero));
            SetFlash(ready);
        }

        private void SetFlash(bool on)
        {
            if (on == _flashOn) return;
            _flashOn = on;
            var green = RecordButton.Template == null ? null : RecordButton.Template.FindName("Ready", RecordButton) as UIElement;
            var foil = RecordButton.Template == null ? null : RecordButton.Template.FindName("FoilLayer", RecordButton) as UIElement;
            if (green == null || foil == null) { _flashOn = false; return; }        // not drawn yet: the next look will do it
            if (on)
            {
                // it rests on each colour and crosses quickly, because half maroon and half green is mud; the foil
                // steps back while it is green
                green.BeginAnimation(OpacityProperty, Flash(0, 1));
                foil.BeginAnimation(OpacityProperty, Flash(0.34, 0.1));
                RecordButton.ToolTip = ClipCount > 1
                    ? "Everything is in place: records clips 1-" + ClipCount + " in turn and saves them in one folder (numpad /)."
                    : "Everything is in place: records the clip and rips the demo into its folder (numpad /).";
            }
            else
            {
                green.BeginAnimation(OpacityProperty, null);
                foil.BeginAnimation(OpacityProperty, null);
                RecordButton.ToolTip = "FISH: records the clip(s) and rips the demo into its folder (numpad /).";
            }
        }

        /// <summary>Between two strengths and back, for ever, at a few frames a second: it may run for minutes beside the game.</summary>
        private static DoubleAnimationUsingKeyFrames Flash(double rest, double lit)
        {
            var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(2.2), RepeatBehavior = RepeatBehavior.Forever };
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(rest, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(rest, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.85))));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(lit, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.1))));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(lit, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.95))));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(rest, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.2))));
            Timeline.SetDesiredFrameRate(a, 15);
            return a;
        }

        // ---------- the chain ----------

        /// <summary>Called by BeginTake before anything is captured. False (with a status) refuses the take.</summary>
        private bool StartChainIfAny()
        {
            _chainTakes.Clear();
            _chainNotes.Clear();
            if (_extras.Count == 0) { _chainIndex = -1; return true; }
            if (!AllClipsMarked) { Refuse("Give every clip a start and an end (clip 1 and clips 2-" + ClipCount + ")."); return false; }
            _chainIndex = 0;
            return true;
        }

        /// <summary>A chain take ended with a file: on to the next clip, or save them all.</summary>
        private bool ChainTookTake(string path)
        {
            if (_chainIndex < 0) return false;
            if (path == null) { AbortChain("Clip " + (_chainIndex + 1) + " didn't finish its file."); return false; }
            _chainTakes.Add(path);
            _chainNotes.Add(_takeNote);
            if (_chainIndex < _extras.Count)
            {
                _chainIndex++;
                NextChainTake();
                return true;
            }
            _chainIndex = -1;                                // all recorded: save as one
            _takePath = _chainTakes[0];
            _takeNote = string.Join("\r\n", _chainNotes.Select((n, i) => "clip " + (i + 1) + ": " + n.Replace("\r\n", "; ")));
            SaveClip(true);
            return true;
        }

        private void NextChainTake()
        {
            IRecorder rec = _active;
            string takeBase = Path.Combine(_library, TakesFolder,
                "take " + DateTime.Now.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture) + " clip " + (_chainIndex + 1));
            _takeBase = takeBase;
            _takePath = "";
            _takeNote = "";
            SetRecBusy(true, "Clip " + _chainIndex + " recorded. Getting clip " + (_chainIndex + 1) + " of " + ClipCount + " ready…");
            var t = new Thread(() =>
            {
                string error = null;
                try { rec.Prepare(takeBase); } catch (Exception ex) { error = ex.Message; }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    SetRecBusy(false, null);
                    if (error != null) { AbortChain("Couldn't get clip " + (_chainIndex + 1) + " ready: " + error); return; }
                    JumpAndArm();
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private void AbortChain(string why)
        {
            int done = _chainTakes.Count;
            _chainIndex = -1;
            _capture = null;
            Refuse(why + (done > 0
                ? " The " + done + " clip(s) already recorded stay in " + Path.Combine(_library, TakesFolder) + "."
                : ""));
            _chainTakes.Clear();
            _chainNotes.Clear();
            UpdateRecordUi();
        }

        /// <summary>The chain's takes, each with the name of its own clip, for SaveClip.</summary>
        private List<KeyValuePair<string, string>> ChainFiles(string player, string mapToken)
        {
            var list = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < _chainTakes.Count; i++)
            {
                string words, s, e;
                if (i == 0)
                {
                    var w = new List<string>();
                    foreach (string x in new[] { KillsBox.Text, DetailsBox.Text }) if (x.Trim().Length > 0) w.Add(x.Trim());
                    words = string.Join(" ", w); s = FolderTime((int)StartSlider.Value); e = FolderTime((int)EndSlider.Value);
                }
                else
                {
                    ExtraClip c = _extras[i - 1];
                    words = c.Words; s = FolderTime((int)c.StartSlider.Value); e = FolderTime((int)c.EndSlider.Value);
                }
                var parts = new List<string>();
                foreach (string p in new[] { player, mapToken }) if (!string.IsNullOrEmpty(p) && p.Trim().Length > 0) parts.Add(p.Trim());
                parts.Add((words.Length > 0 ? words + " " : "") + s + " - " + e);
                list.Add(new KeyValuePair<string, string>(_chainTakes[i], Sanitise(string.Join(" - ", parts))));
            }
            return list;
        }

        /// <summary>clip.txt lines for clips 2+: part2=..., part2_start=..., ticks, preview file.</summary>
        private List<string> ExtraManifestLines(List<string> previews)
        {
            var lines = new List<string>();
            CultureInfo inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < _extras.Count; i++)
            {
                ExtraClip c = _extras[i];
                string k = "part" + c.Number;
                lines.Add(k + "=" + c.Words);
                lines.Add(k + "_start=" + FormatTime((int)c.StartSlider.Value));
                lines.Add(k + "_end=" + FormatTime((int)c.EndSlider.Value));
                if (InOf(c) >= 0) lines.Add(k + "_start_tick=" + InOf(c).ToString(inv));
                if (OutOf(c) >= 0) lines.Add(k + "_end_tick=" + OutOf(c).ToString(inv));
                if (previews != null && i + 1 < previews.Count && !string.IsNullOrEmpty(previews[i + 1])) lines.Add(k + "_preview=" + previews[i + 1]);
            }
            if (_extras.Count > 0) lines.Insert(0, "clips=" + ClipCount.ToString(inv));
            return lines;
        }
    }
}
