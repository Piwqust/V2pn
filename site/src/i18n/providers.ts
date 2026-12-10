// The landing page for providers (/providers/): Russian and English. The tools behind it (sign-in, «Мой партнёр»,
// moderation) are Russian: they are the hub's own interface, written for the providers V2pn works with today.

export const providersRu = {
  title: 'Провайдерам: своя вкладка в V2pn',
  description: 'Ваша VPN-подписка в V2pn со своей вкладкой: логотип, цвета, тариф и кнопка «Подключить в V2pn» для бота. Лимит устройств и заголовки Happ работают. Одна форма, бесплатно.',
  kicker: 'Провайдерам',
  h1: 'Ваша подписка в V2pn со своей вкладкой',
  lead: 'V2pn бесплатен, работает на Windows и macOS и открывает вашу ссылку как есть. Заполните одну форму, и у ваших людей появится вкладка с вашим логотипом и цветами.',
  create: 'Создать партнёра',
  guide: 'Руководство провайдера',
  heroCaption: 'Вкладка Configra рядом с вкладкой V2pn, в заголовке окна.',
  altLight: 'Вкладка Configra в светлой теме: карточка тарифа в боковой панели и кнопка подключения в цвете провайдера',
  altScene: 'V2pn во вкладке провайдера Configra: оранжевый фон провайдера, тариф на 77 дней, кнопки «Продлить» и «Поддержка»',

  levelsTitle: 'Три уровня. Первый не требует ничего',
  levels: [
    { name: 'Подписка как есть', what: 'Ничего', text: 'Ссылка работает сразу. Название, трафик, срок и «Поддержка» V2pn берёт из заголовков, которые вы уже отдаёте Happ и Hiddify. Вкладки нет: это обычная подписка.' },
    { name: 'Своя вкладка', what: 'Одна форма', text: 'Логотип, цвета, фон, своя страница и кнопка «Подключить в V2pn» для бота. Вкладка публикуется после подтверждения домена.' },
    { name: 'Особые права', what: 'После модератора', text: 'Вход по коду из бота, свои кнопки, скрытые адреса серверов и свои правила маршрутизации. Пока модератор смотрит, остальное уже работает.' },
  ],

  hashTitle: 'Одна ссылка из вашего бота. Подписка идёт после #',
  hashText: 'Бот добавляет личную подписку человека в конец вашей ссылки. Браузер не отправляет на сервер то, что стоит после #, поэтому сервер V2pn её не видит: она уходит прямо в V2pn на компьютере человека.',
  yourId: 'ваш-id',
  yourDomain: 'ваш-домен',
  legendServer: 'Это видит сервер V2pn',
  legendBrowser: 'Это остаётся в браузере и уходит в V2pn',
  urlCaption: 'Ссылка вида v2pn.angleford.co/p/ваш-id/#sub= и подписка человека. Часть до знака # видит сервер V2pn, часть после него остаётся в браузере.',
  people: [
    { t: 'Человек жмёт кнопку', d: '«Подключить в V2pn» в боте или в личном кабинете ведёт на вашу страницу с его подпиской в ссылке.' },
    { t: 'V2pn уже стоит', d: 'Он открывается и добавляет подписку, а в заголовке окна появляется ваша вкладка.' },
    { t: 'V2pn ещё нет', d: 'Страница даёт скачать V2pn для его системы. После установки он жмёт ту же кнопку ещё раз.' },
  ],

  panelTitle: 'Ваша панель уже готова',
  panelText: 'V2pn читает заголовки, которые вы отдаёте Happ, Hiddify, INCY и v2RayTun: название, трафик и срок, баннер, напоминание о продлении, порядок серверов. Лимит устройств работает: V2pn шлёт x-hwid и модель, как Happ. Для Remnawave хватит одного правила ответа.',
  headersLink: 'Что делает каждый заголовок',
  ruleLabel: 'Remnawave · правило ответа для V2pn',

  wayTitle: 'Как сделать вкладку',
  way: [
    { t: 'Логин и пароль', d: 'Любые. Почта и Telegram не нужны.' },
    { t: 'Одна форма', d: 'Название, ссылка на подписку, логотип и цвета. Рядом живое окно V2pn в светлой и тёмной теме.' },
    { t: '«Опубликовать»', d: 'Сервер V2pn проверит ссылку и определит домен. Подтвердите, что домен ваш, с помощью записи в DNS или файла на сайте.' },
    { t: 'Кнопка в боте', d: 'Одна ссылка для всех ваших людей: бот добавляет в её конец подписку человека.' },
    { t: 'Особые права', d: 'Если нужны. Ждут модератора, решение видно в форме.' },
  ],
  wayHave: 'Уже есть аккаунт? Там же «Войти».',
  toolsNote: '',

  sceneTitle: 'Configra, первый провайдер',
  sceneText: 'У Configra фон на оранжевом градиенте вместо карты, вход по коду из бота и своя страница, с которой подписка открывается в V2pn сразу с её вкладкой.',
  sceneCta: 'Страница Configra',

  faqTitle: 'Вопросы провайдеров',
  faq: [
    { q: 'Сколько это стоит?', a: 'Нисколько: и V2pn, и вкладка бесплатны. Ваши люди платят только вам.' },
    { q: 'Что уходит на сервер V2pn?', a: 'Ваша форма: название, оформление и ваша ссылка на подписку для проверки. Подписки ваших людей туда не попадают: в ссылке кнопки они стоят после #, а эту часть браузер не отправляет.' },
    { q: 'Кто увидит мою вкладку?', a: 'Только люди, которые пришли от вас: по кнопке в боте или по коду из него. Кто вставил ссылку сам, получает обычную подписку.' },
    { q: 'Что V2pn никогда не делает?', a: 'Не продаёт серверы, не собирает данные о людях и не показывает ваш бренд тем, кто пришёл не от вас.' },
    { q: 'Можно поменять оформление потом?', a: 'Да, в любой момент на странице «Мой партнёр». Изменения уходят к людям сразу после «Сохранить».' },
    { q: 'Что если я забуду пароль?', a: 'Напишите модератору V2pn: он сбросит пароль или снимет партнёра. Подписка останется работать как обычная.' },
  ],
};

