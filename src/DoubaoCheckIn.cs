using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Automation;

internal static class DoubaoCheckIn
{
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string Install = Path.Combine(Local, "Doubao", "Application");

    internal static int Run(bool probe, RunContext context)
    {
        if (!probe && Window() == null)
            Process.Start(Path.Combine(Install, "Doubao.exe"));

        var timer = Stopwatch.StartNew();
        bool clicked = false;
        while (timer.Elapsed < TimeSpan.FromSeconds(probe ? 8 : 45))
        {
            try
            {
                var window = Window();
                if (window != null)
                {
                    var controls = Relevant(window);
                    if (probe && controls.Count > 0)
                    {
                        foreach (var element in controls)
                            Console.WriteLine("{0} | {1} | Invoke={2}", element.Current.Name,
                                element.Current.ControlType.ProgrammaticName,
                                element.GetSupportedPatterns().Contains(InvokePattern.Pattern));
                        return 0;
                    }
                    if (!probe && controls.Any(IsReceipt))
                    {
                        return context.Verified(clicked ? "豆包页面已确认签到成功" : "豆包页面显示今天已签到");
                    }
                    var buttons = controls.Where(element => element.Current.Name == "立即签到" &&
                        element.Current.ControlType == ControlType.Button && element.Current.IsEnabled).ToList();
                    if (!probe && !clicked && buttons.Count == 1 &&
                        controls.Any(element => element.Current.Name.StartsWith("今日签到领", StringComparison.Ordinal)))
                    {
                        object action;
                        if (buttons[0].TryGetCurrentPattern(InvokePattern.Pattern, out action) &&
                            buttons[0].Current.Name == "立即签到")
                        {
                            clicked = true;
                            ((InvokePattern)action).Invoke();
                        }
                    }
                }
            }
            catch (ElementNotAvailableException) { }
            Thread.Sleep(300);
        }
        return context.Log(clicked ? "已点签到一次，未能确认到账" : "没有找到可操作的每日签到按钮或已签到状态", 1);
    }

    private static bool IsReceipt(AutomationElement element)
    {
        var name = element.Current.Name;
        return name == "今日已签到" || name == "今日已领取" || name == "今日签到成功" ||
               name == "签到成功" || name.StartsWith("签到成功，", StringComparison.Ordinal);
    }

    private static List<AutomationElement> Relevant(AutomationElement window)
    {
        var named = window.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        return named.Cast<AutomationElement>().Where(element => {
            var name = element.Current.Name;
            return name != null && name.Length <= 60 &&
                (name.Contains("签到") || name == "免费用豆包" || name == "今日已领取");
        }).ToList();
    }

    private static AutomationElement Window()
    {
        var windows = new List<IntPtr>();
        foreach (var process in Process.GetProcessesByName("Doubao"))
        using (process)
        {
            if (process.MainWindowHandle != IntPtr.Zero && process.MainWindowTitle == "豆包" &&
                process.MainModule.FileName.StartsWith(Install + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                windows.Add(process.MainWindowHandle);
        }
        return windows.Count == 1 ? AutomationElement.FromHandle(windows[0]) : null;
    }

}

