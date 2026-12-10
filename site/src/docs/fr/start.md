---
title: "Première connexion"
description: "Comment ajouter l’abonnement de votre fournisseur ou un lien de serveur dans V2pn et se connecter, ce qu’est l’onglet d’un fournisseur, et la connexion par code."
order: 2
---

Pour vous connecter, il faut un abonnement ou un lien de serveur d’un fournisseur VPN : V2pn ne vend pas de serveurs. Tout ce qui fonctionne dans v2rayN fonctionne ici : VLESS, VMess, Trojan, Shadowsocks, Hysteria2, TUIC et WireGuard.

## Trois étapes

1. Copiez le lien d’abonnement de votre fournisseur, ou un lien de serveur comme `vless://…`.
2. Dans V2pn, appuyez sur **Coller depuis le presse-papiers** (<kbd>Ctrl</kbd>+<kbd>V</kbd>, <kbd>⌘</kbd>+<kbd>V</kbd> sur un Mac).
3. Choisissez un serveur dans la liste ou sur la carte et appuyez sur **Se connecter**.

## Premier lancement

Une installation neuve ouvre deux étapes par-dessus la fenêtre. Vous pouvez les passer.

1. **Langue.** English ou Русский. V2pn redémarre dans la langue choisie et revient à cette étape. Sept autres langues (简体中文, 繁體中文, فارسی, Français, Magyar, Bahasa Indonesia, Azərbaycan dili) se choisissent ensuite dans Apparence.
2. **Vos serveurs.** Collez un lien, ajoutez un abonnement, scannez un QR code (sous Windows) ou reprenez des serveurs d’un autre programme. Dès que la liste est prête, la même étape montre le serveur choisi, le mode et la route, avec **Se connecter** en bas.

**Changer le mode et la route** ouvre les préréglages avant la connexion. V2pn demande les droits dont le mode VPN a besoin au moment où vous vous connectez.

Un nouvel abonnement se met à jour tout seul toutes les 12 heures.

## Le bouton d’un fournisseur

Si le bot ou le site de votre fournisseur a un bouton **Connect in V2pn**, appuyez dessus : V2pn s’ouvre et ajoute l’abonnement lui-même. Pas encore de V2pn ? La page du fournisseur permet de le télécharger ; après l’installation, appuyez de nouveau sur le bouton.

Un fournisseur qui travaille avec V2pn a son propre onglet dans la barre de titre de la fenêtre, à côté de l’onglet V2pn : ses couleurs, votre forfait, ses boutons et ses seuls serveurs. <kbd>Ctrl</kbd>+<kbd>Tab</kbd> change d’onglet ; la connexion n’est pas interrompue. L’onglet V2pn reste ordinaire : tous vos serveurs.

## Connexion par code

Certains fournisseurs permettent de se connecter sans lien. Au premier lancement, appuyez sur « I have a subscription from a provider » (si V2pn est déjà configuré : « + », « Sign in with a provider »). V2pn affiche un code ; confirmez-le dans le bot du fournisseur et l’abonnement s’ajoute tout seul.
