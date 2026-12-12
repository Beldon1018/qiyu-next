using System.Runtime.InteropServices;

namespace Qiyu.Next;

internal sealed record QiyuSystemAudioState(double Volume, bool Muted);

internal sealed class SystemAudioManager
{
    private static readonly Guid EndpointVolumeIid =
        new("5CDF2C82-841E-4546-9722-0CF74078229A");

    public QiyuSystemAudioState? State()
    {
        try
        {
            using var audio = OpenEndpoint();
            if (audio is null) return null;
            if (audio.Volume.GetMasterVolumeLevelScalar(out var volume) < 0) return null;
            if (audio.Volume.GetMute(out var muted) < 0) return null;
            return new QiyuSystemAudioState(Math.Clamp(volume, 0, 1), muted);
        }
        catch
        {
            return null;
        }
    }

    public bool SetVolume(double value)
    {
        try
        {
            using var audio = OpenEndpoint();
            if (audio is null) return false;
            var context = Guid.Empty;
            return audio.Volume.SetMasterVolumeLevelScalar(
                (float)Math.Clamp(value, 0, 1),
                ref context) >= 0;
        }
        catch
        {
            return false;
        }
    }

    public bool ToggleMute()
    {
        try
        {
            using var audio = OpenEndpoint();
            if (audio is null) return false;
            if (audio.Volume.GetMute(out var muted) < 0) return false;
            var context = Guid.Empty;
            return audio.Volume.SetMute(!muted, ref context) >= 0;
        }
        catch
        {
            return false;
        }
    }

    private static AudioEndpoint? OpenEndpoint()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        var success = false;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) < 0 || device is null)
            {
                return null;
            }
            var iid = EndpointVolumeIid;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out var raw) < 0 ||
                raw is not IAudioEndpointVolume volume)
            {
                return null;
            }
            success = true;
            return new AudioEndpoint(volume, device, enumerator);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (!success)
            {
                if (device is not null) Marshal.ReleaseComObject(device);
                if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
            }
        }
    }

    private sealed class AudioEndpoint : IDisposable
    {
        public IAudioEndpointVolume Volume { get; }
        private readonly IMMDevice _device;
        private readonly IMMDeviceEnumerator _enumerator;

        public AudioEndpoint(
            IAudioEndpointVolume volume,
            IMMDevice device,
            IMMDeviceEnumerator enumerator)
        {
            Volume = volume;
            _device = device;
            _enumerator = enumerator;
        }

        public void Dispose()
        {
            Marshal.ReleaseComObject(Volume);
            Marshal.ReleaseComObject(_device);
            Marshal.ReleaseComObject(_enumerator);
        }
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);

        [PreserveSig]
        int GetDevice(string id, out IMMDevice device);

        [PreserveSig]
        int RegisterEndpointNotificationCallback(IntPtr client);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(
            ref Guid iid,
            uint classContext,
            IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);

        [PreserveSig]
        int OpenPropertyStore(uint access, out IntPtr properties);

        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);

        [PreserveSig]
        int GetState(out uint state);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr client);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr client);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
        [PreserveSig] int GetVolumeStepInfo(out uint step, out uint stepCount);
        [PreserveSig] int VolumeStepUp(ref Guid context);
        [PreserveSig] int VolumeStepDown(ref Guid context);
        [PreserveSig] int QueryHardwareSupport(out uint mask);
        [PreserveSig] int GetVolumeRange(out float min, out float max, out float increment);
    }
}
