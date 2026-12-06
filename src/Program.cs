using System;
using System.IO;
using System.Linq;
using System.Threading;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--help")
        {
            Usage();
            return 0;
        }
        bool check = args.Contains("--check");
        var choices = args.Where(arg => arg != "--check").ToArray();
        string app = choices.Length == 0 ? "all" : choices[0].ToLowerInvariant();
        if (choices.Length > 1 || args.Count(arg => arg == "--check") > 1 ||
            (app != "all" && app != "workbuddy" && app != "doubao" && app != "trae"))
        {
            Usage();
            return 2;
        }

        int result = 0;
        if (app == "all" || app == "workbuddy")
            result |= RunApp("WorkBuddyCheckIn", check, WorkBuddyCheckIn.Run);
        if (app == "all" || app == "doubao")
            result |= RunApp("DoubaoCheckIn", check, DoubaoCheckIn.Run);
        if (app == "all" || app == "trae")
            result |= RunApp("TraeCheckIn", check, TraeCheckIn.Run);
        return result == 0 ? 0 : 1;
    }

    private static void Usage()
    {
        Console.WriteLine("DesktopCheckIn.exe [all|workbuddy|doubao|trae] [--check]");
    }

    private static int RunApp(string name, bool check, Func<bool, RunContext, int> run)
    {
        Console.WriteLine("[" + name + "]");
        try
        {
            using (var mutex = new Mutex(false, @"Local\" + name))
            {
                try
                {
                    if (!mutex.WaitOne(0))
                    {
                        Console.WriteLine("已有一个签到进程正在运行。");
                        return 1;
                    }
                }
                catch (AbandonedMutexException) { }

                try
                {
                    var context = new RunContext(name);
                    if (!check && context.HasReceipt())
                        return context.Log("今日已确认签到，跳过", 0);
                    try { return run(check, context); }
                    catch (Exception ex) { return context.Log("运行失败：" + ex.GetType().Name, 1); }
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("无法读取或记录本地运行状态：" + ex.GetType().Name);
            return 1;
        }
    }
}

internal sealed class RunContext
{
    private readonly string directory;
    private readonly string receipt;
    private readonly string today = DateTime.Today.ToString("yyyy-MM-dd");

    internal RunContext(string name)
    {
        directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
        Directory.CreateDirectory(directory);
        receipt = Path.Combine(directory, "last-verified-day.txt");
    }

    internal bool HasReceipt()
    {
        return File.Exists(receipt) && File.ReadAllText(receipt).Trim() == today;
    }

    internal int Verified(string message)
    {
        File.WriteAllText(receipt, today);
        return Log(message, 0);
    }

    internal int Log(string message, int result)
    {
        Console.WriteLine(message);
        File.AppendAllText(Path.Combine(directory, "check-in.log"),
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine);
        return result;
    }
}
