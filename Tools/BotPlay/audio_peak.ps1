# Measures what a program sends to Windows' audio engine: the peak level of its audio sessions (the bars of the
# volume mixer), polled from before the program starts. It makes no sound and changes nothing.
#
#   pwsh audio_peak.ps1 -Name ChessFightBots -Seconds 60 [-IntervalMs 40] [-Out peaks.json]
#
# Start it first, then the program: sessions are looked for on every poll, on every active playback device. For each
# process it prints whether an audio session was ever seen, the session's state (1 = a stream is running), the
# highest peak (0..1) and when the first non-zero peak came. Exit code 0 = every peak was 0 (or no session at all),
# 3 = some sound was sent, 4 = no process of that name was seen.
param(
    [string]$Name = 'ChessFightBots',
    [double]$Seconds = 60,
    [int]$IntervalMs = 40,
    [string]$Out = ''
)

Add-Type -Language CSharp -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BotAudio
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorComObject { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr props);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator enumerator);
    }

    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid param);
        [PreserveSig] int SetGroupingParam(ref Guid param, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notifications);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notifications);
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference(bool optOut);
    }

    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }

    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute(bool mute, ref Guid context);
        [PreserveSig] int GetMute(out bool mute);
    }

    public sealed class Reading
    {
        public uint Pid;
        public int State;
        public float Peak;
        public float Volume;
        public bool Muted;
    }

    public static class Meter
    {
        // Every audio session on every active playback device, with its process id, state and peak right now.
        public static List<Reading> Read()
        {
            var list = new List<Reading>();
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            IMMDeviceCollection devices;
            if (enumerator.EnumAudioEndpoints(0, 1, out devices) != 0 || devices == null) return list;   // eRender, ACTIVE
            int count;
            devices.GetCount(out count);
            Guid iid = typeof(IAudioSessionManager2).GUID;
            for (int d = 0; d < count; d++)
            {
                IMMDevice device;
                if (devices.Item(d, out device) != 0 || device == null) continue;
                object o;
                if (device.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) continue;
                var manager = (IAudioSessionManager2)o;
                IAudioSessionEnumerator sessions;
                if (manager.GetSessionEnumerator(out sessions) != 0 || sessions == null) continue;
                int n;
                sessions.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    IAudioSessionControl2 s;
                    if (sessions.GetSession(i, out s) != 0 || s == null) continue;
                    var r = new Reading();
                    s.GetProcessId(out r.Pid);
                    s.GetState(out r.State);
                    var meter = s as IAudioMeterInformation;
                    if (meter != null) meter.GetPeakValue(out r.Peak);
                    var volume = s as ISimpleAudioVolume;
                    if (volume != null) { volume.GetMasterVolume(out r.Volume); volume.GetMute(out r.Muted); }
                    list.Add(r);
                    Marshal.ReleaseComObject(s);
                }
                Marshal.ReleaseComObject(sessions);
                Marshal.ReleaseComObject(manager);
                Marshal.ReleaseComObject(device);
            }
            Marshal.ReleaseComObject(devices);
            Marshal.ReleaseComObject(enumerator);
            return list;
        }
    }
}
'@

$seen = @{}        # pid -> record
$others = 0.0      # the highest peak of any other program meanwhile (shows the meter is alive)
$watch = [System.Diagnostics.Stopwatch]::StartNew()
$polls = 0
while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
    $pids = @{}
    foreach ($p in (Get-Process -Name $Name -ErrorAction SilentlyContinue)) {
        $pids[[uint32]$p.Id] = $true
        if (-not $seen.ContainsKey([uint32]$p.Id)) {
            $seen[[uint32]$p.Id] = [ordered]@{ pid = $p.Id; first_seen_s = [math]::Round($watch.Elapsed.TotalSeconds, 2); session = $false; session_at_s = $null; state_max = 0; peak_max = 0.0; first_sound_s = $null; sound_polls = 0; polls = 0; session_volume = $null; session_muted = $null }
        }
    }
    foreach ($r in [BotAudio.Meter]::Read()) {
        if ($pids.ContainsKey($r.Pid)) {
            $rec = $seen[$r.Pid]
            if (-not $rec.session) { $rec.session = $true; $rec.session_at_s = [math]::Round($watch.Elapsed.TotalSeconds, 2) }
            $rec.polls++
            if ($r.State -gt $rec.state_max) { $rec.state_max = $r.State }
            $rec.session_volume = [math]::Round($r.Volume, 3)
            $rec.session_muted = $r.Muted
            if ($r.Peak -gt 0) {
                $rec.sound_polls++
                if ($null -eq $rec.first_sound_s) { $rec.first_sound_s = [math]::Round($watch.Elapsed.TotalSeconds, 2) }
                if ($r.Peak -gt $rec.peak_max) { $rec.peak_max = [double]$r.Peak }
            }
        }
        elseif ($r.Peak -gt $others) { $others = [double]$r.Peak }
    }
    $polls++
    Start-Sleep -Milliseconds $IntervalMs
}

$result = [ordered]@{ name = $Name; seconds = $Seconds; polls = $polls; other_programs_peak_max = [math]::Round($others, 4); processes = @($seen.Values) }
$json = $result | ConvertTo-Json -Depth 5
if ($Out) { Set-Content -LiteralPath $Out -Value $json -Encoding utf8 }
$json
if ($seen.Count -eq 0) { exit 4 }
if (@($seen.Values | Where-Object { $_.peak_max -gt 0 }).Count -gt 0) { exit 3 }
exit 0
