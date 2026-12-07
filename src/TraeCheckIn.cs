using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Automation;

internal static class TraeCheckIn
{
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string Exe = Path.Combine(Local, "Programs", "Trae CN", "Trae CN.exe");

    private static AutomationElement Window()
    {
        var windows = new List<IntPtr>();
        foreach (var process in Process.GetProcessesByName("Trae CN"))
        using (process)
        {
            var handle = process.MainWindowHandle;
            if (handle != IntPtr.Zero &&
                string.Equals(process.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase))
                windows.Add(handle);
        }
        return windows.Count == 1 ? AutomationElement.FromHandle(windows[0]) : null;
    }

    internal static int Run(bool check, RunContext context)
    {
        if (Window() == null)
            Process.Start(Exe, "--force-renderer-accessibility");

        int openAttempts = 0;
        TimeSpan nextOpen = TimeSpan.Zero;
        bool clicked = false;
        bool foundAccount = false;
        bool sawMenu = false;
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(60))
        {
            try
            {
                var window = Window();
                if (window != null)
                {
                    var buttons = window.FindAll(TreeScope.Descendants, new AndCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                        new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
                    var account = Button(buttons, "accountTrigger-");
                    foundAccount |= account != null;
                    var menus = window.FindAll(TreeScope.Descendants, new AndCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Window),
                        new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
                    var menu = ByClass(menus, "accountPopover-", false);
                    sawMenu |= menu != null;
                    var signIn = menu == null ? null : Button(menu.FindAll(TreeScope.Descendants, new AndCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                        new PropertyCondition(AutomationElement.IsOffscreenProperty, false))), "accountCheckinButton-");
                    if (signIn != null)
                    {
                        var name = signIn.Current.Name;
                        if (name == "已签到" || name == "今日已签到")
                        {
                            var message = clicked ? "TRAE 页面已确认签到成功" : "TRAE 页面显示今日已签到，跳过";
                            return check ? context.Log(message, 0) : context.Verified(message);
                        }
                        if (signIn.Current.IsEnabled && IsClaimLabel(name))
                        {
                            if (check) return context.Log("已识别每日签到按钮（仅检查）", 0);
                            if (!clicked) clicked = Invoke(signIn);
                        }
                    }
                    else if (menu == null && !clicked && account != null &&
                        openAttempts < 3 && timer.Elapsed >= nextOpen)
                    {
                        openAttempts++;
                        nextOpen = timer.Elapsed.Add(TimeSpan.FromSeconds(2));
                        Invoke(account);
                    }
                }
            }
            catch (ElementNotAvailableException) { }
            Thread.Sleep(350);
        }
        if (clicked) return context.Log("已点击签到，未确认结果，请检查 TRAE 账号菜单。", 1);
        if (sawMenu) return context.Log("账号菜单已打开，但未找到可用的每日签到按钮。", 1);
        if (foundAccount) return context.Log("找到头像，但未能确认账号菜单已打开。", 1);
        return context.Log("未读到账户菜单，请确认已登录 TRAE Work，并启用客户端辅助功能。", 1);
    }

    private static AutomationElement Button(AutomationElementCollection buttons, string prefix)
    {
        return ByClass(buttons, prefix, true);
    }

    private static AutomationElement ByClass(AutomationElementCollection controls, string prefix, bool starts)
    {
        var matches = controls.Cast<AutomationElement>()
            .Where(element => starts
                ? (element.Current.ClassName ?? "").StartsWith(prefix, StringComparison.Ordinal)
                : (element.Current.ClassName ?? "").Split(' ').Any(part => part.StartsWith(prefix, StringComparison.Ordinal)))
            .Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static bool IsClaimLabel(string name)
    {
        return name == "签到" || name == "立即签到" || name == "去签到" || name == "领取" ||
               name == "立即领取" || name == "领取积分" || name == "签到领取";
    }

    private static bool Invoke(AutomationElement button)
    {
        object action;
        if (!button.Current.IsEnabled || !button.TryGetCurrentPattern(InvokePattern.Pattern, out action))
            return false;
        ((InvokePattern)action).Invoke();
        return true;
    }

}

