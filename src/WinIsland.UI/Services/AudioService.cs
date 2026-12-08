using System;
using System.Runtime.InteropServices;

namespace WinIsland.UI.Services;

/// <summary>
/// System volume control via Windows Core Audio COM API with two-way notification sync.
/// </summary>
public class AudioService : IDisposable
{
    private IAudioEndpointVolume? _volume;
    private AudioEndpointVolumeCallback? _callback;
    private bool _disposed;

    public event Action<float, bool>? VolumeChanged;

    public AudioService()
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var device);
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 1 /* CLSCTX_INPROC_SERVER */, IntPtr.Zero, out var obj);
            _volume = (IAudioEndpointVolume)obj;

            _callback = new AudioEndpointVolumeCallback(this);
            _volume.RegisterControlChangeNotify(_callback);
        }
        catch
        {
            _volume = null;
        }
    }

    public bool IsAvailable => _volume != null;

    public float GetVolume()
    {
        if (_volume == null) return 0;
        _volume.GetMasterVolumeLevelScalar(out float level);
        return level;
    }

    public void SetVolume(float level)
    {
        if (_volume == null) return;
        var guid = Guid.Empty;
        _volume.SetMasterVolumeLevelScalar(Math.Clamp(level, 0f, 1f), ref guid);
    }

    public bool GetMute()
    {
        if (_volume == null) return false;
        _volume.GetMute(out bool mute);
        return mute;
    }

    public void SetMute(bool mute)
    {
        if (_volume == null) return;
        var guid = Guid.Empty;
        _volume.SetMute(mute, ref guid);
    }

    internal void OnNotifyCallback(IntPtr pNotify)
    {
        if (_volume == null) return;
        try
        {
            float vol = GetVolume();
            bool mute = GetMute();
            VolumeChanged?.Invoke(vol, mute);
        }
        catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_volume != null)
        {
            if (_callback != null)
            {
                try { _volume.UnregisterControlChangeNotify(_callback); } catch { }
            }
            Marshal.ReleaseComObject(_volume);
        }
    }

    // ── COM Interop Declarations ────────────────────────────

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(uint dataFlow, uint dwStateMask, out IntPtr ppDevices);
        [PreserveSig] int GetDefaultAudioEndpoint(uint dataFlow, uint role, out IMMDevice ppEndpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams,
                                   [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8560-E5D526DCE4C1")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr pNotify);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
        [PreserveSig] int GetChannelCount(out uint pnChannelCount);
        [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
        [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    private class AudioEndpointVolumeCallback : IAudioEndpointVolumeCallback
    {
        private readonly AudioService _service;
        public AudioEndpointVolumeCallback(AudioService service) => _service = service;

        public int OnNotify(IntPtr pNotify)
        {
            _service.OnNotifyCallback(pNotify);
            return 0; // S_OK
        }
    }
}
