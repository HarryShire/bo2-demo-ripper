using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace DemoRipper2026
{
    /// <summary>
    /// BO2 closes itself while starting when Windows has many sound devices turned on. It only looks at
    /// them as it starts, so they can be off for that moment and on again once it runs.
    ///
    /// The devices turned off are written to a file first, in this user's own app data. The file goes once
    /// they are all back on, so if anything ends early (the PC restarting included) the small helper the
    /// app leaves, or the next start of any copy of the app, finds the file and turns them on.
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
            [PreserveSig] int EnumAudioEndpoints(int flow, int stateMask, out ICollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICollection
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
            ICollection all; int n;
            if (((IEnumerator)new Enumerator()).EnumAudioEndpoints(flow, state, out all) != 0) return ids;
            all.GetCount(out n);
            for (int i = 0; i < n; i++)
            {
                IDevice d; string id;
                if (all.Item(i, out d) == 0 && d.GetId(out id) == 0) ids.Add(id);
            }
            return ids;
        }

        private static string DefaultId(int flow, int role)
        {
            IDevice d; string id;
            return ((IEnumerator)new Enumerator()).GetDefaultAudioEndpoint(flow, role, out d) == 0 && d.GetId(out id) == 0 ? id : "";
        }

        public static int ActiveCount { get { return ActiveIds(Playback).Count + ActiveIds(Recording).Count; } }

        /// <summary>True when devices this app turned off haven't been turned back on.</summary>
        public static bool Pending { get { return File.Exists(ListPath); } }

        /// <summary>
        /// Turns off every device but the two BO2 can use: the one Windows plays sound on, and the default
        /// microphone. Returns how many went off.
        /// </summary>
        public static int TurnOffExtras()
        {
            if (Pending) TurnBackOn();
            string play = DefaultId(Playback, 0), talk = DefaultId(Recording, 0);
            var off = ActiveIds(Playback).Concat(ActiveIds(Recording)).Where(id => id != play && id != talk).ToList();
            var lines = off.Select(id => "off=" + id).ToList();
            for (int flow = 0; flow < 2; flow++)
                for (int role = 0; role < 3; role++)
                    lines.Add("default" + role + "=" + DefaultId(flow, role));
            Directory.CreateDirectory(Path.GetDirectoryName(ListPath));
            File.WriteAllLines(ListPath, lines);

            var policy = (IPolicy)new Policy();
            foreach (string id in off) policy.SetEndpointVisibility(id, 0);
            return off.Count;
        }

        /// <summary>For the helper: waits until the app that turned them off has ended or finished, and then makes sure.</summary>
        public static void Guard(int parent)
        {
            for (int i = 0; i < 240 && Pending; i++)
            {
                try { if (Process.GetProcessById(parent).HasExited) break; }
                catch (ArgumentException) { break; }          // gone
                Thread.Sleep(500);
            }
            if (Pending) TurnBackOn();
        }

        /// <summary>Turns them back on, with the same defaults. Returns how many would not come back.</summary>
        public static int TurnBackOn()
        {
            string[] lines;
            try { lines = File.ReadAllLines(ListPath); } catch { return 0; }
            var policy = (IPolicy)new Policy();
            var off = lines.Where(l => l.StartsWith("off=")).Select(l => l.Substring(4)).ToList();
            foreach (string id in off) policy.SetEndpointVisibility(id, 1);
            Thread.Sleep(1200);                       // Windows brings them up one by one
            foreach (string l in lines)
                if (l.StartsWith("default") && l.Length > 9) policy.SetDefaultEndpoint(l.Substring(9), l[7] - '0');
            // one unplugged in the meantime is not ours to bring back, only one that is still turned off
            var still = new HashSet<string>(Ids(Playback, Disabled).Concat(Ids(Recording, Disabled)));
            int missing = off.Count(id => still.Contains(id));
            if (missing == 0)
                try { File.Delete(ListPath); Directory.Delete(Path.GetDirectoryName(ListPath)); } catch { }
            return missing;
        }
    }
}
