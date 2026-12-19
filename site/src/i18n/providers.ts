// The landing page for providers (/providers/): Russian and English. The tools behind it (sign-in, «Мой партнёр»,
// moderation) are Russian: they are the hub's own interface, written for the providers V2pn works with today.

export const providersRu = {
  title: 'Провайдерам: своя вкладка в V2pn',
  description: 'Ваша VPN-подписка в V2pn со своей вкладкой: экраны, цвета, тарифы и кнопки собираются в редакторе без кода. Человек ставит её одной кнопкой с вашего сайта или из бота. Бесплатно.',
  kicker: 'Провайдерам',
  h1: 'Ваша подписка в V2pn со своей вкладкой',
  lead: 'V2pn бесплатен, работает на Windows и macOS и открывает вашу ссылку как есть. Соберите свою вкладку в редакторе, без кода: экраны, серверы, тарифы, цвета. Человек поставит её одной кнопкой с вашего сайта или из бота.',
  create: 'Создать партнёра',
  guide: 'Руководство провайдера',
  heroCaption: 'Вкладка вымышленного провайдера «Контур». Экраны, меню, слова и цвета в ней его собственные.',
  altTab: 'Вкладка провайдера «Контур»: меню слева, карточка «Подключено», карта с путём до Франкфурта, скорость, остаток трафика и отклик',
  altScene: 'Вкладка Configra в V2pn: рубильник, карта и скорость нарисованы символами, справа серверы и кнопка «Найти самый быстрый»',

  levelsTitle: 'Три уровня. Первый не требует ничего',
  levels: [
    { name: 'Подписка как есть', what: 'Ничего', text: 'Ссылка работает сразу. Название, трафик, срок и «Поддержка» V2pn берёт из заголовков, которые вы уже отдаёте Happ и Hiddify. Вкладки нет: это обычная подписка.' },
    { name: 'Своя вкладка', what: 'Редактор без кода', text: 'Свои экраны, слова, цвета и тарифы, своя страница и кнопка «Подключить в V2pn» для сайта и бота. Вкладка выходит сразу, как только вы подтвердили домен.' },
    { name: 'Особые права', what: 'После модератора', text: 'Вход по коду из бота, свои кнопки, скрытые адреса серверов и свои правила маршрутизации. Пока модератор смотрит, остальное уже работает.' },
  ],

  editorTitle: 'Вкладку собираете вы сами',
  editorText: 'Редактор открывается в браузере. Внутри четыре готовых шаблона уже с вашим именем и цветом: начните с любого и меняйте что угодно.',
  editorPoints: [
    { t: 'Блоки', d: 'Подключение, серверы, карта, расход, тарифы, вопросы, картинки. Двигаются и тянутся мышью.' },
    { t: 'Все случаи сразу', d: 'Рядом окно V2pn таким, каким его увидит человек: выключено, подключаемся, срок вышел, нет интернета.' },
    { t: 'Без кода', d: 'Вставить свой код некуда, а ссылки ведут только на ваш сайт или в Telegram. Поэтому людям не страшно ставить вкладку.' },
    { t: 'Обновляется сама', d: 'Вы нажали «Опубликовать», и у людей новая вкладка при следующем запуске V2pn. Весит она не больше 5 МБ.' },
  ],
  editorAlt: 'Редактор вкладки: слева экраны и блоки, в середине окно V2pn с вкладкой, справа настройки выбранного блока и кнопка «Опубликовать»',

  hashTitle: 'Одна ссылка из вашего бота. Подписка идёт после #',
  hashText: 'Бот добавляет личную подписку человека в конец вашей ссылки. Браузер не отправляет на сервер то, что стоит после #, поэтому сервер V2pn её не видит: она уходит прямо в V2pn на компьютере человека.',
  yourId: 'ваш-id',
  yourDomain: 'ваш-домен',
  legendServer: 'Это видит сервер V2pn',
  legendBrowser: 'Это остаётся в браузере и уходит в V2pn',
  urlCaption: 'Ссылка вида v2pn.angleford.co/p/ваш-id/#sub= и подписка человека. Часть до знака # видит сервер V2pn, часть после него остаётся в браузере.',
  people: [
    { t: 'Человек жмёт кнопку', d: '«Подключить в V2pn» в боте или в личном кабинете ведёт на вашу страницу с его подпиской в ссылке.' },
    { t: 'V2pn уже стоит', d: 'Он открывается, показывает, что скачает и что вкладка сможет, и спрашивает согласия. Подписка и вкладка появляются вместе.' },
    { t: 'V2pn ещё нет', d: 'Страница даёт скачать V2pn для его системы. После установки он жмёт ту же кнопку ещё раз.' },
  ],

  panelTitle: 'Ваша панель уже готова',
  panelText: 'V2pn читает заголовки, которые вы отдаёте Happ, Hiddify, INCY и v2RayTun: название, трафик и срок, баннер, напоминание о продлении, порядок серверов. Лимит устройств работает: V2pn шлёт x-hwid и модель, как Happ. Для Remnawave хватит одного правила ответа.',
  headersLink: 'Что делает каждый заголовок',
  ruleLabel: 'Remnawave · правило ответа для V2pn',

  wayTitle: 'Как сделать вкладку',
  way: [
    { t: 'Логин и пароль', d: 'Любые. Почта и Telegram не нужны.' },
    { t: 'Одна форма', d: 'Название, ссылка на подписку, логотип и цвета. Сервер V2pn проверит ссылку и определит домен.' },
    { t: 'Ваш домен', d: 'Подтвердите, что он ваш: запись в DNS или файл на сайте.' },
    { t: '«Собрать вкладку»', d: 'Откроется редактор. Соберите экраны и нажмите «Опубликовать». Пока вы этого не сделали, у людей простая вкладка с вашим логотипом и цветами.' },
    { t: 'Кнопка на сайте и в боте', d: 'Одна ссылка для всех ваших людей: в её конец добавляется подписка человека.' },
    { t: 'Особые права', d: 'Если нужны. Ждут модератора, решение видно в форме.' },
  ],
  wayHave: 'Уже есть аккаунт? Там же «Войти».',
  toolsNote: '',

  sceneTitle: 'Configra, первый провайдер',
  sceneText: 'Вся вкладка Configra нарисована символами. VPN включают рубильником, карту крутят как глобус, а серверы наперегонки отвечают, кто быстрее. Вход по коду из бота.',
  sceneCta: 'Страница Configra',

  faqTitle: 'Вопросы провайдеров',
  faq: [
    { q: 'Сколько это стоит?', a: 'Нисколько: и V2pn, и вкладка бесплатны. Ваши люди платят только вам.' },
    { q: 'Что уходит на сервер V2pn?', a: 'Ваша форма: название, оформление и ваша ссылка на подписку для проверки. Подписки ваших людей туда не попадают: в ссылке кнопки они стоят после #, а эту часть браузер не отправляет.' },
    { q: 'Кто увидит мою вкладку?', a: 'Только люди, которые пришли от вас: по вашей кнопке или по коду из бота. Кто вставил ссылку сам, получает обычную подписку.' },
    { q: 'Какая версия V2pn нужна людям?', a: 'Вкладку со своими экранами ставит V2pn 1.9.0 и новее. В версиях старше видны ваш логотип и цвета.' },
    { q: 'Можно вставить во вкладку свой код?', a: 'Нет. Вкладка только описывает экраны, а рисует их и подключает человека V2pn. Он же всегда честно пишет сверху, включена ли защита.' },
    { q: 'Как человек заплатит?', a: 'На вашей странице оплаты: вкладка открывает её в браузере. Карту и платёж V2pn не видит, а новый срок узнаёт из вашей подписки.' },
    { q: 'Что V2pn никогда не делает?', a: 'Не продаёт серверы, не собирает данные о людях и не показывает ваш бренд тем, кто пришёл не от вас.' },
    { q: 'Можно поменять вкладку потом?', a: 'Да, в любой момент. Черновик виден только вам, а после «Опубликовать» новая версия сама приходит людям.' },
    { q: 'Что если я забуду пароль?', a: 'Напишите модератору V2pn: он сбросит пароль или снимет партнёра. Подписка останется работать как обычная.' },
  ],
};

