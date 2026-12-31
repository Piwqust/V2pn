namespace v2rayN.Desktop;

// "Всегда на связи": the mode's page, its switch in the settings, and what the window says while it works.
public static partial class L
{
    public static string AlwaysOn => T("Always connected", "Всегда на связи");

    public static string AlwaysOnLead => T(
        "For a computer nobody sits at. V2pn keeps the connection until you disconnect it yourself.",
        "Для компьютера, за которым никто не сидит. V2pn держит подключение, пока вы сами его не отключите.");

    public static string AlwaysOnHint => OperatingSystem.IsWindows()
        ? T("For a computer left on its own. V2pn checks the connection every 20 seconds, moves to another server, subscription or country and keeps trying until it connects. The computer stays awake, and V2pn starts again if it crashes.",
            "Для компьютера без присмотра. V2pn проверяет связь каждые 20 секунд, переходит на другой сервер, подписку или страну и пробует, пока не подключится. Компьютер не уснёт, а после сбоя V2pn запустится снова.")
        : T("For a computer left on its own. V2pn checks the connection every 20 seconds, moves to another server, subscription or country and keeps trying until it connects.",
            "Для компьютера без присмотра. V2pn проверяет связь каждые 20 секунд, переходит на другой сервер, подписку или страну и пробует, пока не подключится.");

    public static string AlwaysOnTurnOn => T("Turn on", "Включить");
    public static string AlwaysOnTurnOff => T("Turn off", "Выключить");

    public static IEnumerable<string> AlwaysOnDoes
    {
        get
        {
            yield return T("The server went silent: V2pn takes another one of the same country, then of another subscription, then of another country. It usually takes under a minute.",
                "Сервер замолчал: V2pn берёт другой из той же страны, потом из другой подписки, потом из другой страны. Обычно это меньше минуты.");
            yield return T("Programs and sites pinned to a server of their own are watched too: when their server goes silent, they get another one in the same way.",
                "Приложения и сайты со своим сервером тоже под присмотром: если их сервер замолчит, V2pn так же подберёт им другой.");
            yield return T("The computer lost its internet: V2pn waits for it and does not touch the server.",
                "На компьютере пропал интернет: V2pn ждёт его и сервер не меняет.");
            yield return T("No server answers: V2pn updates the subscriptions and keeps looking for as long as it takes.",
                "Не отвечает ни один сервер: V2pn обновляет подписки и ищет дальше, сколько понадобится.");
            if (OperatingSystem.IsWindows())
            {
                yield return T("V2pn itself crashed: Windows starts it again within a minute. It also starts with Windows.",
                    "Упал сам V2pn: Windows запустит его снова в течение минуты. Вместе с Windows он тоже запускается.");
            }
            yield return T("Updates of V2pn wait for your click.", "Обновления V2pn ждут вашего нажатия.");
        }
    }

    public static string AlwaysOnAwake => T("Keep the computer awake", "Не давать компьютеру уснуть");
    public static string AlwaysOnAwakeHint => T("While V2pn is connected. The screen turns off as usual.",
        "Пока V2pn подключён. Экран гаснет как обычно.");
    public static string AlwaysOnReturn => T("Go back to my country", "Возвращаться в свою страну");
    public static string AlwaysOnReturnHint => T("Once its servers have answered twice in a row. Changing the server breaks connections for about a second.",
        "Когда её серверы ответят дважды подряд. При смене сервера соединения прервутся примерно на секунду.");

    // In the language of the window, which need not be the one Windows writes dates in.
    private static string Day(DateTime when, string format) => when.ToString(format, CultureInfo.CurrentUICulture);

    public static string AlwaysOnSince(DateTime since, int switches, long downSeconds) => T(
        $"On since {Day(since, "d MMM, HH:mm")}. Server changes: {switches}. Without a connection: {Lasted(TimeSpan.FromSeconds(downSeconds))}.",
        $"Включено {Day(since, "d MMM, HH:mm")}. Смен сервера: {switches}. Без связи: {Lasted(TimeSpan.FromSeconds(downSeconds))}.");
    public static string AlwaysOnNotConnected => T("V2pn is disconnected now. Connect, and the mode starts keeping the connection.",
        "Сейчас V2pn отключён. Подключитесь, и режим начнёт держать связь.");
    public static string AlwaysOnAway(string country) => T($"Now on a spare server. V2pn returns once {country} answers.",
        $"Сейчас работает запасной сервер. V2pn вернётся, когда снова ответит {country}.");

    /// <summary>How long something lasted, in the two largest units.</summary>
    public static string Lasted(TimeSpan time) => time.TotalMinutes < 1 ? T($"{(int)time.TotalSeconds} s", $"{(int)time.TotalSeconds} с")
        : time.TotalHours < 1 ? T($"{time.Minutes} min {time.Seconds} s", $"{time.Minutes} мин {time.Seconds} с")
        : T($"{(int)time.TotalHours} h {time.Minutes} min", $"{(int)time.TotalHours} ч {time.Minutes} мин");

