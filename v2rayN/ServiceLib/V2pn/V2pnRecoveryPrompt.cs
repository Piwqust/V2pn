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
        if (!Environment.UserInteractive || Environment.GetEnvironmentVariable("V2PN_BACKGROUND") == "1") return false;

        var language = point?.Language ?? System.Globalization.CultureInfo.CurrentUICulture.Name;
        var ru = language.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
        if (point == null)
        {
            return Ask(ru
                ? "Файл настроек guiNConfig.json повреждён, исправной копии нет.\n\nЗапустить V2pn с настройками по умолчанию? Серверы и подписки останутся. Режим, порт, доступ по LAN и защиту от утечек нужно будет настроить заново.\n\nПовреждённый файл сохранится в папке restore-points. При отказе V2pn закроется без изменений."
                : "The settings file guiNConfig.json is damaged and there is no valid backup.\n\nStart V2pn with default settings? Servers and subscriptions stay. Set the mode, the port, LAN access and leak protection again.\n\nThe damaged file will be kept in restore-points. Choose No to exit without changes.", ru);
        }

        var lan = !point.LanEnabled ? (ru ? "выключен" : "off")
            : point.TrustedOnly ? (ru ? "только доверенная сеть" : "trusted network only")
            : (ru ? "включён" : "enabled");
        var message = ru
            ? $"Файл настроек повреждён. Восстановить копию от {point.SavedAt:dd.MM.yyyy HH:mm}?\n\nДоступ по LAN в копии — {lan}. Будут использованы сохранённые в ней режим и маршруты. V2pn может подключиться автоматически.\n\nПовреждённый файл останется в restore-points. Управление из командной строки будет отключено. При отказе V2pn закроется без изменений."
            : $"The settings file is damaged. Restore the backup from {point.SavedAt:yyyy-MM-dd HH:mm}?\n\nLAN in this backup is {lan}. Its mode and routes will be used. V2pn may connect automatically.\n\nThe damaged file will be kept in restore-points. Command-line control will be disabled. Choose No to exit without changes.";
        return Ask(message, ru);
    }

    private static bool Ask(string message, bool ru)
    {
        if (OperatingSystem.IsWindows())
        {
            return MessageBoxW(IntPtr.Zero, message, "V2pn", 0x134) == 6; // Yes/No, warning, default No
        }
        foreach (var (program, args) in Dialogs(OperatingSystem.IsMacOS(), message, ru ? "Продолжить" : "Continue", ru ? "Выйти" : "Quit"))
        {
            try
            {
                using var process = new Process
                {
                    StartInfo = new(program, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true },
                };
                process.Start();
                process.WaitForExit();
                return process.ExitCode == 0;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Not on this system; the next one.
            }
        }
        Console.Error.WriteLine(message);
        return false;
    }

    // Each ends with 0 only for the button that agrees. The text goes as an argument, never into a script.
    internal static IEnumerable<(string Program, string[] Args)> Dialogs(bool mac, string message, string yes, string no) => mac
        ? [("/usr/bin/osascript", ["-e", "on run argv",
            "-e", "display dialog (item 1 of argv) with title \"V2pn\" buttons {item 3 of argv, item 2 of argv} default button 1 cancel button 1 with icon caution",
            "-e", "end run", message, yes, no])]
        : [("zenity", ["--question", "--title=V2pn", "--no-markup", $"--text={message}", $"--ok-label={yes}", $"--cancel-label={no}", "--default-cancel"]),
            ("kdialog", ["--title", "V2pn", "--yes-label", yes, "--no-label", no, "--warningyesno", message])];
}
