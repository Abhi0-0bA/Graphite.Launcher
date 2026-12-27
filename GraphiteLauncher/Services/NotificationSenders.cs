// Publisher: Abhiraj Singh
using System;
using System.Collections.Generic;
using System.Threading;
using GraphiteLauncher.Models;
using Windows.UI.Notifications;

namespace GraphiteLauncher.Services;

internal static class NotificationSenders
{
    private static Dictionary<string, SenderRule> _rules = new(StringComparer.OrdinalIgnoreCase);
    internal static void Apply(Dictionary<string, SenderRule> rules) =>
        Volatile.Write(ref _rules, new Dictionary<string, SenderRule>(rules, StringComparer.OrdinalIgnoreCase));

    internal static RegisteredApp Identify(UserNotification toast)
    {
        string name = toast.AppInfo.DisplayInfo.DisplayName;
        string id = toast.AppInfo.AppUserModelId;
        if (string.IsNullOrWhiteSpace(name)) name = string.IsNullOrWhiteSpace(id) ? "Unknown sender" : id;
        return new(name, string.IsNullOrWhiteSpace(id) ? "name:" + name : id);
    }

    internal static SenderRule Rule(RegisteredApp sender) =>
        Volatile.Read(ref _rules).TryGetValue(sender.AppID, out var rule) ? rule : new(sender.Name);
}