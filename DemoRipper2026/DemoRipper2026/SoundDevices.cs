using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace DemoRipper2026
{
    /// <summary>
    /// Counts the sound devices that are turned on, and repairs what version 1.3.0 may have left behind.
    ///
    /// That version turned devices off while BO2 started, and wrote them to a file first. If it never got to
    /// turn them back on, the file is still there: this turns them on and removes it. Nothing here turns a
    /// device off.
    /// </summary>
    public static class SoundDevices
    {
        private static readonly string ListPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BO2 Demo Ripper", "sound-devices-off.txt");

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class Enumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int stateMask, out IDeviceList devices);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDeviceList
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int Item(int index, out IDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int state);
        }

        // What Windows' own Sound window uses for "Disable" and "Set default".
        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
        private class Policy { }

        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicy
        {
            void Unused0(); void Unused1(); void Unused2(); void Unused3(); void Unused4();
            void Unused5(); void Unused6(); void Unused7(); void Unused8(); void Unused9();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
        }

        private const int Playback = 0, Recording = 1;
        private const int Active = 1, Disabled = 2;            // DEVICE_STATE_*

        private static List<string> ActiveIds(int flow) { return Ids(flow, Active); }

        private static List<string> Ids(int flow, int state)
        {
            var ids = new List<string>();
            IDeviceList all; int n;
            if (((IEnumerator)new Enumerator()).EnumAudioEndpoints(flow, state, out all) != 0) return ids;
            all.GetCount(out n);
            for (int i = 0; i < n; i++)
            {
                IDevice d; string id;
                if (all.Item(i, out d) == 0 && d.GetId(out id) == 0) ids.Add(id);
            }
            return ids;
        }

        public static int ActiveCount { get { return ActiveIds(Playback).Count + ActiveIds(Recording).Count; } }

        /// <summary>True when 1.3.0 turned devices off and didn't get to turn them back on.</summary>
        public static bool Pending { get { return File.Exists(ListPath); } }

        /// <summary>
        /// What is left to repair: the listed devices that are still turned off, and the default roles that were
        /// theirs. Anything else the user has changed since then stays as it is.
        /// </summary>
        private static void LeftToRepair(string[] lines, ICollection<string> offNow, List<string> turnOn, List<KeyValuePair<int, string>> defaults)
        {
            foreach (string l in lines)
                if (l.StartsWith("off=") && offNow.Contains(l.Substring(4))) turnOn.Add(l.Substring(4));
            foreach (string l in lines)
                if (l.StartsWith("default") && l.Length > 9 && turnOn.Contains(l.Substring(9)))
                    defaults.Add(new KeyValuePair<int, string>(l[7] - '0', l.Substring(9)));
        }

        /// <summary>Turns on what 1.3.0 left off. Returns how many would not come back.</summary>
        public static int TurnBackOn()
        {
            string[] lines = File.ReadAllLines(ListPath);
            var turnOn = new List<string>();
            var defaults = new List<KeyValuePair<int, string>>();
            LeftToRepair(lines, OffNow(), turnOn, defaults);
            int missing = 0;
            if (turnOn.Count > 0)
            {
                var policy = (IPolicy)new Policy();
                foreach (string id in turnOn) policy.SetEndpointVisibility(id, 1);
                Thread.Sleep(1200);                   // Windows brings them up one by one
                foreach (var d in defaults) policy.SetDefaultEndpoint(d.Value, d.Key);
                var still = OffNow();
                missing = turnOn.Count(id => still.Contains(id));
            }
            if (missing == 0)
                try { File.Delete(ListPath); Directory.Delete(Path.GetDirectoryName(ListPath)); } catch { }
            return missing;
        }

        private static HashSet<string> OffNow() { return new HashSet<string>(Ids(Playback, Disabled).Concat(Ids(Recording, Disabled))); }
    }
}
