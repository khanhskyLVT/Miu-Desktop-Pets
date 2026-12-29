using System;
using System.Runtime.InteropServices;

namespace MiuDesktop;

internal sealed class PlaybackMeter : IDisposable
{
    private const int Loopback = 0x00020000;
    private AudioClient? client;
    private CaptureClient? capture;
    private int channels, sampleBytes, blockAlign;
    private bool floating;
    private byte[] data = [];
    private double nextConnect, bass, bassGain;

    public double Level(double time)
    {
        if (capture is null && time >= nextConnect)
        {
            nextConnect = time + 3;
            try { Connect(); }
            catch (COMException) { Dispose(); }
            catch (NotSupportedException) { Dispose(); }
        }
        if (capture is null)
            return 0;
        double energy = 0;
        int read = 0;
        try
        {
            for (int packet = 0; packet < 32; packet++)
            {
                Marshal.ThrowExceptionForHR(capture.GetNextPacketSize(out uint frames));
                if (frames == 0)
                    break;
                Marshal.ThrowExceptionForHR(capture.GetBuffer(out nint audio, out frames, out uint flags, out _, out _));
                try
                {
                    int size = checked((int)frames * blockAlign);
                    if (data.Length < size)
                        data = new byte[size];
                    bool silence = (flags & 2) != 0 || audio == 0;
                    if (!silence)
                        Marshal.Copy(audio, data, 0, size);
                    for (int frame = 0; frame < size; frame += blockAlign)
                    {
                        double mono = 0;
                        for (int channel = 0; !silence && channel < channels; channel++)
                            mono += Sample(frame + channel * sampleBytes);
                        mono /= channels;
                        bass += (mono - bass) * bassGain;
                        energy += bass * bass * 0.75 + mono * mono * 0.25;
                        read++;
                    }
                }
                finally
                {
                    Marshal.ThrowExceptionForHR(capture.ReleaseBuffer(frames));
                }
            }
        }
        catch (COMException)
        {
            Dispose();
            nextConnect = time + 1;
            return 0;
        }
        return read > 0 ? Math.Sqrt(energy / read) : 0;
    }

    private double Sample(int i)
    {
        if (floating)
            return BitConverter.ToSingle(data, i);
        return sampleBytes switch
        {
            2 => BitConverter.ToInt16(data, i) / 32768.0,
            3 => ((data[i] | data[i + 1] << 8 | data[i + 2] << 16) << 8) / 2147483648.0,
            _ => BitConverter.ToInt32(data, i) / 2147483648.0
        };
    }

    private void Connect()
    {
        var enumerator = (DeviceEnumerator)Activator.CreateInstance(typeof(EnumeratorClass))!;
        try
        {
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 1, out var device));
            try
            {
                Guid iid = typeof(AudioClient).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, 0, out object active));
                client = (AudioClient)active;
                Marshal.ThrowExceptionForHR(client.GetMixFormat(out nint format));
                try
                {
                    ReadFormat(format);
                    Marshal.ThrowExceptionForHR(client.Initialize(0, Loopback, 2_000_000, 0, format, 0));
                }
                finally
                {
                    Marshal.FreeCoTaskMem(format);
                }
                iid = typeof(CaptureClient).GUID;
                Marshal.ThrowExceptionForHR(client.GetService(ref iid, out var service));
                capture = (CaptureClient)service;
                Marshal.ThrowExceptionForHR(client.Start());
            }
            finally { Marshal.ReleaseComObject(device); }
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    private void ReadFormat(nint format)
    {
        ushort kind = (ushort)Marshal.ReadInt16(format);
        channels = Marshal.ReadInt16(format, 2);
        int rate = Marshal.ReadInt32(format, 4);
        blockAlign = Marshal.ReadInt16(format, 12);
        sampleBytes = Marshal.ReadInt16(format, 14) / 8;
        if (kind == 0xFFFE && Marshal.ReadInt16(format, 16) >= 22)
            kind = (ushort)Marshal.ReadInt32(format, 24);
        floating = kind == 3;
        if (channels < 1 || rate < 8000 || sampleBytes * channels != blockAlign ||
            !(floating && sampleBytes == 4 || kind == 1 && sampleBytes is >= 2 and <= 4))
            throw new NotSupportedException("Unsupported Windows playback sample format.");
        bass = 0;
        bassGain = 1 - Math.Exp(-2 * Math.PI * 155 / rate);
    }

    public void Dispose()
    {
        if (client is not null)
            client.Stop();
        if (capture is not null)
            Marshal.ReleaseComObject(capture);
        if (client is not null)
            Marshal.ReleaseComObject(client);
        capture = null;
        client = null;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class EnumeratorClass { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface DeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, uint mask, out nint devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out Device device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface Device
    {
        [PreserveSig] int Activate(ref Guid id, uint context, nint parameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object active);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface AudioClient
    {
        [PreserveSig] int Initialize(int mode, int flags, long bufferDuration, long periodicity, nint format, nint session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint padding);
        [PreserveSig] int IsFormatSupported(int mode, nint format, out nint closest);
        [PreserveSig] int GetMixFormat(out nint format);
        [PreserveSig] int GetDevicePeriod(out long period, out long minimum);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(nint handle);
        [PreserveSig] int GetService(ref Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object value);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface CaptureClient
    {
        [PreserveSig] int GetBuffer(out nint data, out uint frames, out uint flags, out ulong device, out ulong qpc);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}

internal sealed class GeminiBeat
{
    private double fast, baseline, previous, lastBeat = -2, period = 0.5, strength;
    public int Beats { get; private set; }

    public void Sample(double time, double level)
    {
        fast = 0.40 * fast + 0.60 * level;
        baseline = 0.94 * baseline + 0.06 * level;
        double interval = time - lastBeat;
        if (interval >= 0.24 && fast > Math.Max(0.005, baseline * 1.30) &&
            fast - previous > Math.Max(0.0025, baseline * 0.12))
        {
            if (interval <= 0.95)
                period = period * 0.60 + interval * 0.40;
            lastBeat = time;
            strength = Math.Clamp(0.43 + fast * 3, 0.43, 1);
            Beats++;
        }
        previous = fast;
    }

    public double Bounce(double time)
    {
        double age = (time - lastBeat) / period;
        return age >= 0 && age < 1 ? Math.Sin(Math.PI * Math.Pow(age, 0.65)) * strength : 0;
    }
}