export type ProvidersDict = typeof providersRu;

export const providersEn: ProvidersDict = {
  title: 'For providers: your own tab in V2pn',
  description: 'Your VPN subscription in V2pn with a tab of its own: logo, colours, plan and a "Connect in V2pn" button for your bot. Device limits and Happ headers work. One form, free.',
  kicker: 'For providers',
  h1: 'Your subscription in V2pn, with a tab of its own',
  lead: 'V2pn is free, runs on Windows and macOS and opens your link as it is. Fill in one form and your people get a tab with your logo and colours.',
  create: 'Create a partner',
  guide: 'Provider guide',
  heroCaption: 'The Configra tab beside the V2pn tab, in the window\'s title bar.',
  altLight: 'The Configra tab in the light theme: the plan card in the side panel and the connect button in the provider\'s colour',
  altScene: 'V2pn in the tab of the provider Configra: the provider\'s orange background, a 77-day plan, the buttons Renew and Support',

  levelsTitle: 'Three levels. The first needs nothing',
  levels: [
    { name: 'The subscription as it is', what: 'Nothing', text: 'The link works at once. V2pn takes the name, the traffic, the term and "Support" from the headers you already send to Happ and Hiddify. There is no tab: it is an ordinary subscription.' },
    { name: 'A tab of your own', what: 'One form', text: 'A logo, colours, a background, a page of your own and a "Connect in V2pn" button for your bot. The tab goes live once you prove your domain.' },
    { name: 'Special rights', what: 'After a moderator', text: 'Sign-in by code from your bot, your own buttons, hidden server addresses and your own routing rules. While a moderator looks, everything else already works.' },
  ],

  hashTitle: 'One link from your bot. The subscription follows the #',
  hashText: 'Your bot adds the person\'s own subscription to the end of your link. A browser does not send what follows the # to a server, so V2pn\'s server never sees it: it goes straight into V2pn on the person\'s computer.',
  yourId: 'your-id',
  yourDomain: 'your-domain',
  legendServer: 'V2pn\'s server sees this',
  legendBrowser: 'This stays in the browser and goes into V2pn',
  urlCaption: 'A link like v2pn.angleford.co/p/your-id/#sub= followed by the person\'s subscription. V2pn\'s server sees the part before the # sign; the part after it stays in the browser.',
  people: [
    { t: 'The person presses the button', d: '"Connect in V2pn" in your bot or account area leads to your page with their subscription in the link.' },
    { t: 'V2pn is already installed', d: 'It opens and adds the subscription, and your tab appears in the window\'s title bar.' },
    { t: 'V2pn is not installed yet', d: 'The page offers V2pn for their system. After installing, they press the same button again.' },
  ],

  panelTitle: 'Your panel is already ready',
  panelText: 'V2pn reads the headers you send to Happ, Hiddify, INCY and v2RayTun: the name, traffic and term, a banner, a renewal reminder, the order of servers. Device limits work: V2pn sends x-hwid and the model, as Happ does. For Remnawave, one response rule is enough.',
  headersLink: 'What each header does',
  ruleLabel: 'Remnawave · a response rule for V2pn',

  wayTitle: 'How to make a tab',
  way: [
    { t: 'A login and a password', d: 'Any you like. No email or Telegram needed.' },
    { t: 'One form', d: 'A name, the subscription link, a logo and colours. Beside it, a live V2pn window in the light and dark theme.' },
    { t: 'Publish', d: 'V2pn\'s server checks the link and finds the domain. Prove the domain is yours with a DNS record or a file on your site.' },
    { t: 'A button in your bot', d: 'One link for all your people: the bot adds the person\'s subscription to its end.' },
    { t: 'Special rights', d: 'If you need them. They wait for a moderator; the decision shows in the form.' },
  ],
  wayHave: 'Already have an account? You sign in on the same page.',
  toolsNote: 'The sign-in page and the form («Мой партнёр», "My partner") are in Russian for now; the guide is in English.',

  sceneTitle: 'Configra, the first provider',
  sceneText: 'Configra has an orange gradient instead of the map, sign-in by code from its bot and a page of its own, from which a subscription opens in V2pn with its tab at once.',
  sceneCta: 'The Configra page',

  faqTitle: 'Providers\' questions',
  faq: [
    { q: 'What does it cost?', a: 'Nothing: V2pn and the tab are both free. Your people pay only you.' },
    { q: 'What goes to V2pn\'s server?', a: 'Your form: the name, the look and your subscription link, to check it. Your people\'s subscriptions never arrive: in the button\'s link they stand after the #, and a browser does not send that part.' },
    { q: 'Who sees my tab?', a: 'Only people who came from you: by the button in your bot or a code from it. Someone who pastes the link themselves gets an ordinary subscription.' },
    { q: 'What does V2pn never do?', a: 'It does not sell servers, collect data about people or show your brand to anyone who did not come from you.' },
    { q: 'Can I change the look later?', a: 'Yes, any time on the «Мой партнёр» (My partner) page. The changes reach people as soon as you press Save.' },
    { q: 'What if I forget my password?', a: 'Write to a V2pn moderator: they reset the password or take the partner down. The subscription keeps working as an ordinary one.' },
  ],
};
