using System.Runtime.InteropServices;

namespace ServiceLib;

// The main UI cannot start until the settings are readable. Use the OS dialog before
// initializing either desktop framework. No prompt from headless or unattended starts.
public static class V2pnRecoveryPrompt
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(IntPtr owner, string message, string title, uint flags);

    public static bool Confirm(V2pnRecoveryPoint? point)
    {
        if (!OperatingSystem.IsWindows() || !Environment.UserInteractive ||
            Environment.GetEnvironmentVariable("V2PN_BACKGROUND") == "1") return false;

        var language = point?.Language ?? System.Globalization.CultureInfo.CurrentUICulture.Name;
        var ru = language.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
        if (point == null)
        {
            MessageBoxW(IntPtr.Zero, ru
                ? "Не удалось прочитать guiNConfig.json. Исправной копии в restore-points нет. Файлы оставлены на месте."
                : "Cannot read guiNConfig.json. No valid backup in restore-points. Your files have been left in place.", "V2pn", 0x10);
            return false;
        }

        var lan = !point.LanEnabled ? (ru ? "выключен" : "off")
            : point.TrustedOnly ? (ru ? "только доверенная сеть" : "trusted network only")
            : (ru ? "включён" : "enabled");
        var message = ru
            ? $"Файл настроек повреждён. Восстановить копию от {point.SavedAt:dd.MM.yyyy HH:mm}?\n\nДоступ по LAN в копии — {lan}. Будут использованы сохранённые в ней режим и маршруты. V2pn может подключиться автоматически.\n\nПовреждённый файл останется в restore-points. Управление из командной строки будет отключено. При отказе V2pn закроется без изменений."
            : $"The settings file is damaged. Restore the backup from {point.SavedAt:yyyy-MM-dd HH:mm}?\n\nLAN in this backup is {lan}. Its mode and routes will be used. V2pn may connect automatically.\n\nThe damaged file will be kept in restore-points. Command-line control will be disabled. Choose No to exit without changes.";
        return MessageBoxW(IntPtr.Zero, message, "V2pn", 0x134) == 6; // Yes/No, warning, default No
    }
}
