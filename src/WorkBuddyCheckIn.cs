using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Automation;

internal static class WorkBuddyCheckIn
{
    private static readonly string Install = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "WorkBuddy");

    internal static int Run(bool check, RunContext context)
    {
        if (!check) return Claim(context);
        var window = FindWindow();
        if (window == null || !File.Exists(Path.Combine(Install, "WorkBuddy.exe")))
            return context.Log("未找到 WorkBuddy 主窗口或启动程序", 1);
        var home = new PropertyCondition(AutomationElement.NameProperty, "新建任务");
        for (int attempt = 0; attempt < 8; attempt++)
        {
            if (window.FindFirst(TreeScope.Descendants, home) != null)
                return context.Log("已识别 WorkBuddy 中文主界面", 0);
            Thread.Sleep(250);
        }
        return context.Log("已识别 WorkBuddy 主窗口，但未读到「新建任务」", 1);
    }
    private static int Claim(RunContext context)
    {
        if (FindWindow() == null)
            Process.Start(Path.Combine(Install, "WorkBuddy.exe"));

        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(80))
        {
            try
            {
                var window = FindWindow();
                if (window != null && HasText(window, "Buddy加油站"))
                {
                    if (HasText(window, "今日已领取") || HasText(window, "已领取", "go"))
                        return context.Verified("页面显示今日已领取");

                    var button = Find(window, "立即领取", "go", ControlType.Button);
                    object action;
                    if (button != null && button.Current.IsEnabled &&
                        button.TryGetCurrentPattern(InvokePattern.Pattern, out action) &&
                        button.Current.Name == "立即领取" && !button.Current.IsOffscreen)
                    {
                        ((InvokePattern)action).Invoke();
                        return VerifyClaim(context);
                    }
                }
            }
            catch (ElementNotAvailableException) { }
            Thread.Sleep(350);
        }
        return context.Log("未找到可操作的每日领取按钮。请检查 WorkBuddy 登录状态和活动入口。", 1);
    }

    private static int VerifyClaim(RunContext context)
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(15))
        {
            try
            {
                var window = FindWindow();
                if (window != null && (HasText(window, "领取成功") || HasText(window, "今日已领取") ||
                    HasText(window, "已领取", "go")))
                    return context.Verified("WorkBuddy 已确认领取");
            }
            catch (ElementNotAvailableException) { }
            Thread.Sleep(200);
        }
        return context.Log("已点击一次，未能确认结果。请查看 WorkBuddy 积分记录。", 1);
    }

    private static AutomationElement FindWindow()
    {
        foreach (var process in Process.GetProcessesByName("WorkBuddy-app"))
        using (process)
        {
            if (process.MainWindowHandle == IntPtr.Zero || process.MainWindowTitle != "WorkBuddy")
                continue;
            var expectedRoot = Path.Combine(Install, "versions") + Path.DirectorySeparatorChar;
            if (process.MainModule.FileName.StartsWith(expectedRoot, StringComparison.OrdinalIgnoreCase))
                return AutomationElement.FromHandle(process.MainWindowHandle);
        }
        return null;
    }

    private static AutomationElement Find(AutomationElement root, string name, string id, ControlType type)
    {
        var conditions = new System.Collections.Generic.List<Condition> {
            new PropertyCondition(AutomationElement.NameProperty, name),
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false)
        };
        if (id != null) conditions.Add(new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        if (type != null) conditions.Add(new PropertyCondition(AutomationElement.ControlTypeProperty, type));
        var matches = root.FindAll(TreeScope.Descendants, new AndCondition(conditions.ToArray()));
        return matches.Count == 1 ? matches[0] : null;
    }

    private static bool HasText(AutomationElement root, string name, string id = null)
    {
        return Find(root, name, id, id == null ? ControlType.Text : ControlType.Button) != null;
    }

}

