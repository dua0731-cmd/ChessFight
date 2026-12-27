# How long the DirectX 11 compiler takes for a shader, and how much code comes out: whoever opens the project for the first time waits for it, and so does every build.
# Unity is not needed: every *.hlsl in -Folder is one variant's flat text (join/shader_flat.py makes it: includes and macros carried out), compiled by Windows' own
# d3dcompiler_47.dll, all at the same time, one thread each.
#   powershell -NoProfile -ExecutionPolicy Bypass -File shader_time.ps1 -Folder <folder> -Out <file.txt> [-Entry RoomFragment] [-Minutes 6]
param(
    [Parameter(Mandatory = $true)][string]$Folder,
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Entry = 'RoomFragment',
    [int]$Minutes = 6
)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading;
public static class ShaderTime
{
    delegate IntPtr Get(IntPtr self);
    [DllImport("d3dcompiler_47.dll")]
    static extern int D3DCompile(byte[] text, IntPtr size, [MarshalAs(UnmanagedType.LPStr)] string name, IntPtr defines, IntPtr include, [MarshalAs(UnmanagedType.LPStr)] string entry,
        [MarshalAs(UnmanagedType.LPStr)] string target, uint flags, uint more, out IntPtr code, out IntPtr said);
    [DllImport("d3dcompiler_47.dll")]
    static extern int D3DDisassemble(byte[] code, IntPtr size, uint flags, IntPtr comments, out IntPtr text);

    static byte[] Bytes(IntPtr blob)
    {
        if (blob == IntPtr.Zero) return new byte[0];
        IntPtr table = Marshal.ReadIntPtr(blob);
        Get at = (Get)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, 3 * IntPtr.Size), typeof(Get)), size = (Get)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, 4 * IntPtr.Size), typeof(Get));
        byte[] all = new byte[(int)size(blob)];
        Marshal.Copy(at(blob), all, 0, all.Length);
        return all;
    }

    static string One(string path, string entry)
    {
        byte[] text = File.ReadAllBytes(path);
        IntPtr code, said, listing;
        Stopwatch watch = Stopwatch.StartNew();     // 0x1000: half stands for float, as Unity has it
        int result = D3DCompile(text, (IntPtr)text.Length, Path.GetFileName(path), IntPtr.Zero, IntPtr.Zero, entry, "ps_5_0", 0x1000, 0, out code, out said);
        double seconds = watch.Elapsed.TotalSeconds;
        string words = Encoding.UTF8.GetString(Bytes(said)).Trim('\0');
        if (result < 0) return string.Format("{0}: failed after {1:0.0} s: {2}", Path.GetFileName(path), seconds, words.Substring(0, Math.Min(words.Length, 1500)));
        byte[] made = Bytes(code);
        string count = "?";
        if (D3DDisassemble(made, (IntPtr)made.Length, 0, IntPtr.Zero, out listing) >= 0)
            foreach (string line in Encoding.UTF8.GetString(Bytes(listing)).Split('\n')) if (line.Contains("Approximately")) count = line.Trim('/', ' ', '\r', '\0');
        return string.Format("{0}: {1:0.0} s, {2} bytes, {3}", Path.GetFileName(path), seconds, made.Length, count);
    }

    public static string[] All(string[] paths, string entry, int minutes)
    {
        string[] lines = new string[paths.Length];
        Thread[] threads = new Thread[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            int k = i;
            lines[k] = Path.GetFileName(paths[k]) + ": not done after " + minutes + " minutes";
            threads[k] = new Thread(delegate() { try { string line = One(paths[k], entry); lines[k] = line; } catch (Exception e) { lines[k] = Path.GetFileName(paths[k]) + ": " + e.Message; } }, 64 << 20);
            threads[k].IsBackground = true;     // what is not done in time ends with this script
            threads[k].Start();
        }
        DateTime end = DateTime.Now.AddMinutes(minutes);
        foreach (Thread t in threads) { TimeSpan left = end - DateTime.Now; if (left > TimeSpan.Zero) t.Join(left); }
        return (string[])lines.Clone();
    }
}
'@
$files = @(Get-ChildItem -LiteralPath $Folder -Filter '*.hlsl' | Sort-Object Name | ForEach-Object { $_.FullName })
$lines = [ShaderTime]::All($files, $Entry, $Minutes)
[System.IO.File]::WriteAllLines($Out, [string[]]$lines)
$lines | ForEach-Object { Write-Output $_ }
