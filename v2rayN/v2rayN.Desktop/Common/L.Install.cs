namespace v2rayN.Desktop;

// Installing a provider's own tab by its button (Views/TabInstallView.cs), the tab's menu in the title bar and deleting it
// (MainWindow.TabInstall.cs).
public static partial class L
{
    public static string InstallWindow => T("A provider's tab", "Вкладка провайдера");
    public static string InstallLooking => T("Looking for the tab", "Ищем вкладку");
    public static string InstallLookingText => T("V2pn asks its own list of providers.", "V2pn спрашивает свой список провайдеров.");

    // The question.
    public static string InstallTitle => T("Install {0}'s tab?", "Поставить вкладку «{0}»?");
    public static string InstallChecked => T("The subscription is on {0}, the address is checked", "Подписка лежит на {0}, адрес проверен");
    public static string InstallCheckedAlone => T("The provider is checked: {0}", "Провайдер проверен: {0}");
    public static string InstallDownloads => T("to download", "скачается");
    public static string InstallScreens(int count) => Ru ? Plural(count, "экран", "экрана", "экранов") : count == 1 ? "screen" : "screens";
    public static string InstallCan => T("The tab can", "Вкладка сможет");
    public static string InstallCannot => T("It cannot", "Не сможет");
    public static string InstallCanShow => T("show its own screens and servers", "показать свои экраны и серверы");
    public static string InstallCanConnect => T("connect through its own subscription", "подключать через свою подписку");
    public static string InstallCanOpen => T("open its site in the browser", "открыть свой сайт в браузере");
    public static string InstallCanAsk => T("ask its site for the term and the traffic", "узнать у своего сайта срок и трафик");
    public static string InstallCanLock => T("hide the addresses of its servers", "скрыть адреса своих серверов");
    public static string InstallCanRoute => T("offer its rules for sites", "предложить свои правила для сайтов");
    public static string InstallCanTune => T("change how its servers connect", "менять, как подключаются его серверы");
    public static string InstallNoCode => T("run code of its own", "запускать свой код");
    public static string InstallNoOthers => T("see your other subscriptions", "видеть другие подписки");
    public static string InstallNoLies => T("hide that the protection is off", "скрыть, что защита выключена");
    public static string InstallYes => T("Install", "Поставить");
    public static string InstallSubOnly => T("Subscription only", "Только подписку");
    public static string InstallNotNow => T("Not now", "Не сейчас");
    public static string InstallCancel => T("Cancel", "Отмена");

    // The subscription is here already, without a tab.
    public static string InstallMoveTitle => T("Move {0} to its own tab?", "Перенести «{0}» во вкладку?");
    public static string InstallMoveChecked => T("This subscription is already in V2pn", "Эта подписка уже есть в V2pn");
    public static string InstallMoveText => T(
        "The servers, the favourites and the term stay. The subscription moves from the general list to a tab of its own; {0} to download.",
        "Серверы, избранное и срок останутся. Подписка переедет из общего списка в отдельную вкладку. Скачается {0}.");
    public static string InstallMoveYes => T("Move", "Перенести");
    public static string InstallMoveNo => T("Leave as it is", "Оставить как есть");

    // The tab is here already, the subscription is new.
    public static string InstallAddTitle => T("Add a subscription to {0}?", "Добавить подписку в «{0}»?");
    public static string InstallAddText => T("The tab is already here. The new servers appear in it.", "Вкладка уже стоит, новые серверы появятся в ней.");

    // The download.
    public static string InstallProgress => T("Downloading: {0} of {1}", "Скачивается: {0} из {1}");
    public static string InstallFailed => T("The tab did not download. V2pn keeps working as before.", "Вкладка не скачалась. V2pn работает как раньше.");
    public static string InstallFailedText => T("Check the internet and try again.", "Проверьте интернет и попробуйте ещё раз.");
    public static string InstallAgain => T("Try again", "Ещё раз");
    public static string InstallDone => T("{0}'s tab is ready", "Вкладка «{0}» готова");

