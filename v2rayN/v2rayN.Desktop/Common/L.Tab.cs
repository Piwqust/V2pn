namespace v2rayN.Desktop;

// A provider's own tab (partner.json "tab", Views/Editions/TabScene.cs). The provider's words come with its pack; what
// is here is V2pn's: what is wrong, what the buttons do, the names of numbers.
public static partial class L
{
    // The line over the screens.
    public static string TabOffline => T("No internet", "Нет интернета");
    public static string TabOfflineText => T("Check the Wi-Fi or the cable. V2pn carries on when the network is back.", "Проверьте Wi-Fi или кабель. Когда сеть вернётся, V2pn продолжит сам.");
    public static string TabPaid => T("The payment is in", "Оплата пришла");
    public static string TabPaidUntil => T("The payment is in: paid until {0}", "Оплата пришла, подписка до {0}");
    public static string TabPaidText => T("You can connect.", "Можно подключаться.");
    public static string TabWaiting => T("Waiting for the payment", "Ждём оплату");
    public static string TabWaitingText => T("The page is open in the browser. Once the money arrives, the term updates by itself.", "Страница открыта в браузере. Когда деньги дойдут, срок обновится сам.");
    public static string TabLate => T("The payment is not in yet", "Оплата пока не пришла");
    public static string TabLateText => T("If the money was taken, write to the provider and attach the receipt.", "Если деньги списались, напишите провайдеру и приложите чек.");
    public static string TabLinkGone => T("The subscription link no longer works", "Ссылка на подписку больше не работает");
    public static string TabLinkGoneText => T("The provider gave out a new one or deleted the old one.", "Провайдер выдал новую или удалил старую.");
    public static string TabPaused => T("{0} sends no servers", "{0} не присылает серверы");
    public static string TabPausedPlain => T("The subscription opens, but there is nothing in it. Only the provider can say why.", "Подписка открывается, но она пуста. Причину знает только провайдер.");
    public static string TabPausedText => T("The term and the traffic are not used up, so only the provider can say why.", "Срок и трафик ещё есть, поэтому причину знает только провайдер.");
    public static string TabRefused => T("{0} did not accept this computer", "{0} не принимает этот компьютер");
    public static string TabRefusedText => T("Ask the provider to allow it.", "Попросите провайдера его разрешить.");
    public static string TabOver => T("The subscription ended on {0}", "Подписка закончилась {0}");
    public static string TabOverText => T("The VPN is off: sites see your address.", "VPN выключен, сайты видят ваш адрес.");
    public static string TabOverOnText => T("The connection may stop at any moment.", "Подключение может пропасть в любой момент.");
    public static string TabOut => T("The traffic is used up: {0} of {0}", "Трафик закончился: {0} из {0}");
    public static string TabOutText => T("The provider knows when the new one comes.", "Когда придёт новый, знает провайдер.");
    public static string TabLimit => T("The subscription is on too many devices", "Подписка уже на всех разрешённых устройствах");
    public static string TabLimitText => T("Remove one on the provider's site, then check again.", "Отвяжите лишнее на сайте провайдера и проверьте ещё раз.");
    public static string TabEndsToday => T("The subscription ends today", "Подписка закончится сегодня");
    public static string TabEndsTomorrow => T("The subscription ends tomorrow, {0}", "Подписка закончится завтра, {0}");
    public static string TabEndsIn(int days, string date) => Ru
        ? $"Подписка закончится через {days} {Plural(days, "день", "дня", "дней")}, {date}"
        : string.Format(T("The subscription ends in {0} days, {1}", ""), days, date);
    public static string TabLow => T("{0} left of {1}", "Осталось {0} из {1}");
    public static string TabStale => T("Shown as of {0}", "Показаны данные от {0}");
    public static string TabStaleText => T("The provider's site does not answer now. The connection does not depend on it.", "Сайт провайдера сейчас не отвечает. На подключение это не влияет.");
    public static string TabNeedsNewer => T("Some of this tab needs a newer V2pn", "Часть экранов появится после обновления V2pn");
    public static string TabElsewhere => T("The VPN now goes through another server", "Сейчас VPN идёт через сервер не отсюда");
    public static string TabLocalOnly => T("Only the programs you set up use the VPN", "Через VPN идут только настроенные программы");
    public static string TabElsewhereText => T("One connection works at a time.", "Одновременно работает одно подключение.");

