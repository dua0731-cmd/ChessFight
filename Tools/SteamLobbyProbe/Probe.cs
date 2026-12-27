using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Steamworks;

[assembly: System.Reflection.AssemblyTitle("Steam lobby probe")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]

namespace SteamLobbyProbe
{
    // The console program. Two PCs with two Steam accounts run it, one as A (opens rooms) and one as B (looks for them), and
    // measure how Steam's lobby search behaves where the capacity study could only guess (Docs/Network/VALIDATION.md, R1196,
    // 2 to 4). README.md says how to use it. Starting it signs into Steam as App ID 480.
    static class Program
    {
        sealed class RealClock : IClock { readonly Stopwatch watch = Stopwatch.StartNew(); public double Now { get { return watch.Elapsed.TotalSeconds; } } }
        sealed class Window : IScreen { public void Say(string line) { Console.WriteLine(line); } }

        static volatile string stop;                                        // why the user wants out
        static readonly ManualResetEvent ended = new ManualResetEvent(false);
        static CtrlHandler handler;                                         // (held: Windows calls it from outside)

        internal static int Main()
        {
            try { Console.Title = "Steam 로비 시험"; } catch (IOException) { }
            // Korean Windows shows Korean as it is. Any other code page cannot.
            if (Console.OutputEncoding.CodePage != 949 && Console.OutputEncoding.CodePage != 65001) try { Console.OutputEncoding = new UTF8Encoding(false); } catch (IOException) { }
            handler = Closing; SetConsoleCtrlHandler(handler, true);
            NoSelecting();
            SetThreadExecutionState(0x80000000 | 0x00000001);              // no sleep while this runs (ends with the program)
            bool wait = true;
            try { Run(); }
            catch (DllNotFoundException) { Console.WriteLine("steam_api64.dll을 찾지 못했습니다. zip 안에서 바로 켜지 말고, 압축을 모두 푼 폴더에서 켜세요."); }
            catch (BadImageFormatException) { Console.WriteLine("steam_api64.dll이 맞지 않습니다. zip을 다시 풀어 보세요."); }
            catch (Exception e) { Console.WriteLine("프로그램 안의 오류로 끝났습니다: " + e.GetType().Name); }
            finally { wait = stop == null; ended.Set(); }
            // (An Enter after the 1, the 2 or the four figures is still lying there: it must not close the window over the results.)
            if (wait) { Forget(); Console.WriteLine(); Console.WriteLine("아무 키나 누르면 닫힙니다."); Key(null); }
            return 0;
        }

