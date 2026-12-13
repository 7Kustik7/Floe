using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MyNotch.Core
{
    public enum EDataFlow { eRender = 0, eCapture = 1, eAll = 2 }
    public enum ERole { eConsole = 0, eMultimedia = 1, eCommunications = 2 }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PROPERTYKEY { public Guid fmtid; public int pid; }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    internal struct PROPVARIANT { [FieldOffset(0)] public short vt; [FieldOffset(8)] public IntPtr p; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumeratorCom { }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    internal class PolicyConfigClientCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore props);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, IntPtr ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, IntPtr ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, IntPtr ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        [PreserveSig] int GetVolumeStepInfo(out uint step, out uint stepCount);
        [PreserveSig] int VolumeStepUp(IntPtr ctx);
        [PreserveSig] int VolumeStepDown(IntPtr ctx);
        [PreserveSig] int QueryHardwareSupport(out uint mask);
        [PreserveSig] int GetVolumeRange(out float min, out float max, out float inc);
    }

    // Недокументированный, но стабильный интерфейс Windows для смены устройства по умолчанию
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr format);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int def, IntPtr format);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr a, IntPtr b);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, int def, IntPtr a, IntPtr b);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr a);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr mode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr mode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr key, IntPtr value);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr key, IntPtr value);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, ERole role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
    }


    // ----- сеансы записи: кто сейчас пишет звук с микрофона (звонок, голосовое) -----
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr guid, int flags, out IntPtr ctl);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, int flags, out IntPtr vol);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, IntPtr ctx);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, IntPtr ctx);
        [PreserveSig] int GetGroupingParam(out Guid g);
        [PreserveSig] int SetGroupingParam(ref Guid g, IntPtr ctx);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr n);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference(bool opt);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
        [PreserveSig] int GetMeteringChannelCount(out int count);
        [PreserveSig] int GetChannelsPeakValues(int count, IntPtr values);
        [PreserveSig] int QueryHardwareSupport(out int mask);
    }

    public class AudioDevice
    {
        public string Id;
        public string Name;
    }

    public class AudioService
    {
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pvar);

        IMMDeviceEnumerator en;
        IAudioEndpointVolume outVol;
        List<IAudioEndpointVolume> micVols = new List<IAudioEndpointVolume>();
        public string DefaultOutId = "";
        public string DefaultOutName = "";
        public List<AudioDevice> Outputs = new List<AudioDevice>();

        public AudioService()
        {
            try { en = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCom()); }
            catch { en = null; }
        }

        public bool HasOutput { get { return outVol != null; } }
        public bool HasMic { get { return micVols.Count > 0; } }

        static IAudioEndpointVolume ActivateVolume(IMMDevice d)
        {
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object o;
            if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) return null;
            return (IAudioEndpointVolume)o;
        }

        string NameOf(IMMDevice d)
        {
            try
            {
                IPropertyStore ps;
                if (d.OpenPropertyStore(0, out ps) != 0 || ps == null) return "Устройство";
                PROPERTYKEY k = new PROPERTYKEY();
                k.fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0");
                k.pid = 14;
                PROPVARIANT v;
                string name = "Устройство";
                if (ps.GetValue(ref k, out v) == 0)
                {
                    if (v.vt == 31 && v.p != IntPtr.Zero) name = Marshal.PtrToStringUni(v.p);
                    PropVariantClear(ref v);
                }
                return name;
            }
            catch { return "Устройство"; }
        }

        public void Refresh(bool listDevices)
        {
            if (en == null) return;
            // Вывод по умолчанию
            try
            {
                IMMDevice d;
                if (en.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out d) == 0 && d != null)
                {
                    string id;
                    d.GetId(out id);
                    if (id != DefaultOutId || outVol == null)
                    {
                        outVol = ActivateVolume(d);
                        DefaultOutId = id;
                        DefaultOutName = NameOf(d);
                    }
                }
                else { outVol = null; DefaultOutId = ""; DefaultOutName = ""; }
            }
            catch { outVol = null; }

            // Микрофоны по умолчанию (обычный и для связи)
            try
            {
                List<IAudioEndpointVolume> mics = new List<IAudioEndpointVolume>();
                List<string> ids = new List<string>();
                ERole[] roles = new ERole[] { ERole.eConsole, ERole.eCommunications };
                foreach (ERole r in roles)
                {
                    IMMDevice m;
                    if (en.GetDefaultAudioEndpoint(EDataFlow.eCapture, r, out m) == 0 && m != null)
                    {
                        string id;
                        m.GetId(out id);
                        if (!ids.Contains(id))
                        {
                            IAudioEndpointVolume v = ActivateVolume(m);
                            if (v != null) { ids.Add(id); mics.Add(v); }
                        }
                    }
                }
                micVols = mics;
            }
            catch { micVols = new List<IAudioEndpointVolume>(); }

            if (!listDevices) return;
            try
            {
                List<AudioDevice> list = new List<AudioDevice>();
                IMMDeviceCollection col;
                if (en.EnumAudioEndpoints(EDataFlow.eRender, 1, out col) == 0 && col != null)
                {
                    int n;
                    col.GetCount(out n);
                    for (int i = 0; i < n; i++)
                    {
                        IMMDevice d;
                        if (col.Item(i, out d) != 0 || d == null) continue;
                        AudioDevice ad = new AudioDevice();
                        d.GetId(out ad.Id);
                        ad.Name = NameOf(d);
                        list.Add(ad);
                    }
                }
                Outputs = list;
            }
            catch { }
        }

        public float Volume
        {
            get
            {
                float f = 0;
                try { if (outVol != null) outVol.GetMasterVolumeLevelScalar(out f); } catch { }
                return f;
            }
            set
            {
                float v = Math.Max(0f, Math.Min(1f, value));
                try
                {
                    if (outVol == null) return;
                    outVol.SetMasterVolumeLevelScalar(v, IntPtr.Zero);
                    if (v > 0 && Muted) outVol.SetMute(false, IntPtr.Zero);
                }
                catch { }
            }
        }

        public bool Muted
        {
            get
            {
                bool m = false;
                try { if (outVol != null) outVol.GetMute(out m); } catch { }
                return m;
            }
            set { try { if (outVol != null) outVol.SetMute(value, IntPtr.Zero); } catch { } }
        }

        public bool MicMuted
        {
            get
            {
                if (micVols.Count == 0) return false;
                bool m = false;
                try { micVols[0].GetMute(out m); } catch { }
                return m;
            }
        }

        public bool ToggleMic()
        {
            bool target = !MicMuted;
            foreach (IAudioEndpointVolume v in micVols)
            {
                try { v.SetMute(target, IntPtr.Zero); } catch { }
            }
            return target;
        }

        IAudioMeterInformation micMeter;
        string micMeterId = "";

        /// <summary>Текущий уровень голоса на микрофоне (0..1).</summary>
        public float MicLevel()
        {
            if (en == null) return 0;
            try
            {
                IMMDevice m;
                if (en.GetDefaultAudioEndpoint(EDataFlow.eCapture, ERole.eCommunications, out m) != 0 || m == null) return 0;
                string id; m.GetId(out id);
                if (id != micMeterId || micMeter == null)
                {
                    Guid iid = typeof(IAudioMeterInformation).GUID;
                    object o;
                    if (m.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) return 0;
                    micMeter = (IAudioMeterInformation)o;
                    micMeterId = id;
                }
                float p; micMeter.GetPeakValue(out p);
                return p;
            }
            catch { return 0; }
        }

        IAudioMeterInformation outMeter;
        string outMeterId = "";
        long outCheckedAt;

        /// <summary>Что сейчас звучит из колонок (0..1) — для полосы «под бит».</summary>
        public float OutputLevel()
        {
            if (en == null) return 0;
            try
            {
                long now = Environment.TickCount64;
                if (outMeter == null || now - outCheckedAt > 2000)
                {
                    outCheckedAt = now;
                    IMMDevice m;
                    if (en.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out m) != 0 || m == null) return 0;
                    string id; m.GetId(out id);
                    if (id != outMeterId || outMeter == null)
                    {
                        Guid iid = typeof(IAudioMeterInformation).GUID;
                        object o;
                        if (m.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) return 0;
                        outMeter = (IAudioMeterInformation)o;
                        outMeterId = id;
                    }
                }
                float p; outMeter.GetPeakValue(out p);
                return p;
            }
            catch { outMeter = null; return 0; }
        }

        public bool SetDefaultOutput(string id)
        {
            try
            {
                IPolicyConfig pc = (IPolicyConfig)(new PolicyConfigClientCom());
                pc.SetDefaultEndpoint(id, ERole.eConsole);
                pc.SetDefaultEndpoint(id, ERole.eMultimedia);
                pc.SetDefaultEndpoint(id, ERole.eCommunications);
                Refresh(true);
                return true;
            }
            catch { return false; }
        }

        readonly Dictionary<string, IAudioSessionManager2> sessionMgrs = new Dictionary<string, IAudioSessionManager2>();

        /// <summary>Процессы, которые прямо сейчас записывают звук с любого микрофона.</summary>
        public List<uint> CapturingPids()
        {
            var result = new List<uint>();
            if (en == null) return result;
            try
            {
                IMMDeviceCollection col;
                if (en.EnumAudioEndpoints(EDataFlow.eCapture, 1, out col) != 0 || col == null) return result;
                int n; col.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    IMMDevice d;
                    if (col.Item(i, out d) != 0 || d == null) continue;
                    string id; d.GetId(out id);
                    IAudioSessionManager2 mgr;
                    if (!sessionMgrs.TryGetValue(id ?? "", out mgr))
                    {
                        Guid iid = typeof(IAudioSessionManager2).GUID;
                        object o;
                        if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) continue;
                        mgr = (IAudioSessionManager2)o;
                        sessionMgrs[id ?? ""] = mgr;
                    }
                    IAudioSessionEnumerator e;
                    if (mgr.GetSessionEnumerator(out e) != 0 || e == null) continue;
                    int cnt; e.GetCount(out cnt);
                    for (int k = 0; k < cnt; k++)
                    {
                        IAudioSessionControl2 sc;
                        if (e.GetSession(k, out sc) != 0 || sc == null) continue;
                        int state; uint pid;
                        if (sc.GetState(out state) == 0 && state == 1 && sc.GetProcessId(out pid) == 0 && pid != 0 && !result.Contains(pid))
                            result.Add(pid);
                        Marshal.ReleaseComObject(sc);
                    }
                    Marshal.ReleaseComObject(e);
                }
            }
            catch (Exception ex) { if (!captureErrLogged) { captureErrLogged = true; Log.Write("микрофон: не удалось прочитать сеансы записи — " + ex.Message); } }
            if (!captureInfoLogged) { captureInfoLogged = true; Log.Write($"микрофон: найдено активных записей — {result.Count}"); }
            return result;
        }
        static bool captureErrLogged, captureInfoLogged;
    }
}