    // Buttons.
    public static string TabRenew => T("Renew", "Продлить");
    public static string TabReopen => T("Open again", "Открыть ещё раз");
    public static string TabOpenPayment => T("Open the payment", "Открыть оплату");
    public static string TabCheckPayment => T("Check the payment", "Проверить оплату");
    public static string TabStopWaiting => T("Not now", "Передумал");
    public static string TabCabinet => T("Open the account", "Открыть кабинет");
    public static string TabSupport => T("Support", "Поддержка");
    public static string TabWrite => T("Write", "Написать");
    public static string TabCheck => T("Check", "Проверить");
    public static string TabCheckAgain => T("Check again", "Проверить ещё раз");
    public static string TabAlreadyPaid => T("Already paid", "Уже оплачено");
    public static string TabSignInAgain => T("Sign in again", "Войти заново");
    public static string TabSignIn => T("Sign in", "Войти");
    public static string TabHide => T("Hide", "Скрыть");
    public static string TabUpdateApp => T("Update V2pn", "Обновить V2pn");
    public static string TabSwitchHere => T("Switch here", "Переключить сюда");

    // What the main button says when connecting cannot help.
    public static string TabBigOffline => T("No internet", "Нет интернета");
    public static string TabBigSignIn => T("Sign-in needed", "Нужен вход");
    public static string TabBigPaused => T("No servers", "Серверов нет");
    public static string TabBigRefused => T("Not accepted", "Не принимает");
    public static string TabBigOver => T("Term is over", "Срок вышел");
    public static string TabBigOut => T("Out of traffic", "Трафик вышел");
    public static string TabBigLimit => T("Device limit", "Лимит устройств");