        static void Run()
        {
            Console.WriteLine("Steam 로비 시험 프로그램 (판 " + Rules.Version + ")");
            Console.WriteLine();
            Console.WriteLine("이 PC의 Steam으로 방을 만들고 찾아 보며, Steam이 얼마나 빨리 어떻게 답하는지 잽니다.");
            Console.WriteLine("그동안 친구에게 \"Spacewar\" 플레이 중으로 보일 수 있습니다. 우리 게임은 꺼 두세요.");
            Console.WriteLine("멈추려면 Ctrl+C를 누르거나 창을 닫으세요. 그때까지 잰 것은 남습니다.");
            Console.WriteLine();

            // steam_appid.txt and the results live next to the program, wherever it was started from.
            string home = AppDomain.CurrentDomain.BaseDirectory, results = Path.Combine(home, "results");
            Directory.SetCurrentDirectory(home);
            if (!CanWrite(results)) { Console.WriteLine("이 폴더에는 결과를 쓸 수 없습니다. 압축을 푼 폴더를 바탕 화면이나 문서로 옮겨 다시 켜세요."); return; }

            ESteamAPIInitResult begun = Begin();
            if (begun != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
            {
                if (begun == ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient) Console.WriteLine("Steam이 켜져 있지 않습니다. Steam을 켜고 로그인한 뒤 다시 켜세요.");
                else if (begun == ESteamAPIInitResult.k_ESteamAPIInitResult_VersionMismatch) Console.WriteLine("Steam이 오래된 판입니다. Steam을 업데이트한 뒤 다시 켜세요.");
                else Console.WriteLine("Steam에 이어지지 못했습니다. steam_appid.txt가 이 프로그램 옆에 있는지, Steam과 이 프로그램을 둘 다 보통으로(관리자 권한 없이) 켰는지 보세요.");
                return;
            }
            try
            {
                for (var patience = Stopwatch.StartNew(); !SteamUser.BLoggedOn(); Thread.Sleep(50))
                {
                    SteamAPI.RunCallbacks();
                    if (stop != null) return;
                    if (patience.Elapsed.TotalSeconds > 10) { Console.WriteLine("Steam이 서버에 이어져 있지 않습니다. 오프라인 모드인지, 인터넷이 되는지 보고 다시 켜세요."); return; }
                }
                string app = SteamUtils.GetAppID().m_AppId.ToString(CultureInfo.InvariantCulture);
                Console.WriteLine("Steam에 이어졌습니다(앱 번호 " + app + ").");
                Console.WriteLine();
                Console.WriteLine("  1  방을 여는 쪽 (A) : 이쪽을 먼저 고릅니다. 암호 네 자리가 나옵니다.");
                Console.WriteLine("  2  찾는 쪽 (B)      : A 화면의 암호 네 자리를 칩니다.");
                Console.WriteLine();
                Console.Write("이 PC는 몇 번입니까? 1 또는 2를 누르세요: ");
                char which = Key("12");
                if (which == '\0') return;
                Console.WriteLine();
                Measure(which == '1', app, results);
            }
            finally { SteamAPI.Shutdown(); }
        }

        static void Measure(bool opens, string app, string results)
        {
            var clock = new RealClock(); var window = new Window(); var random = new Random();
            string name = "probe_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + (opens ? "_A" : "_B");
            string head = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " · 프로그램 판 " + Rules.Version + " · 앱 번호 " + app + " · " + (opens ? "여는 쪽(A)" : "찾는 쪽(B)이 잼");
            while (true)
            {
                Side side;
                if (opens) side = new Opener(clock, window, random.Next(1000, 10000).ToString(CultureInfo.InvariantCulture), Guid.NewGuid().ToString("N").Substring(0, 8), head);
                else
                {
                    string code = FourFigures();
                    if (code == null) return;
                    side = new Finder(clock, window, code, head);
                }
                while (!side.Finished)
                {
                    SteamAPI.RunCallbacks();
                    if (stop != null) side.Stop(stop); else side.Tick();
                    Thread.Sleep(5);
                }
                var finder = side as Finder;
                if (finder != null && finder.NotFound && stop == null)
                {
                    Console.WriteLine();
                    Console.WriteLine("그 암호의 방을 찾지 못했습니다. A 화면에 암호가 떠 있는지 보고 다시 치세요.");
                    Console.WriteLine("암호가 맞는데도 두세 번 잇달아 못 찾으면, 못 찾는 것 자체가 결과입니다. 그만두고 만든 사람에게 그렇게 알려 주세요.");
                    Forget();
                    continue;
                }
                Save(side, Path.Combine(results, name), name);
                // The goodbye and the leaving are on their way: a moment for them.
                for (var last = Stopwatch.StartNew(); last.ElapsedMilliseconds < 300; Thread.Sleep(10)) SteamAPI.RunCallbacks();
                return;
            }
        }

        static void Save(Side side, string path, string name)
        {
            var utf8 = new UTF8Encoding(true);          // with the mark that tells Notepad and Excel what it is
            File.WriteAllText(path + ".txt", side.Text, utf8); File.WriteAllText(path + ".csv", side.Csv, utf8);
            Console.WriteLine();
            int below = side.Text.IndexOf("[자세히]", StringComparison.Ordinal);
            Console.WriteLine(below < 0 ? side.Text : side.Text.Substring(0, below).TrimEnd());
            Console.WriteLine();
            Console.WriteLine("결과를 이 프로그램 옆의 results 폴더에 남겼습니다. 두 파일을 그대로 넘겨 주세요:");
            Console.WriteLine("  results\\" + name + ".txt");
            Console.WriteLine("  results\\" + name + ".csv");
        }
        static bool CanWrite(string folder)
        {
            try { Directory.CreateDirectory(folder); string file = Path.Combine(folder, "write_test.tmp"); File.WriteAllText(file, ""); File.Delete(file); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // ---- keys ----

        // One of these keys (null: any), or nothing once the user wants out.
        static char Key(string allowed)
        {
            while (stop == null)
            {
                char c = Read();
                if (c != '\0' && (allowed == null || allowed.IndexOf(c) >= 0)) { if (allowed != null) Console.WriteLine(c); return c; }
                Thread.Sleep(15);
            }
            return '\0';
        }
        static char Read()
        {
            if (Console.IsInputRedirected)
            {
                int c = Console.In.Read();
                if (c < 0 && stop == null) stop = "입력이 끝남";
                return c < 0 ? '\0' : (char)c;
            }
            return Console.KeyAvailable ? Console.ReadKey(true).KeyChar : '\0';
        }
        // Drops the keys that were pressed while nobody was asking for one.
        static void Forget() { if (!Console.IsInputRedirected) while (Console.KeyAvailable) Console.ReadKey(true); }
        static string FourFigures()
        {
            Console.Write("A 화면의 암호 네 자리를 치세요: ");
            var typed = new StringBuilder();
            while (typed.Length < 4)
            {
                if (stop != null) return null;
                char c = Read();
                if (c >= '0' && c <= '9') { typed.Append(c); Console.Write(c); }
                else if (c == '\b' && typed.Length > 0) { typed.Length--; Console.Write("\b \b"); }
                else if (c == '\0') Thread.Sleep(15);
            }
            Console.WriteLine(); Console.WriteLine();
            return typed.ToString();
        }

        // Steam's library writes lines of its own on the console as it starts, and one of them is "Caching Steam ID" with the
        // number of the account. It takes hold of the console when it is loaded, at the first call: for that moment the console
        // is nowhere. What this program writes goes on as before (Console.Out has the real one already).
        static ESteamAPIInitResult Begin()
        {
            Console.Out.Flush();
            IntPtr screen = GetStdHandle(-11), errors = GetStdHandle(-12), nowhere = CreateFile("NUL", 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            SetStdHandle(-11, nowhere); SetStdHandle(-12, nowhere);
            try { string message; return SteamAPI.InitEx(out message); }
            finally { SetStdHandle(-11, screen); SetStdHandle(-12, errors); }
        }

        // ---- the window ----

        delegate bool CtrlHandler(int what);
        [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(CtrlHandler handler, bool add);
        [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int which);
        [DllImport("kernel32.dll")] static extern bool SetStdHandle(int which, IntPtr to);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr like);
        [DllImport("kernel32.dll")] static extern bool GetConsoleMode(IntPtr console, out uint mode);
        [DllImport("kernel32.dll")] static extern bool SetConsoleMode(IntPtr console, uint mode);
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint state);

        // Ctrl+C (0) and Ctrl+Break (1) are taken; after the window's cross, a sign-out or a shutdown (2, 5, 6) Windows ends the
        // program as soon as this returns, about five seconds later at the latest: long enough to leave the rooms and to write.
        static bool Closing(int what)
        {
            if (stop == null) stop = "사용자가 멈춤";
            if (what > 1) ended.WaitOne(4500);
            return true;
        }
        // A click into an old console window selects text and freezes the program until a key is pressed: the other PC would hear
        // nothing for so long. Off with it.
        static void NoSelecting()
        {
            IntPtr input = GetStdHandle(-10); uint mode;
            if (GetConsoleMode(input, out mode)) SetConsoleMode(input, (mode & ~0x40u) | 0x80u);
        }
    }
}
