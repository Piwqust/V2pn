// Français. Mêmes clés que ru.ts (scripts/check-i18n.mjs). Les noms des boutons sont ceux de l'application en français ;
// là où l'application n'a pas de traduction, le bouton reste en anglais, comme à l'écran.
import type { Dict } from './ru';

export const fr: Dict = {
  site: {
    tagline: 'Toujours deux routes',
    description: 'Un client VPN gratuit pour Windows et macOS : l’abonnement de votre fournisseur, les sites russes en direct, tout le reste par le serveur.',
    shortDescription: 'V2pn : un client VPN gratuit pour Windows et macOS',
  },

  a11y: {
    skip: 'Aller au contenu',
    sections: 'Rubriques',
    menu: 'Menu',
    home: 'V2pn, accueil',
    language: 'Langue du site',
    external: 's’ouvre dans un nouvel onglet',
  },

  nav: {
    docs: 'Documentation',
    providers: 'Fournisseurs',
    github: 'GitHub',
    partner: 'Mon partenaire',
    download: 'Télécharger',
    home: 'Accueil',
    signOut: 'Se déconnecter',
    menuOpen: 'Menu',
    menuClose: 'Fermer',
    downloadFull: 'Télécharger V2pn',
    menuNote: 'Windows 10 et 11, macOS 13.6 et plus récent. Gratuit, GPL-3.0.',
  },

  footer: {
    app: 'L’application',
    download: 'Télécharger',
    docs: 'Documentation',
    faq: 'Questions',
    changelog: 'Nouveautés',
    providers: 'Fournisseurs',
    ownTab: 'Votre onglet dans V2pn',
    providerLogin: 'Connexion des fournisseurs',
    guide: 'Guide',
    configra: 'Configra',
    project: 'Projet',
    code: 'Code sur GitHub',
    releases: 'Toutes les versions',
    issues: 'Signaler un problème',
    upstream: 'v2rayN, sur lequel V2pn est construit',
    version: 'version',
    legal: 'V2pn ne vend pas de serveurs. Les noms et logos des produits appartiennent à leurs propriétaires.',
    language: 'Langue',
  },

  client: {
    copied: 'Copié',
    selected: 'Sélectionné : Ctrl+C',
    dlLabel: {
      'windows-x64': 'Télécharger pour Windows',
      'windows-arm64': 'Télécharger pour Windows ARM',
      'macos-arm64': 'Télécharger pour macOS',
      'macos-x64': 'Télécharger pour Mac Intel',
      other: 'Télécharger V2pn',
    },
    dlDetail: {
      'windows-x64': 'Windows 10 et 11, x64 · installateur',
      'windows-arm64': 'Windows ARM64 · installateur',
      'macos-arm64': 'Apple silicon, macOS 13.6+ · DMG',
      'macos-x64': 'Intel, macOS 13.6+ · DMG',
    },
  },

  downloads: {
    'windows-x64': { title: 'Windows', detail: 'Windows 10 et 11, x64' },
    'windows-arm64': { title: 'Windows ARM', detail: 'Windows 11 ARM64' },
    'macos-arm64': { title: 'macOS', detail: 'Apple silicon, M1 et plus récent, macOS 13.6+' },
    'macos-x64': { title: 'Mac Intel', detail: 'macOS 13.6 et plus récent' },
    yours: 'pour cet ordinateur',
  },

  presets: {
    ru: {
      name: 'Sites russes en direct',
      hint: 'Les banques, Gosuslugi et les sites en .ru s’ouvrent en direct. Le reste, y compris les sites .ru bloqués, passe par le VPN.',
    },
    blocked: {
      name: 'Sites bloqués uniquement',
      hint: 'Seuls les sites bloqués, YouTube, Discord, Telegram et l’IA passent par le VPN. Le reste s’ouvre en direct.',
    },
    all: {
      name: 'Tout via le VPN',
      hint: 'Tout le trafic passe par le serveur ; seul le réseau local reste en direct. Certaines banques et Gosuslugi refusent une adresse IP étrangère.',
    },
    recommended: 'Recommandé',
  },

  home: {
    title: 'V2pn : un client VPN gratuit pour Windows et macOS',
    description: 'V2pn connecte l’abonnement de votre fournisseur VPN (VLESS, Hysteria2, Trojan, Shadowsocks et d’autres) : les sites russes en direct, le reste par le serveur. Windows 10 et 11, macOS. Gratuit et open source.',
    kicker: 'V2pn, un client VPN pour Windows et macOS.',
    h1: 'Toujours deux routes',
    lead: 'Collez le lien d’abonnement de votre fournisseur et appuyez sur Se connecter. Les sites russes passent en direct, tout le reste par le serveur que vous avez choisi.',
    cta: 'Télécharger V2pn',
    ctaCommand: 'Installer avec une seule commande',
    metaDetail: 'Windows 10 et 11, macOS 13.6 et plus récent',
    metaTail: 'gratuit · open source',
    routeLabel: 'Ce qui passe par le VPN : choisissez, comme dans l’application',
    forkDirect: 'En direct',
    forkServer: 'Par le serveur',

    appTitle: 'Une fenêtre, trois décisions',
    appLead: 'À l’intérieur tourne v2rayN avec les cœurs Xray, sing-box et mihomo : tout abonnement qui y fonctionne fonctionne ici. À l’extérieur, une seule fenêtre.',
    decisions: [
      { title: 'Le serveur', text: 'Les pays avec leur latence dans la liste à gauche et sur la carte. En haut, la connexion rapide, les favoris et les serveurs récents. Les séries comme « AUTO 1/34 » sont regroupées sur une ligne.' },
      { title: 'Proxy ou VPN', text: 'Proxy active le proxy système : les navigateurs et les programmes qui l’utilisent passent par le serveur. VPN fait passer tout le trafic de l’ordinateur par le serveur, jeux compris.' },
      { title: 'Ce qui passe par le VPN', text: 'Trois préréglages à la place d’un éditeur de règles. Changez-les quand vous voulez, connecté ou non : une nouvelle règle agit aussitôt.' },
    ],
    appCaption: 'V2pn avec un abonnement de démonstration : un serveur à Francfort, Proxy sur un port local, tout par le VPN.',

    checkTitle: '« Connecté » n’apparaît qu’après une vérification',
    checkText: 'Appuyer sur Se connecter ne suffit pas. V2pn teste la connexion par le serveur choisi et ne change l’état qu’ensuite. Si le serveur cesse de répondre, V2pn passe tout seul sur un serveur qui fonctionne dans le même pays et vous le dit. Après la veille, il attend le réseau et vérifie de nouveau.',
    checkLog: [
      { text: 'Cœur Xray démarré', value: '' },
      { text: 'Vérification de la connexion, HTTP 204', value: '38 ms' },
      { text: 'Proxy système activé', value: '' },
    ],
    checkUnit: 'ms',
    checkNote: '38 ms : la latence de l’abonnement de démonstration de la capture ci-dessus. Celle de votre fournisseur sera la sienne.',

    promiseLabel: 'Serveurs et abonnement',
    promiseText: 'V2pn ne vend pas de serveurs. L’abonnement reste chez votre fournisseur. V2pn connecte ses serveurs, se met à jour tout seul à partir de versions signées et n’envoie rien sur vous.',

    tabTitle: 'L’onglet de votre fournisseur',
    tabText: 'Si votre fournisseur travaille avec V2pn, son bouton « Connect in V2pn » ajoute l’abonnement avec un onglet dans la barre de titre de la fenêtre : ses couleurs, votre forfait et ses seuls serveurs.',
    tabTicks: [
      'L’onglet V2pn reste du V2pn tout simple.',
      '<kbd>Ctrl</kbd>+<kbd>Tab</kbd> change d’onglet ; la connexion n’est pas interrompue.',
      'Vous ne venez pas d’un fournisseur : pas d’onglets.',
    ],
    tabCaption: 'L’onglet Configra, le premier fournisseur dans V2pn.',
    tabCta: 'Fournisseurs',

    installTitle: 'Télécharger',
    installVersion: 'Version {v}. Se met à jour toute seule toutes les six heures, à partir de versions signées.',
    commandTitle: 'Ou avec une seule commande',
    commandText: 'La commande télécharge la dernière version, la vérifie d’après la liste des fichiers de la version et installe V2pn sans droits d’administrateur. Si l’ordinateur a v2rayN, V2pn reprend ses serveurs.',
    commandWin: 'Windows, dans le Terminal (<kbd>Win</kbd>+<kbd>X</kbd> → Terminal)',
    commandMac: 'macOS, dans le Terminal',
    copy: 'Copier',
    afterDownload: 'Que faire après le téléchargement',

    faqTitle: 'Questions',
    faqMore: 'Toute la documentation',
    faq: [
      { q: 'Combien coûte V2pn ?', a: 'Rien. Le code est ouvert sous GPL-3.0 sur GitHub. Vous ne payez que votre fournisseur, pour un abonnement.' },
      { q: 'Où trouver des serveurs ?', a: 'Chez un fournisseur VPN : V2pn ne vend pas de serveurs. Un lien d’abonnement ou un lien de serveur comme vless://… convient.' },
      { q: 'Existe-t-il un V2pn pour téléphone ?', a: 'Non. V2pn fonctionne sous Windows 10 et 11 (x64 et ARM) et sous macOS 13.6 et plus récent (Apple silicon et Intel).' },
      { q: 'Pourquoi Windows m’avertit-il au lancement ?', a: 'V2pn n’a pas de signature de développeur payante. Appuyez sur « Informations complémentaires », puis sur « Exécuter quand même ». L’installation par commande évite cette fenêtre.' },
      { q: 'Comment passer de v2rayN à V2pn ?', a: 'Au premier lancement, V2pn propose de reprendre les serveurs, abonnements et réglages de v2rayN. Les fichiers de v2rayN restent en place : vous pouvez y revenir.' },
      { q: 'Que se passe-t-il si la connexion tombe ?', a: 'Si le serveur cesse de répondre, V2pn passe tout seul sur un serveur qui fonctionne dans le même pays et vous le dit. S’il ne peut pas rétablir la connexion, V2pn se déconnecte par défaut et Internet passe en direct. Activez le kill switch dans les Paramètres : Internet reste alors fermé jusqu’à ce que V2pn se reconnecte ou que vous appuyiez sur Se déconnecter.' },
      { q: 'Mon réseau bloque la connexion. Que faire ?', a: 'Activez « Contournement des blocages » dans les Paramètres. V2pn dit ce que votre réseau bloque exactement et trouve un moyen de se connecter.' },
      { q: 'Peut-on contrôler V2pn depuis un terminal ou un assistant IA ?', a: 'Oui. v2pnctl est fourni avec V2pn : état, serveurs, connexion, mode et route depuis la ligne de commande, et v2pnctl mcp branche V2pn sur Claude Code, Claude Desktop et Cursor. La fonction est désactivée tant que vous ne l’activez pas dans les Paramètres.' },
      { q: 'Dans quelle langue est la fenêtre de V2pn ?', a: 'L’anglais ou le russe se choisit à la première étape. Sept autres langues, dont 简体中文, Français et Bahasa Indonesia, sont dans Apparence : l’icône de palette dans la barre de titre de la fenêtre.' },
    ],

    altConnected: 'La fenêtre de V2pn : à gauche Accueil avec la connexion rapide et les serveurs récents, l’Allemagne en surbrillance sur la carte de l’Europe avec l’étiquette « Frankfurt 38 ms », en haut Se déconnecter, le mode Proxy et la route « Tout via le VPN », en bas la latence, le trafic de la session et la courbe de débit',
    altRouting: 'La même fenêtre avec le menu « Ce qui passe par le VPN » ouvert : trois préréglages, l’interrupteur de blocage des publicités et vos propres règles',
    altPartner: 'L’onglet Configra dans V2pn : un interrupteur, une carte et la vitesse dessinés en caractères, à droite les serveurs et le bouton qui trouve le plus rapide',
  },

  download: {
    title: 'Télécharger V2pn pour Windows et macOS',
    description: 'Téléchargez V2pn pour Windows 10 et 11 (x64, ARM64) et macOS 13.6+ (Apple silicon et Intel), gratuitement. Un installateur, un ZIP et l’installation par une seule commande. Il vous faut votre propre abonnement ou un lien de serveur.',
    h1: 'Télécharger V2pn',
    lead: 'Un client pour Windows et macOS. Pour vous connecter, il vous faut un abonnement ou un lien de serveur d’un fournisseur : V2pn ne vend pas de serveurs.',
    pick: 'Choisir un fichier',
    detail: 'Windows 10 et 11, macOS 13.6 et plus récent',
    version: 'version {v}',
    phone: 'Vous êtes sur un téléphone. V2pn fonctionne sur les ordinateurs Windows et macOS : ouvrez cette page sur l’un d’eux.',
    altWindow: 'La fenêtre de V2pn avant la connexion : Non protégé, Allemagne, Francfort, un bouton Se connecter, le mode et la route, la carte de l’Europe et la liste des serveurs récents',
    filesLabel: 'Tous les fichiers',
    commandsTitle: 'Une commande, sans fenêtre SmartScreen',
    commandsText: 'Elle télécharge la dernière version, la vérifie d’après la liste des fichiers de la version, installe V2pn sans droits d’administrateur et l’ouvre. Si l’ordinateur a v2rayN, V2pn reprend ses serveurs et ses réglages.',
    commandWin: 'Windows : Terminal (<kbd>Win</kbd>+<kbd>X</kbd>, « Terminal »)',
    commandMac: 'macOS : Applications, Utilitaires, Terminal',
    portable: 'Vous voulez un dossier sans installateur ? Le ZIP portable pour Windows : <a href="/r/windows-x64-zip">x64</a> · <a href="/r/windows-arm64-zip">ARM64</a>. Décompressez-le hors de Program Files et lancez V2pn.exe.',
    stepsTitle: 'Après le téléchargement',
    steps: [
      {
        title: 'Ouvrez V2pn',
        text: [
          'Windows : lancez l’installateur téléchargé et appuyez sur Installer. Si Windows indique qu’il a protégé votre ordinateur, appuyez sur « Informations complémentaires », puis sur « Exécuter quand même ». Aucun droit d’administrateur n’est nécessaire.',
          'Mac : ouvrez le DMG et faites glisser V2pn dans Applications. La première fois, autorisez son lancement : Réglages Système, Confidentialité et sécurité, Ouvrir quand même.',
          'Sur le premier écran, choisissez la langue.',
        ],
        alt: 'Le premier lancement de V2pn : le choix de la langue et un bouton Commencer',
      },
      {
        title: 'Ajoutez un lien',
        text: [
          'Copiez le lien d’abonnement de votre fournisseur, ou un lien de serveur comme vless://… À l’étape « Vos serveurs », appuyez sur « Coller le lien » ou ajoutez un abonnement.',
          'Le bot de votre fournisseur a-t-il un bouton « Connect in V2pn » ? Appuyez dessus : V2pn ajoute l’abonnement lui-même. Et si l’ordinateur avait v2rayN, Hiddify ou Clash, V2pn propose de reprendre les serveurs de là.',
        ],
        alt: 'L’étape « Vos serveurs » : coller un lien, ajouter un abonnement ou reprendre depuis un autre programme',
      },
      {
        title: 'Appuyez sur Se connecter',
        text: ['À la même étape, V2pn montre le serveur, le mode et la route choisis. Appuyez sur Se connecter : « Proxy connected » ou « VPN connected » apparaît après la vérification de la connexion.'],
        alt: 'La fenêtre de V2pn avant la connexion : Non protégé, Allemagne, Francfort, un bouton orange Se connecter, au-dessous le mode Proxy et la route « Tout via le VPN »',
      },
    ],
    stepsMore: 'En détail : <a class="link" href="/docs/install/">installation</a>, <a class="link" href="/docs/start/">première connexion</a>, <a class="link" href="/docs/move/">passer d’autres programmes à V2pn</a>.',
    stepsNote: '',
    trustTitle: 'D’où viennent les fichiers',
    trustText: 'Les fichiers viennent des versions publiées sur GitHub. Chaque version est signée avec une clé dont la moitié publique est intégrée à V2pn : il n’installera pas un paquet modifié ou à moitié téléchargé, d’où qu’il vienne.',
    allVersions: 'Toutes les versions sur GitHub',
    changelog: 'Nouveautés',
  },

  docs: {
    title: 'Documentation de V2pn',
    description: 'Comment installer V2pn, se connecter, choisir un mode et une route, reprendre ses serveurs d’un autre programme, piloter V2pn depuis un terminal, et que faire quand quelque chose ne va pas.',
    kicker: 'Documentation',
    forPeople: 'Utilisateurs',
    forProviders: 'Fournisseurs',
    overview: 'Aperçu',
    guideRu: 'Руководство (en russe)',
    guideEn: 'Guide in English (en anglais)',
    schema: 'partner.schema.json',
    onThisPage: 'Sur cette page',
    pager: 'Pages voisines',
    prev: 'Précédent',
    next: 'Suivant',
    guideRow: 'Guide du fournisseur',
    guideRowText: 'En-têtes d’abonnement, un onglet à vous, un bouton pour votre bot, connexion par code et droits spéciaux. En russe et en anglais.',
    breadcrumbDocs: 'Documentation',
  },

  notFound: {
    title: 'Aucune route ne mène ici',
    description: 'Cette page n’existe pas sur le site de V2pn.',
    text: 'Cette page n’existe pas sur le site. Les deux routes ci-dessus mènent là où il y en a.',
    direct: 'En direct',
    server: 'Par le serveur',
    toHome: 'À l’accueil',
    toDocs: 'À la documentation',
  },
};