    // Not possible.
    public static string InstallForeignTitle => T("This tab cannot be installed", "Вкладку поставить нельзя");
    public static string InstallForeignLine => T("The subscription is not on {0}", "Подписка лежит не на {0}");
    public static string InstallForeignText => T(
        "The button names {0}, but the subscription leads to {1}. This happens when someone passes for another.",
        "Кнопка называет провайдера «{0}», но подписка ведёт на {1}. Так бывает, когда кто-то выдаёт себя за другого.");
    public static string InstallForeignAdd => T("Add as an ordinary one", "Добавить как обычную");
    public static string InstallForeignNo => T("Do not add", "Не добавлять");
    public static string InstallNoListTitle => T("The provider could not be checked", "Провайдера не удалось проверить");
    public static string InstallNoListText => T(
        "V2pn's list of providers does not answer. Without it V2pn does not know whose button this is.",
        "Список провайдеров V2pn не отвечает. Без него V2pn не знает, чья это кнопка.");
    public static string InstallUnknownTitle => T("There is no such tab", "Такой вкладки нет");
    public static string InstallUnknownText => T("V2pn's list has no provider «{0}». It may have been taken out of it.", "В списке V2pn нет провайдера «{0}». Возможно, его убрали.");
    public static string InstallExpiredText => T("The confirmation of {0} by V2pn ran out. Ask the provider to renew it.", "Подтверждение «{0}» в V2pn закончилось. Напишите провайдеру, чтобы он его продлил.");
    public static string InstallNoTabText => T("{0} has no tab of its own yet. Its subscription can be added by a link from the provider.", "У «{0}» пока нет своей вкладки. Подписку можно добавить по ссылке от провайдера.");
    public static string InstallClose => T("Close", "Закрыть");

    // The tab's menu.
    public static string TabMenuVersion => T("Version {0} · {1}", "Версия {0} · {1}");
    public static string TabMenuSize => T("The tab takes {0}", "Вкладка занимает {0}");
    public static string TabMenuUpdate => T("Check for a new version", "Проверить новую версию");
    public static string TabMenuUpdateHere => T("Install the new version", "Поставить новую версию");
    public static string TabMenuDelete => T("Delete the tab", "Удалить вкладку");
    public static string TabMenuTip => T("{0}: version, update, delete", "{0}: версия, обновление, удаление");
    public static string TabUpdateLatest => T("{0}'s tab is the newest", "У вкладки «{0}» последняя версия");
    public static string TabUpdateDone => T("{0}'s tab is updated", "Вкладка «{0}» обновлена");
    public static string TabUpdateFailed => T("A new version could not be checked. The tab stays as it is.", "Проверить новую версию не удалось. Вкладка осталась прежней.");

    // Deleting it.
    public static string RemoveTabTitle => T("Delete {0}'s tab?", "Удалить вкладку «{0}»?");
    public static string RemoveTabUntil => T("The subscription works until {0}", "Подписка действует до {0}");
    public static string RemoveTabHere => T("Its subscription is in V2pn", "Подписка есть в V2pn");
    public static string RemoveTabText => T(
        "The subscription can stay: it moves to V2pn's general list, and its servers keep working.",
        "Подписку можно оставить: она перейдёт в общий список V2pn, и серверы продолжат работать.");
    public static string RemoveTabConnected => T("The VPN goes through it now. «Delete all» turns it off.", "Сейчас VPN идёт через неё. Если удалить всё, он отключится.");
    public static string RemoveTabAlone => T("The provider's button puts it back at any time.", "Вернуть её можно в любой момент кнопкой провайдера.");
    public static string RemoveTabAll => T("Delete all", "Удалить всё");
    public static string RemoveTabKeep => T("Keep the subscription", "Оставить подписку");
    public static string RemoveTabYes => T("Delete", "Удалить");
    public static string RemoveTabDone => T("{0}'s tab is deleted", "Вкладка «{0}» удалена");
    public static string RemoveTabDoneKept => T("The tab is deleted, {0} is in the general list", "Вкладка удалена, подписка «{0}» теперь в общем списке");

    // V2pn's own list while providers' subscriptions live in their tabs.
    public static string NoServersBesideTabs => T(
        "The servers of your providers are in their own tabs. Add a subscription or a server link of your own here.",
        "Серверы провайдеров лежат в их вкладках. Сюда можно добавить свою подписку или ссылку на сервер.");
    public static string SubAddedToTab => T("The subscription is in {0}'s tab", "Подписка во вкладке «{0}»");

    /// <summary>A small size as a person reads it: whole kilobytes, then megabytes with one digit.</summary>
    public static string FileSize(long bytes) => bytes < 1024 * 1024
        ? $"{Math.Max(1, (bytes + 512) / 1024)} {T("KB", "КБ")}"
        : $"{(bytes / 1024.0 / 1024).ToString("0.#", CultureInfo.CurrentUICulture)} {T("MB", "МБ")}";
}