export type ProvidersDict = typeof providersRu;

export const providersEn: ProvidersDict = {
  title: 'For providers: your own tab in V2pn',
  description: 'Your VPN subscription in V2pn with a tab of its own: screens, colours, plans and buttons put together in an editor, without code. One button on your site or in your bot installs it. Free.',
  kicker: 'For providers',
  h1: 'Your subscription in V2pn, with a tab of its own',
  lead: 'V2pn is free, runs on Windows and macOS and opens your link as it is. Make your own tab in an editor, without code: screens, servers, plans, colours. People install it with one button on your site or in your bot.',
  create: 'Create a partner',
  guide: 'Provider guide',
  heroCaption: 'The tab of a made-up provider, Contour. The screens, the menu, the words and the colours are its own.',
  altTab: 'The tab of the provider Contour: a menu on the left, a "Connected" card, a map with the way to Frankfurt, the speed, the traffic left and the ping',
  altScene: 'The Configra tab in V2pn: a switch, a map and the speed drawn with characters, the servers and the button that finds the fastest on the right',

  levelsTitle: 'Three levels. The first needs nothing',
  levels: [
    { name: 'The subscription as it is', what: 'Nothing', text: 'The link works at once. V2pn takes the name, the traffic, the term and "Support" from the headers you already send to Happ and Hiddify. There is no tab: it is an ordinary subscription.' },
    { name: 'A tab of your own', what: 'An editor, no code', text: 'Your own screens, words, colours and plans, a page of your own and a "Connect in V2pn" button for your site and bot. The tab goes live as soon as you have proved your domain.' },
    { name: 'Special rights', what: 'After a moderator', text: 'Sign-in by code from your bot, your own buttons, hidden server addresses and your own routing rules. While a moderator looks, everything else already works.' },
  ],

  editorTitle: 'You put the tab together yourself',
  editorText: 'The editor opens in your browser. It has four templates that already carry your name and colour: start from any of them and change what you like.',
  editorPoints: [
    { t: 'Blocks', d: 'Connecting, servers, a map, usage, plans, questions, pictures. Move and stretch them with the mouse.' },
    { t: 'Every case at once', d: 'Beside them, V2pn\'s window as a person will see it: off, connecting, a plan that ended, no internet.' },
    { t: 'No code', d: 'There is nowhere to put any, and links lead only to your own site or to Telegram. So people can install the tab without fear.' },
    { t: 'Updates by itself', d: 'You press Publish, and people have the new tab the next time V2pn starts. It weighs 5 MB at most.' },
  ],
  editorAlt: 'The tab editor: screens and blocks on the left, V2pn\'s window with the tab in the middle, the settings of the chosen block and the Publish button on the right',

  hashTitle: 'One link from your bot. The subscription follows the #',
  hashText: 'Your bot adds the person\'s own subscription to the end of your link. A browser does not send what follows the # to a server, so V2pn\'s server never sees it: it goes straight into V2pn on the person\'s computer.',
  yourId: 'your-id',
  yourDomain: 'your-domain',
  legendServer: 'V2pn\'s server sees this',
  legendBrowser: 'This stays in the browser and goes into V2pn',
  urlCaption: 'A link like v2pn.angleford.co/p/your-id/#sub= followed by the person\'s subscription. V2pn\'s server sees the part before the # sign; the part after it stays in the browser.',
  people: [
    { t: 'The person presses the button', d: '"Connect in V2pn" in your bot or account area leads to your page with their subscription in the link.' },
    { t: 'V2pn is already installed', d: 'It opens, says what it will download and what the tab can do, and asks. The subscription and the tab appear together.' },
    { t: 'V2pn is not installed yet', d: 'The page offers V2pn for their system. After installing, they press the same button again.' },
  ],

  panelTitle: 'Your panel is already ready',
  panelText: 'V2pn reads the headers you send to Happ, Hiddify, INCY and v2RayTun: the name, traffic and term, a banner, a renewal reminder, the order of servers. Device limits work: V2pn sends x-hwid and the model, as Happ does. For Remnawave, one response rule is enough.',
  headersLink: 'What each header does',
  ruleLabel: 'Remnawave · a response rule for V2pn',

  wayTitle: 'How to make a tab',
  way: [
    { t: 'A login and a password', d: 'Any you like. No email or Telegram needed.' },
    { t: 'One form', d: 'A name, the subscription link, a logo and colours. V2pn\'s server checks the link and finds the domain.' },
    { t: 'Your domain', d: 'Prove it is yours: a DNS record or a file on your site.' },
    { t: 'The editor', d: 'Put your screens together and press Publish. Until you do, people have a simple tab with your logo and colours.' },
    { t: 'A button on your site and in your bot', d: 'One link for all your people: the person\'s subscription is added to its end.' },
    { t: 'Special rights', d: 'If you need them. They wait for a moderator; the decision shows in the form.' },
  ],
  wayHave: 'Already have an account? You sign in on the same page.',
  toolsNote: 'The sign-in page, the form and the editor are in Russian for now; the guide is in English.',

  sceneTitle: 'Configra, the first provider',
  sceneText: 'The whole tab is drawn with characters. A switch turns the VPN on, the map turns as a globe, and the servers race for who answers first. Sign-in by code from the bot.',
  sceneCta: 'The Configra page',

  faqTitle: 'Providers\' questions',
  faq: [
    { q: 'What does it cost?', a: 'Nothing: V2pn and the tab are both free. Your people pay only you.' },
    { q: 'What goes to V2pn\'s server?', a: 'Your form: the name, the look and your subscription link, to check it. Your people\'s subscriptions never arrive: in the button\'s link they stand after the #, and a browser does not send that part.' },
    { q: 'Who sees my tab?', a: 'Only people who came from you: by your button or a code from your bot. Someone who pastes the link themselves gets an ordinary subscription.' },
    { q: 'Which version of V2pn do people need?', a: 'V2pn 1.9.0 and newer install a tab with screens of its own. Older versions show your logo and colours.' },
    { q: 'Can I put my own code into the tab?', a: 'No. A tab only describes screens; V2pn draws them and does the connecting. It also always says the truth above them: whether the person is protected.' },
    { q: 'How does a person pay?', a: 'On your payment page: the tab opens it in the browser. V2pn sees neither the card nor the payment, and learns the new term from your subscription.' },
    { q: 'What does V2pn never do?', a: 'It does not sell servers, collect data about people or show your brand to anyone who did not come from you.' },
    { q: 'Can I change the tab later?', a: 'Yes, any time. Only you see the draft, and after Publish the new version reaches people by itself.' },
    { q: 'What if I forget my password?', a: 'Write to a V2pn moderator: they reset the password or take the partner down. The subscription keeps working as an ordinary one.' },
  ],
};
