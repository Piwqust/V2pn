// What a provider can start from. Whole tabs, each with its own idea of a person: someone who watches numbers, a family,
// a player. Colours, words and links become the provider's (model.js, fromTemplate); the rest is there to be changed.

const FAQ = 'Как подключить телефон? | Откройте кабинет на телефоне, там есть инструкция.\nПочему упала скорость? | Вечером серверы заняты. Выберите другой.\nКак отменить подписку? | Напишите нам, отменим в тот же день.';
const WORDS = { off: 'Отключено', wait: 'Подключаемся', on: 'Подключено', go: 'Подключиться', cancel: 'Отменить', stop: 'Отключиться' };

export const TEMPLATES = [
  {
    id: 'numbers', name: 'Панель', about: 'Карта, скорость и остаток на первом экране. Для тех, кому важны цифры.',
    tab: {
      v: 1, nav: 'left',
      look: { colors: { bg: '#E6E9EC', card: '#FFFFFF', ink: '#12161A', accent: '#2F4DFF', extra: '#C9D3FF' }, text: 'Geist', head: 'Geist', radius: 12, gap: 10 },
      words: WORDS,
      pages: [
        { id: 'home', name: 'Обзор', icon: 'home', blocks: [
          { id: 'a', kind: 'connect', look: 'panel', tone: 'ink', w: 4, h: 5 }, { id: 'b', kind: 'map', w: 8, h: 5 },
          { id: 'c', kind: 'speed', look: 'speed', title: 'Скорость', w: 6, h: 3 }, { id: 'd', kind: 'stat', look: 'left', tone: 'accent', w: 3, h: 3 }, { id: 'e', kind: 'speed', look: 'ping', title: 'Отклик', w: 3, h: 3 }] },
        { id: 'servers', name: 'Серверы', icon: 'globe', blocks: [{ id: 'a', kind: 'servers', look: 'table', title: 'Серверы', w: 12, h: 8 }] },
        { id: 'pay', name: 'Подписка', icon: 'card', blocks: [
          { id: 'a', kind: 'plan', tone: 'ink', w: 4, h: 4 }, { id: 'b', kind: 'tariffs', title: 'Тарифы', w: 8, h: 4, items: 'Месяц | 390 ₽ | 5 устройств\nКвартал | 990 ₽ | 5 устройств\nГод | 3 490 ₽ | 10 устройств' },
          { id: 'c', kind: 'usage', title: 'Расход по дням', w: 8, h: 4 }, { id: 'd', kind: 'devices', title: 'Устройства', w: 4, h: 4 }] },
        { id: 'help', name: 'Помощь', icon: 'help', blocks: [
          { id: 'a', kind: 'diag', title: 'Не работает? Проверим', w: 6, h: 5 }, { id: 'b', kind: 'help', title: 'Написать нам', note: 'обычно отвечаем за 10 минут', w: 6, h: 5 }, { id: 'c', kind: 'faq', title: 'Частые вопросы', w: 12, h: 3, items: FAQ }] },
      ],
    },
  },
  {
    id: 'family', name: 'Домашний', about: 'Большие плитки и простые слова. Для семьи и тех, кто не любит настройки.',
    tab: {
      v: 1, nav: 'bottom',
      look: { colors: { bg: '#BFDDF5', card: '#FFFFFF', ink: '#10273F', accent: '#FFCB2E', extra: '#FF9DBB' }, text: 'Geist', head: 'Geist', radius: 30, gap: 14 },
      words: { off: 'Выключен', wait: 'Включаем', on: 'Работает', go: 'Включить', cancel: 'Отменить', stop: 'Выключить' },
      pages: [
        { id: 'home', name: 'Дом', icon: 'home', blocks: [
          { id: 'a', kind: 'modes', title: 'Чем займёмся?', tone: 'none', w: 7, h: 8, items: 'Кино | film | best | без рывков\nИгры | game | best | самый быстрый\nЗвонки | phone | best | ровный отклик\nВсё сразу | all | best | сервер выберет V2pn' },
          { id: 'b', kind: 'connect', look: 'switch', w: 5, h: 5 }, { id: 'c', kind: 'stat', look: 'left', tone: 'accent', w: 5, h: 3 }] },
        { id: 'servers', name: 'Города', icon: 'globe', blocks: [{ id: 'a', kind: 'servers', look: 'cards', title: 'Города', tone: 'none', w: 12, h: 8 }] },
        { id: 'pay', name: 'Подписка', icon: 'card', blocks: [
          { id: 'a', kind: 'plan', tone: 'accent', w: 5, h: 4 }, { id: 'b', kind: 'text', title: 'Одна подписка на всех', body: 'Добавить родных можно в кабинете, у каждого будет свой ключ.', w: 7, h: 2 },
          { id: 'c', kind: 'button', title: 'Открыть кабинет', tap: 'cabinet', tone: 'extra', w: 7, h: 2 }, { id: 'd', kind: 'tariffs', title: 'Продлить', w: 12, h: 4, items: 'Месяц | 249 ₽ | до 4 человек\nПолгода | 1 190 ₽ | до 6 человек\nГод | 1 990 ₽ | до 10 человек' }] },
        { id: 'help', name: 'Помощь', icon: 'help', blocks: [
          { id: 'a', kind: 'diag', title: 'Что-то не открывается?', w: 6, h: 8 }, { id: 'b', kind: 'help', title: 'Мы рядом', tone: 'extra', w: 6, h: 4 }, { id: 'c', kind: 'faq', title: 'Спрашивают чаще всего', w: 6, h: 4, items: FAQ }] },
      ],
    },
  },
  {
    id: 'play', name: 'Игровой', about: 'Тёмный, с круглой кнопкой и откликом на виду. Для игр и стримов.',
    tab: {
      v: 1, nav: 'top',
      look: { colors: { bg: '#15111C', card: '#221B2D', ink: '#F4EFFA', accent: '#FF5B73', extra: '#7C6BFF' }, text: 'Geist', head: 'Geist Mono', radius: 4, gap: 8, lines: true },
      words: { off: 'Не в игре', wait: 'Загрузка', on: 'В игре', go: 'Старт', cancel: 'Отмена', stop: 'Стоп' },
      pages: [
        { id: 'home', name: 'Старт', icon: 'game', blocks: [
          { id: 'a', kind: 'connect', look: 'round', w: 4, h: 6 }, { id: 'b', kind: 'speed', look: 'ping', title: 'Отклик сейчас', w: 8, h: 4 }, { id: 'c', kind: 'stat', look: 'down', tone: 'extra', w: 4, h: 2 }, { id: 'd', kind: 'stat', look: 'time', w: 4, h: 2 }, { id: 'e', kind: 'route', w: 12, h: 2 }] },
        { id: 'servers', name: 'Серверы', icon: 'globe', blocks: [
          { id: 'a', kind: 'servers', look: 'cards', title: 'Серверы', w: 8, h: 8 }, { id: 'b', kind: 'map', w: 4, h: 4 }, { id: 'c', kind: 'options', title: 'Поведение', w: 4, h: 4 }] },
        { id: 'pay', name: 'Аккаунт', icon: 'card', blocks: [
          { id: 'a', kind: 'plan', tone: 'accent', w: 4, h: 4 }, { id: 'b', kind: 'tariffs', title: 'Пополнить', w: 8, h: 4, items: 'Месяц | 299 ₽ | 300 ГБ\nСезон | 799 ₽ | 1 ТБ\nГод | 2 690 ₽ | без счётчика' },
          { id: 'c', kind: 'help', title: 'Написать нам', w: 5, h: 4 }, { id: 'd', kind: 'diag', title: 'Лагает? Проверим', w: 7, h: 4 }] },
      ],
    },
  },
  {
    id: 'blank', name: 'С чистого листа', about: 'Один экран с кнопкой подключения и серверами. Остальное добавите сами.',
    tab: {
      v: 1, nav: 'left',
      look: { colors: { bg: '#F2F2F4', card: '#FFFFFF', ink: '#17171A', accent: '#2F6BFF', extra: '#DDE6FF' }, text: 'Inter', head: 'Inter', radius: 14, gap: 12 },
      words: WORDS,
      pages: [{ id: 'home', name: 'Главная', icon: 'home', blocks: [{ id: 'a', kind: 'connect', look: 'panel', w: 5, h: 8 }, { id: 'b', kind: 'servers', look: 'list', title: 'Серверы', w: 7, h: 8 }] }],
    },
  },
];