    public static string AlwaysOnReady => T("Before you leave", "Перед отъездом");
    public static string AlwaysOnHow => T("How it works", "Как это работает");

    public static string AlwaysOnReadiness(V2pnReadiness r) => r.What switch
    {
        EV2pnReadiness.Spares => T($"Servers to choose from: {r.Servers}. Countries: {r.Countries}. Sources: {r.Subscriptions}.",
            $"Серверов на выбор: {r.Servers}. Стран: {r.Countries}. Источников: {r.Subscriptions}."),
        EV2pnReadiness.NoSpares => T("There is no spare server. Add a subscription, or there is nothing to move to.",
            "Запасного сервера нет. Добавьте подписку, иначе переходить будет не на что."),
        EV2pnReadiness.OneSubscription => T("All servers come from one source. If it fails, there is nothing to move to.",
            "Все серверы из одного источника. Если он откажет, переходить будет не на что."),
        EV2pnReadiness.OneCountry => T("All servers are in one country.", "Все серверы в одной стране."),
        EV2pnReadiness.SubscriptionEnds => r.Ends < DateTimeOffset.Now
            ? T($"The subscription \"{r.Name}\" has ended.", $"Подписка «{r.Name}» закончилась.")
            : T($"The subscription \"{r.Name}\" ends on {Day(r.Ends!.Value.LocalDateTime, "d MMMM")}.",
                $"Подписка «{r.Name}» закончится {Day(r.Ends!.Value.LocalDateTime, "d MMMM")}."),
        EV2pnReadiness.SubscriptionTraffic => T($"The subscription \"{r.Name}\" has {r.BytesLeft / 1073741824.0:0.#} GB left.",
            $"В подписке «{r.Name}» осталось {r.BytesLeft / 1073741824.0:0.#} ГБ."),
        EV2pnReadiness.MaySleep => T("The computer may fall asleep, and the connection goes with it.", "Компьютер может уснуть, и связь пропадёт."),
        EV2pnReadiness.SignIn => r.Good
            ? T("Windows signs in by itself after a restart, and V2pn starts with it.", "После перезагрузки Windows входит сама, и V2pn запустится.")
            : T("After a power cut V2pn starts only once somebody signs in to Windows.",
                "Если отключат свет, V2pn запустится только после входа в Windows."),
        EV2pnReadiness.PinnedAlone => T($"\"{r.Name}\" has no other server in its country. If its server goes silent, V2pn takes one of another country.",
            $"Для «{r.Name}» другого сервера в этой стране нет. Если он замолчит, V2pn возьмёт сервер из другой страны."),
        EV2pnReadiness.PinnedToNothing => T($"\"{r.Name}\" is pinned to a server that is gone. Choose another one in Routing.",
            $"«{r.Name}» закреплён за сервером, которого больше нет. Выберите другой в маршрутизации."),
        _ => string.Empty,
    };

    public static string StateSearching => T("Looking for a working server…", "Поиск рабочего сервера…");
    public static string StateSwitching(string server) => T($"Moving to {server}…", $"Переход на {server}…");
    public static string StateWaiting => T("No server answers, trying again", "Серверы не отвечают, пробуем снова");
    public static string StateNoInternet => T("Waiting for the internet", "Ждём интернет");
    public static string StateSearchingTip(int tried, int total) => T(
        $"The server stopped answering. \"Always connected\" is looking for another one: {tried} of {total} asked.",
        $"Сервер перестал отвечать. Режим «Всегда на связи» ищет другой: опрошено {tried} из {total}.");
    public static string StateNoInternetTip => T("The computer itself has no internet. V2pn connects as soon as it is back.",
        "Интернета нет на самом компьютере. V2pn подключится, как только он появится.");

    public static string AlwaysOnMoved(string? from, string to, string country, TimeSpan down) => from == null
        ? T($"V2pn connected to {to} ({country}).", $"V2pn подключился к {to} ({country}).")
        : T($"{from} stopped answering. V2pn moved to {to} ({country}). Without a connection: {Lasted(down)}.",
            $"{from} перестал отвечать. V2pn перешёл на {to} ({country}). Без связи: {Lasted(down)}.");
    public static string AlwaysOnRoute(string name, string to, string country) => T($"{name}: its server is silent. Now through {to} ({country}).",
        $"{name}: свой сервер молчит. Сейчас через {to} ({country}).");
    public static string AlwaysOnRouteReturned(string name, string to, string country) => T($"{name}: its country answers again. Back on {to} ({country}).",
        $"{name}: своя страна снова отвечает. Опять через {to} ({country}).");
    public static string AlwaysOnReturned(string to, string country) => T($"Your country answers again. V2pn returned to {to} ({country}).",
        $"Ваша страна снова отвечает. V2pn вернулся на {to} ({country}).");
}
