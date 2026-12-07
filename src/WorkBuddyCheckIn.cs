using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

internal static class WorkBuddyCheckIn
{
    private static readonly string Install = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "WorkBuddy");

    internal static int Run(bool check, RunContext context)
    {
        SetProcessDPIAware();
        if (FindWindow() == null && !check)
            Process.Start(Path.Combine(Install, "WorkBuddy.exe"));

        bool selected = false;
        bool avatarClicked = false;
        bool foundClaim = false;
        TimeSpan navigationAt = TimeSpan.Zero;
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(check ? 30 : 80))
        {
            try
            {
                var window = FindWindow();
                if (window != null)
                {
                    window.FindFirst(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                    if (!selected)
                    {
                        if (timer.Elapsed < navigationAt) { Thread.Sleep(150); continue; }
                        var entry = FindStationMenuEntry(window);
                        if (entry != null)
                        {
                            selected = Click(window, entry);
                            navigationAt = timer.Elapsed.Add(TimeSpan.FromMilliseconds(400));
                            continue;
                        }
                        if (!avatarClicked)
                        {
                            var avatar = FindAvatar(window);
                            if (avatar != null)
                            {
                                avatarClicked = Click(window, avatar);
                                navigationAt = timer.Elapsed.Add(TimeSpan.FromMilliseconds(500));
                                continue;
                            }
                        }
                        if (avatarClicked && Find(window, "退出登录", ControlType.Text) != null)
                        {
                            Thread.Sleep(200);
                            continue;
                        }
                    }
                    if (timer.Elapsed < navigationAt) { Thread.Sleep(150); continue; }
                    var title = Find(window, "Buddy加油站", ControlType.Text);
                    var button = FindCardButton(title, "立即领取");
                    if (FindCardButton(title, "已领取") != null ||
                        (title != null && Find(window, "今日已领取", ControlType.Text) != null))
                        return check ? context.Log("页面显示今日已领取", 0) : context.Verified("页面显示今日已领取");
                    if (button != null && button.Current.IsEnabled && button.Current.Name == "立即领取")
                    {
                        foundClaim = true;
                        if (check) return context.Log("已打开 Buddy 加油站并识别领取按钮（仅检查）", 0);
                        if (Click(window, button)) return VerifyClaim(context);
                    }
                }
            }
            catch (ElementNotAvailableException) { }
            Thread.Sleep(350);
        }
        if (foundClaim) return context.Log("已找到领取按钮，但未能安全点击。请检查 WorkBuddy 窗口是否可交互。", 1);
        if (selected) return context.Log("已进入 Buddy 加油站，但未找到可领取的卡片。", 1);
        if (avatarClicked) return context.Log("已点击头像，但未能打开 Buddy 加油站。", 1);
        return context.Log("未找到可点击的头像或每日领取入口。", 1);
    }

    private static int VerifyClaim(RunContext context)
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(15))
        {
            try
            {
                var window = FindWindow();
                if (window != null && (Find(window, "领取成功", ControlType.Text) != null ||
                    Find(window, "今日已领取", ControlType.Text) != null ||
                    FindCardButton(Find(window, "Buddy加油站", ControlType.Text), "已领取") != null))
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

    private static AutomationElement Find(AutomationElement root, string name, ControlType type)
    {
        var matches = root.FindAll(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty, name),
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
            new PropertyCondition(AutomationElement.ControlTypeProperty, type)));
        return matches.Count == 1 ? matches[0] : null;
    }

    private static AutomationElement FindCardButton(AutomationElement title, string name)
    {
        var card = title;
        for (int level = 0; level < 4 && card != null; level++)
        {
            card = TreeWalker.RawViewWalker.GetParent(card);
            if (card == null || card.Current.ControlType != ControlType.Custom) break;
            var button = Find(card, name, ControlType.Button);
            if (button != null) return button;
        }
        return null;
    }

    private static AutomationElement FindAvatar(AutomationElement window)
    {
        var matches = window.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem))
            .Cast<AutomationElement>().Where(item => !item.Current.IsOffscreen &&
                Regex.IsMatch((item.Current.Name ?? "").Trim(), @"^\d{3}\*{4}\d{4}(?:\s+\d{3}\*{4}\d{4})?$"))
            .Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static AutomationElement FindStationMenuEntry(AutomationElement window)
    {
        if (Find(window, "退出登录", ControlType.Button) == null &&
            Find(window, "退出登录", ControlType.Text) == null) return null;
        var matches = window.FindAll(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty, "Buddy加油站"),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false)))
            .Cast<AutomationElement>().Where(text => {
                for (int level = 0; level < 3; level++)
                {
                    text = TreeWalker.RawViewWalker.GetParent(text);
                    if (text == null) return false;
                    if (text.Current.ControlType == ControlType.Button)
                        return text.Current.Name.StartsWith("Buddy加油站", StringComparison.Ordinal);
                }
                return false;
            }).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static bool Click(AutomationElement window, AutomationElement element)
    {
        IntPtr handle = new IntPtr(window.Current.NativeWindowHandle);
        if (handle == IntPtr.Zero) return false;
        if (IsIconic(handle)) ShowWindowAsync(handle, 9);
        if (GetForegroundWindow() != handle) SetForegroundWindow(handle);
        if (GetForegroundWindow() != handle) return false;

        var info = element.Current;
        var bounds = info.BoundingRectangle;
        if (info.IsOffscreen || !info.IsEnabled || bounds.IsEmpty || bounds.Width < 1 || bounds.Height < 1)
            return false;
        var target = new ScreenPoint {
            X = (int)(bounds.Left + bounds.Width / 2),
            Y = (int)(bounds.Top + bounds.Height / 2)
        };
        if (GetAncestor(WindowFromPoint(target), 2) != handle) return false;
        ScreenPoint before;
        if (!GetCursorPos(out before))
            return false;

        if (!SetCursorPos(target.X, target.Y)) return false;
        try
        {
            var current = element.Current;
            if (GetForegroundWindow() != handle || GetAncestor(WindowFromPoint(target), 2) != handle ||
                current.IsOffscreen || current.Name != info.Name ||
                !current.BoundingRectangle.Contains(new Point(target.X, target.Y)))
                return false;
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
            return true;
        }
        finally
        {
            ScreenPoint current;
            if (GetCursorPos(out current) && current.X == target.X && current.Y == target.Y)
                SetCursorPos(before.X, before.Y);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint { internal int X; internal int Y; }
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(ScreenPoint point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out ScreenPoint point);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
}

