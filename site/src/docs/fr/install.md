---
title: "Installation"
description: "Comment installer V2pn sous Windows et macOS avec une seule commande ou un installateur, que faire des avertissements SmartScreen et Gatekeeper, et comment le désinstaller."
order: 1
---

V2pn fonctionne sous Windows 10 et 11 (x64 et ARM64) et sous macOS 13.6 et plus récent (Apple silicon et Intel). Pas besoin d’installer .NET : il est inclus.

## Windows

### Avec une seule commande

Ouvrez le Terminal (<kbd>Win</kbd>+<kbd>X</kbd>, « Terminal ») et exécutez :

```powershell
irm https://github.com/Piwqust/V2pn/releases/latest/download/install.ps1 | iex
```

Le script télécharge la dernière version, la vérifie d’après la liste des fichiers de la version, l’installe dans `%LOCALAPPDATA%\Programs\V2pn`, ajoute des raccourcis au menu Démarrer et au bureau, puis lance V2pn. Pas de droits d’administrateur, pas de fenêtre SmartScreen. Si l’ordinateur a v2rayN, V2pn reprend aussitôt ses serveurs et ses réglages.

### Depuis un fichier

1. Téléchargez l’[installateur pour Windows](/r/windows-x64) ([pour ARM64](/r/windows-arm64)).
2. Lancez-le. Windows peut afficher « Windows a protégé votre ordinateur » : V2pn n’a pas de signature de développeur payante. Appuyez sur **Informations complémentaires**, puis sur **Exécuter quand même**.
3. L’installateur place V2pn dans `%LOCALAPPDATA%\Programs\V2pn` pour votre utilisateur Windows, sans droits d’administrateur, l’ajoute au menu Démarrer (et au bureau, sauf si vous décochez la case) et propose de reprendre les serveurs de v2rayN.

**Version portable :** le [ZIP pour Windows](/r/windows-x64-zip) ([pour ARM64](/r/windows-arm64-zip)) contient la même application. Décompressez-le dans un dossier où vous pouvez écrire (pas dans `Program Files` : les réglages et les serveurs sont à côté du programme) et lancez `V2pn.exe`.

## macOS

### Avec une seule commande

Ouvrez le Terminal (Applications, Utilitaires, Terminal) et exécutez :

```bash
curl -fsSL https://github.com/Piwqust/V2pn/releases/latest/download/install.sh | bash
```

Le script choisit la version pour votre Mac, la vérifie d’après la liste des fichiers de la version, place V2pn dans Applications et l’ouvre, sans l’avertissement de développeur non identifié.

### Depuis un fichier

1. Téléchargez la version : [Apple silicon](/r/macos-arm64) (M1 et plus récent) ou [Intel](/r/macos-x64). Vous ne savez pas laquelle ? Menu Pomme, « À propos de ce Mac » : « Puce Apple M… » signifie Apple silicon, « Processeur Intel » signifie Intel.
2. Ouvrez le `.dmg` et faites glisser V2pn dans Applications.
3. Lancez V2pn. macOS dira qu’il ne peut pas vérifier le développeur. Ouvrez Réglages Système, Confidentialité et sécurité, faites défiler et appuyez sur **Ouvrir quand même** à côté de V2pn. Une seule fois.

S’il n’y a pas de bouton **Ouvrir quand même**, exécutez `xattr -cr /Applications/V2pn.app` dans le Terminal et relancez V2pn.

### Sur un Mac

- V2pn a une icône dans la barre des menus et peut y travailler fenêtre fermée : Paramètres, Général, « Hide to the tray on close ». <kbd>⌘</kbd>+<kbd>Q</kbd> quitte le programme.
- Le mode VPN demande le mot de passe du Mac : il crée une interface réseau, ce que macOS ne permet qu’à un administrateur.
- Les réglages et les serveurs se trouvent dans `~/Library/Application Support/V2pn`.

## La commande `v2pnctl`

`v2pnctl` est fourni avec V2pn pour le piloter depuis un terminal et depuis des assistants IA (voir [Ligne de commande et IA](/fr/docs/cli/)). L’installateur pour Windows ajoute le dossier de V2pn au PATH de votre utilisateur, sans droits d’administrateur, et la désinstallation le retire. Si V2pn est arrivé par une mise à jour, il ajoute lui-même son dossier au PATH une fois, à son prochain démarrage ; si vous le retirez, V2pn ne le remet pas. Les copies portables ne sont pas touchées.

## Désinstallation

- **Windows, installé avec l’installateur :** Paramètres, Applications, Applications installées, V2pn. Il demande s’il faut garder vos serveurs et réglages pour la prochaine installation.
- **Windows, installé avec la commande ou décompressé depuis le ZIP :** quittez V2pn par l’icône de la zone de notification et supprimez le dossier de V2pn (`%LOCALAPPDATA%\Programs\V2pn` ou celui où vous l’avez décompressé) et les raccourcis. Les réglages et les serveurs sont dans ce même dossier.
- **macOS :** quittez V2pn, déplacez-le d’Applications vers la Corbeille et supprimez `~/Library/Application Support/V2pn`.