    // Blocks.
    public static string TabSitesSee => T("Sites see", "Сайты видят");
    public static string TabYourAddress => T("your address", "ваш адрес");
    public static string TabServerAddress => T("the server's address", "адрес сервера");
    public static string TabPing => T("Ping", "Отклик");
    public static string TabSpeed => T("Speed", "Скорость");
    public static string TabTime => T("Time", "Время");
    public static string TabMs => T("ms", "мс");
    public static string TabMsToServer => T("ms to the server", "мс до сервера");
    public static string TabUpload => T("upload {0}", "отдача {0}");
    public static string TabNotMeasured => T("not measured", "не измерен");
    public static string TabNoAnswer => T("no answer", "не отвечает");
    public static string TabFindServer => T("City or country", "Город или страна");
    public static string TabAll => T("All", "Все");
    public static string TabServer => T("Server", "Сервер");
    public static string TabLoad => T("Load", "Загрузка");
    public static string TabGoodFor => T("Good for", "Подходит для");
    public static string TabNothingFound => T("Nothing found. Try another city.", "Ничего не нашлось. Попробуйте другой город.");
    public static string TabNoFavorites => T("Star a server and it stays here.", "Отметьте сервер звёздочкой, и он появится здесь.");
    public static string TabPool(int count) => Ru ? $"{count} {Plural(count, "сервер", "сервера", "серверов")}" : string.Format(T("{0} servers", "Серверов: {0}"), count);
    public static string TabShowAll => T("Show all {0}", "Показать все {0}");
    public static string TabYou => T("You", "Вы");
    public static string TabSites => T("Sites", "Сайты");
    public static string TabAside => T("not in use", "в стороне");
    public static string TabEncrypts => T("encrypts", "шифрует");
    public static string TabSeeYou => T("see you", "видят вас");
    public static string TabSeeServer => T("see the server", "видят сервер");
    public static string TabLeftOf => T("left of {0}", "осталось из {0}");
    public static string TabUsedNoLimit => T("used, no limit", "потрачено, лимита нет");
    public static string TabNoData => T("No data", "Нет данных");
    public static string TabNoLeft => T("The provider did not send how much is left", "Остаток трафика провайдер не прислал");
    public static string TabNoTerm => T("The provider did not send the term", "Срок подписки провайдер не прислал");
    public static string TabNeverEnds => T("the term has no end", "срок не ограничен");
    public static string TabWasUntil => T("the subscription was until {0}", "подписка была до {0}");
    public static string TabDaysToPay(int days) => Ru ? $"{Plural(days, "день", "дня", "дней")} до оплаты" : T(days == 1 ? "day to the payment" : "days to the payment", "");
    public static string TabDaysRemain(int days) => Ru ? Plural(days, "день остался", "дня осталось", "дней осталось") : T(days == 1 ? "day left" : "days left", "");
    public static string TabProtected => T("protected", "под защитой");
    public static string TabDownNow => T("now", "сейчас");
    public static string TabUsage14 => T("{0} in 14 days", "{0} за 14 дней");
    public static string TabUsageSoon => T("V2pn counts by what the provider reports. The first days appear tomorrow.", "V2pn считает по данным провайдера. Первые дни появятся завтра.");
    public static string TabUsageNone => T("The provider does not say how much is spent.", "Провайдер не сообщает, сколько потрачено.");
    public static string TabUntil => T("until {0}", "до {0}");
    public static string TabEndless => T("No end", "Без срока");
    public static string TabEnded => T("Ended", "Закончилась");
    public static string TabUnknownTerm => T("Term unknown", "Срок неизвестен");
    public static string TabUnknownTermText => T("The provider did not send it.", "Провайдер его не прислал.");
    public static string TabChangePlan => T("Change the plan", "Сменить тариф");
    public static string TabExactPrice => T("exact price on the site", "точная цена на сайте");
    public static string TabGoToPayment => T("Go to the payment", "Перейти к оплате");
    public static string TabTariffsAway => T("See the plans and prices on the provider's site.", "Тарифы и цены смотрите на сайте провайдера.");
    public static string TabDevicesAway => T("The provider keeps the list of devices.", "Список устройств хранится у провайдера.");
    public static string TabNow => T("Now", "Сейчас");
    public static string TabNoNews => T("No news yet.", "Новостей пока нет.");
    public static string TabChat => T("Chat", "Чат");
    public static string TabChatText => T("V2pn copies the version and the error for the message", "версию и ошибку для сообщения V2pn скопирует сам");
    public static string TabMail => T("Mail", "Почта");
    public static string TabHelpNone => T("The provider gave no contacts.", "Провайдер не оставил контактов.");
    public static string TabCopiedForSupport => T("The version and the error are copied: paste them into the message", "Версия и ошибка скопированы, вставьте их в сообщение");
    public static string TabSupportLine => T("V2pn {0}, {1}. State: {2}", "V2pn {0}, {1}. Состояние: {2}");

    public static string TabOptVpn => T("All programs through the VPN", "Все программы через VPN");
    public static string TabOptRussia => T("Russian sites directly", "Российские сайты напрямую");
    public static string TabOptSwitch => T("Change the server if it fails", "Менять сервер, если он упал");
    public static string TabOptStart => T("Start with the computer", "Запускать вместе с компьютером");

    public static string TabDiagInternet => T("Internet on the computer", "Интернет на компьютере");
    public static string TabDiagServers => T("Servers answer", "Серверы отвечают");
    public static string TabDiagSub => T("The subscription works", "Подписка действует");
    public static string TabDiagNames => T("Site addresses are found", "Адреса сайтов находятся");
    public static string TabDiagSites => T("Sites open through the VPN", "Сайты открываются через VPN");
    public static string TabLeverHint => T("Pull the handle up", "Потяните рубильник вверх");
    public static string TabRaceStart => T("Find the fastest", "Найти самый быстрый");
    public static string TabRaceTitle => T("Who answers first", "Кто ответит первым");
    public static string TabNoServersIn => T("{0}, no servers", "{0}, серверов нет");
    public static string TabQrTitle => T("Connect a phone", "Подключить телефон");
    public static string TabQrShow => T("Show the QR code", "Показать QR-код");
    public static string TabQrHide => T("Hide", "Спрятать");
    public static string TabQrNone => T("This subscription cannot be shown as a code", "Эту подписку нельзя показать кодом");
    public static string TabChainTitle => T("Sites do not open?", "Сайты не открываются?");
    public static string TabChainHint => T("V2pn walks the whole way and shows where it breaks.", "V2pn пройдёт весь путь и покажет, где обрыв.");
    public static string TabChainFine => T("All is well.", "Всё в порядке.");
    public static string TabChainNow => T("looking", "смотрим");
    public static string TabChainLeft => T("not reached", "не дошли");

