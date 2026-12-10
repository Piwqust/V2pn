---
title: "Serveurs et abonnements"
description: "Comment V2pn présente les serveurs : Accueil, pays, abonnements, favoris, le serveur le plus rapide, latence, trafic et durée du forfait, abonnements à configurations complètes et limite d’appareils, panneau de la zone de notification."
order: 4
---

À gauche de la fenêtre, trois onglets : **Accueil**, **Pays** et **Abonnements**. <kbd>Ctrl</kbd>+<kbd>1</kbd>…<kbd>3</kbd> les changent, <kbd>Ctrl</kbd>+<kbd>F</kbd> cherche dans tous les serveurs.

## Accueil

- **Quick connect :** le serveur le plus rapide d’après le dernier test de latence. Si le test date de plus de 30 minutes, V2pn reteste les serveurs les plus rapides, les favoris et les récents avant de se connecter.
- **Favoris :** les cinq premiers ; le reste sous « Show all favorites ». L’étoile à côté d’un serveur, ou <kbd>Ctrl</kbd>+<kbd>B</kbd>, en ajoute un. Les favoris survivent à une mise à jour d’abonnement.
- **Récents :** les trois derniers serveurs par lesquels vous vous êtes connecté.
- **Fastest now :** les cinq serveurs à la meilleure latence. Cette liste et les statistiques sont désactivées par défaut : activez-les dans Apparence ou par un clic droit sur la liste.

Chaque rubrique n’apparaît que si elle contient quelque chose, et un serveur n’apparaît qu’une fois.

## Pays

Les serveurs sont regroupés par pays, avec leur meilleure latence. Les séries comme « AUTO 1/34 » sont regroupées sur une ligne. La carte zoome sur le pays du serveur choisi et plante une épingle sur sa ville. L’en-tête de la liste trie les pays par nom, latence ou usage.

## Abonnements

Un abonnement montre combien de trafic reste et jusqu’à quand il est payé, si le fournisseur le signale. Le menu de l’abonnement (⋮ ou clic droit) : mettre à jour, tester la latence, supprimer les serveurs qui ne répondent pas, modifier, supprimer.

La ligne de l’abonnement dit comment la dernière mise à jour s’est terminée : « site unreachable », « no servers sent » ou « not a subscription ». Les serveurs enregistrés continuent de fonctionner. Si le site du fournisseur est bloqué, il y a « Update through the VPN ». Une mise à jour automatique ratée est retentée après 15 minutes, puis après une heure, puis à l’intervalle habituel.

### Abonnements à configurations complètes

Certains panneaux (Remnawave, par exemple) envoient des configurations Xray complètes au lieu de liens de serveurs. V2pn les décompose : une configuration à un seul serveur devient ce serveur (VLESS, Hysteria2, etc.), avec une latence, un drapeau sur la carte et le routage de V2pn, et il se connecte avec les réglages propres du fournisseur, si bien que rien de ce que le lien omettrait n’est perdu. Une configuration « AUTO » devient un groupe des mêmes serveurs ; si aucun ne répond, le trafic est bloqué au lieu de passer à côté du VPN. Les configurations qu’on ne peut pas décomposer (chaînes, configurations à vous) ont leur latence mesurée sur un cœur de test à part.

Si les configurations du fournisseur apportent leurs propres règles, l’abonnement reçoit un interrupteur **Provider's rules** : activé, ses serveurs suivent le chemin fixé par le fournisseur (sites et banques russes en direct, par exemple), tandis que les sites et programmes que vous avez épinglés restent comme ils sont. Les lignes que les panneaux envoient en guise de faux serveurs (« Check the ping », « Update for fresh servers ») ne sont pas ajoutées comme serveurs : leur texte s’affiche sous l’annonce de l’abonnement.

### Limite d’appareils

Des panneaux comme Remnawave comptent les appareils, et V2pn leur envoie les en-têtes dont ils ont besoin (`x-hwid`, le système et le modèle), comme Happ et INCY. L’identifiant est calculé à partir de celui de l’ordinateur avec un sel que seul V2pn utilise : une réinstallation ne prend donc pas une place de plus. Quand la limite du forfait est atteinte, l’abonnement le dit et indique où libérer une place.

## Statistiques

Désactivées par défaut. Si vous les activez, V2pn retient quels serveurs vous utilisez et lesquels répondent. Tout reste sur cet ordinateur ; vous pouvez effacer et désactiver au même endroit.

## La zone de notification et la barre des menus

Un clic droit sur l’icône de V2pn dans la zone de notification de Windows ouvre un panneau : en haut le serveur avec son drapeau, l’état et la latence, et un bouton rond qui connecte et déconnecte ; au-dessous le serveur le plus rapide, vos favoris et vos serveurs récents en cartes à un clic, deux interrupteurs (Proxy ou VPN, ce qui passe par le VPN) et une rangée d’icônes : coller un lien, mettre à jour les abonnements (aussi via le VPN), copier la commande proxy pour un terminal, ouvrir la fenêtre, Paramètres, Quitter. Le panneau reste ouvert pendant que vous changez le serveur, le mode et la route. Sur un Mac, la même chose se trouve dans le menu de la barre des menus : serveurs avec drapeaux et latence, mode et route.