    /// <summary>The stations of the way to a site: the name, what it says when it is fine and when it is not, and the trouble in one sentence.</summary>
    public static (string Name, string Fine, string Wrong, string Trouble)[] TabChain =>
    [
        (T("Internet", "Интернет"), T("is there", "есть"), T("is gone", "пропал"), T("The computer has no internet.", "На компьютере нет интернета.")),
        (T("Subscription", "Подписка"), T("works", "действует"), T("does not work", "не действует"), T("The subscription does not work.", "Подписка не действует.")),
        (T("Server", "Сервер"), T("answers", "отвечает"), T("is silent", "не отвечает"), T("The servers do not answer.", "Серверы не отвечают.")),
        (T("Addresses", "Адреса сайтов"), T("are found", "находятся"), T("are not found", "не находятся"), T("Site addresses are not found.", "Адреса сайтов не находятся.")),
        (T("Sites", "Сайты"), T("open", "открываются"), T("do not open", "не открываются"), T("Sites do not open through the VPN.", "Сайты не открываются через VPN.")),
    ];
    public static string TabBack => T("Back", "Назад");
    public static string TabPicking => T("Looking for the fastest server", "Ищем самый быстрый сервер");
    public static string TabNoneThere => T("{0} has no such server now", "У «{0}» сейчас нет такого сервера");
    public static string TabMailCopied => T("The address is copied: {0}", "Адрес скопирован: {0}");
    public static string TabDiagRunning => T("Checking", "Проверяем");
    public static string TabDiagFine => T("All is well, check again", "Всё в порядке, ещё раз");

    // Signing in.
    public static string TabWelcome => T("{0}: sign in", "{0}: вход");
    public static string TabByCode => T("By a code from the bot", "По коду из бота");
    public static string TabByCodeText => T("V2pn shows a code, the bot asks for it. Nothing to copy.", "V2pn покажет код, бот его спросит. Копировать ничего не нужно.");
    public static string TabGetCode => T("Get a code", "Получить код");
    public static string TabByLink => T("By the subscription link", "По ссылке на подписку");
    public static string TabByLinkText => T("It is in your account on the provider's site or in its message.", "Она есть в кабинете провайдера или в его сообщении.");
    public static string TabLinkLabel => T("Subscription link", "Ссылка на подписку");
    public static string TabLinkEmpty => T("Paste the link first", "Сначала вставьте ссылку");
    public static string TabLinkOther => T("This is not {0}'s link: the address must be on {1}", "Это не ссылка «{0}»: адрес должен быть на {1}");
    public static string TabNoSub => T("No subscription yet", "Подписки ещё нет");
    public static string TabNoSubText => T("Choose a plan on the provider's site, then come back here.", "Выберите тариф на сайте провайдера и вернитесь сюда.");
    public static string TabNoSubSite => T("Get one on the provider's site, then come back here.", "Получите её на сайте провайдера и вернитесь сюда.");
    public static string TabChoosePlan => T("Choose a plan", "Выбрать тариф");
    public static string TabOpenSite => T("Open the site", "Открыть сайт");
    public static string TabScreens => T("Screens", "Экраны");
    public static string TabMapOf => T("Map of the servers", "Карта серверов");

    private static string Plural(int n, string one, string few, string many)
    {
        var x = Math.Abs(n) % 100;
        var y = x % 10;
        return x is > 10 and < 20 ? many : y == 1 ? one : y is > 1 and < 5 ? few : many;
    }
}
