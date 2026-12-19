# Objectifs produit — Audit UX validé

**Statut :** cahier des charges validé par le propriétaire, implémentation en cours.  
**Branche de référence :** `feature/ux-experience`.  
**Règle :** aucune recommandation de cet audit ne peut être considérée comme terminée sur la seule base d'un commit. Elle doit satisfaire ses critères d'acceptation et être vérifiée sur l'application.

Ce document transforme l'audit UX validé le 19 décembre 2026 en objectifs persistants du projet. Il complète la roadmap technique ; il ne la remplace pas.

## Objectif produit

Rendre UltimateManager immédiatement compréhensible et agréable à utiliser au quotidien par un professionnel : navigation évidente, actions prévisibles, écrans sobres, construction de fiches accessible sans expertise technique, absence de sauvegardes manuelles répétitives et retours visuels fiables.

Le problème principal identifié par l'audit n'est pas un bouton isolé : c'est le manque de cohérence entre les parcours, les modes d'édition, la construction des formulaires et les repères visuels. Les lots ci-dessous doivent donc être traités comme un ensemble cohérent.

## Principes non négociables

1. **Une action principale claire par écran.** Les actions secondaires sont discrètes et contextuelles.
2. **Pas de sauvegarde manuelle répétitive.** Les modifications du contenu sont enregistrées automatiquement, avec un état de sauvegarde compréhensible et une possibilité de récupération/annulation.
3. **Contenu et structure sont deux responsabilités distinctes.** Modifier les valeurs d'un contact ne modifie jamais son modèle ; modifier le modèle ne doit jamais écraser les valeurs des contacts.
4. **La structure est manipulable visuellement.** Les pages, blocs et champs peuvent être ajoutés, modifiés et réordonnés par glisser-déposer avec des cibles et un retour visuel clairs.
5. **Ne pas réinventer ce qui fonctionne.** L'agenda et les rendez-vous sont confirmés fonctionnels : améliorer leur lisibilité sans réécrire leur logique métier ni casser les parcours existants.
6. **Préserver les données et les fonctions existantes.** Exports, sauvegardes externes, import, rendez-vous, templates et données historiques doivent rester compatibles.
7. **Les outils sont secondaires.** Ils ne doivent pas concurrencer les parcours métier principaux.

## Lots et objectifs d'acceptation

### Lot 1 — Navigation et repères

- [ ] Organiser la navigation autour des usages métier : Contacts, Groupes, Activités et Agenda, selon la disponibilité réelle des modules.
- [ ] Garder les outils, paramètres, import/export et fonctions utilitaires dans un accès secondaire clairement identifiable.
- [ ] Ne pas afficher de destination vide ou trompeuse : Groupes et Activités ne deviennent des destinations actives que lorsque leurs parcours sont utilisables ; en attendant, leur statut doit être explicite.
- [ ] À l'ouverture, arriver sur le répertoire Contacts, sans écran d'accueil générique inutile.
- [ ] Uniformiser titres, marges, typographie, boutons, cartes, états vides, chargement, erreurs et confirmations.
- [ ] Chaque écran présente une action principale identifiable ; les actions secondaires sont placées au plus près de l'élément concerné.

**Acceptation :** un nouvel utilisateur peut identifier sans explication où retrouver ses contacts, accéder à l'agenda et trouver les outils secondaires. Aucun bouton concurrent ou décoratif ne détourne du parcours principal.

### Lot 2 — Répertoire Contacts

- [ ] Améliorer la recherche pour qu'elle soit immédiate, tolérante et cohérente avec les informations réellement indexées.
- [ ] Rechercher en saisissant librement un nom ou un tag ; la recherche doit porter sur les deux sans obliger à choisir une valeur exacte.
- [ ] Proposer les tags existants sous forme de filtres visuels sélectionnables (chips), pas dans un Picker technique ; rendre la suppression des filtres évidente.
- [ ] Ajouter un tri compréhensible et prévisible (nom, récemment modifié, et critères réellement disponibles).
- [ ] Clarifier les actions sur un contact : ouvrir, modifier, appeler/contacter si disponible, supprimer avec confirmation.
- [ ] Conserver un état vide utile, un indicateur de chargement et un retour d'erreur compréhensible.
- [ ] Garder l'ajout de contact évident, sans multiplier les boutons + concurrents.

**Acceptation :** l'utilisateur peut retrouver un contact dans un répertoire volumineux, réduire la liste par filtre, changer son ordre et accéder à ses actions sans chercher dans plusieurs menus. Les critères de recherche/tri ne doivent pas promettre des champs non indexés.

### Lot 3 — Fiche Contact : consultation et édition du contenu

- [ ] Avoir un rendu cohérent entre consultation et modification ; seuls les contrôles d'édition changent.
- [ ] Le bouton « Modifier » active exclusivement l'édition du contenu ; le crayon ouvre l'édition de structure.
- [ ] Enregistrer automatiquement les changements après une courte temporisation et avant de quitter l'écran, sans bouton « Enregistrer » permanent.
- [ ] Afficher un indicateur discret mais fiable : modification en cours, sauvegarde, enregistré, échec.
- [ ] Terminer explicitement la session d'édition avec « Terminer » : attendre la dernière sauvegarde, vérifier son succès, puis revenir en consultation.
- [ ] Proposer « Annuler » pour restaurer l'état présent au début de la session d'édition, même si certaines modifications ont déjà été autosauvegardées.
- [ ] En cas d'échec, ne jamais afficher « enregistré » ni fermer la session ; conserver les changements récupérables et proposer une reprise.
- [ ] Éviter les dialogues de confirmation à chaque modification ; réserver les confirmations aux opérations destructrices ou ambiguës.
- [ ] Vérifier les types de champs : texte, texte long, case à cocher, date, liste, téléphone, email, adresse/coordonnées, document et rendez-vous.
- [ ] Les actions téléphone, email, carte, document et rendez-vous doivent être contextuelles au champ concerné.

**Acceptation :** une modification simple est persistée sans bouton Enregistrer, survit à la navigation et à la réouverture, et son état est compréhensible. « Terminer » ferme la session uniquement après confirmation de la dernière sauvegarde ; « Annuler » restaure les valeurs de début de session, y compris celles déjà persistées par autosave. Une panne de sauvegarde ne provoque ni perte silencieuse ni faux succès. Les valeurs et la structure restent séparées.

### Lot 4 — Éditeur de structure et construction des fiches

- [ ] Rendre le mode structure immédiatement reconnaissable et distinct du mode contenu.
- [ ] Permettre de réordonner les pages, les blocs et les champs par glisser-déposer ; le déplacement doit fonctionner sur appareil Android tactile, pas seulement être présent dans le XAML.
- [ ] Permettre de déposer un bloc ou un champ indépendant sur l'onglet d'une autre page pour le déplacer entre pages, sans modifier ses identifiants ni les valeurs du contact ; les champs appartenant à un bloc restent dans leur bloc.
- [ ] Afficher une cible de dépôt et un retour visuel pendant le déplacement ; gérer les dépôts invalides sans perte ni duplication.
- [ ] Supprimer les anciennes flèches haut/bas lorsqu'un glisser-déposer fiable les remplace.
- [ ] Placer un bouton + d'ajout de page directement à côté des onglets de pages.
- [ ] Proposer une palette visuelle d'éléments à ajouter, avec blocs et types de champs que l'utilisateur peut glisser vers une page ou un bloc ; ne pas cacher ce parcours dans des menus d'action successifs.
- [ ] Corriger le contraste de la page sélectionnée : l'onglet actif doit être immédiatement reconnaissable dans tous les thèmes.
- [ ] Clarifier visuellement la différence entre un bloc (groupe de champs) et un champ indépendant.
- [ ] Réduire les actions visibles en permanence ; afficher modifier, supprimer, enregistrer comme modèle et autres actions dans le contexte de l'élément.
- [ ] Permettre de modifier un champ directement depuis son crayon (nom, type, options et propriétés pertinentes), sans mode global ambigu.
- [ ] Simplifier le parcours de création et de modification des templates ; éviter de demander des décisions techniques inutiles.
- [ ] Fournir un aperçu fidèle du rendu réel du template, pas uniquement une liste abstraite de définitions.
- [ ] Exiger un nom explicite pour tout champ indépendant et valider les structures avant sauvegarde.
- [ ] Préserver les valeurs des contacts lors de toute évolution de structure, avec règles explicites pour les changements de type et suppressions.

**Acceptation :** un utilisateur peut créer une fiche complète, ajouter pages/blocs/champs, changer leur ordre par toucher-glisser, prévisualiser le résultat, enregistrer un template et appliquer le template sans perdre les valeurs existantes. Chaque action a un résultat visuel évident.

### Lot 5 — Cohérence visuelle et réduction de la charge cognitive

- [ ] Réduire les actions simultanément visibles et les libellés techniques.
- [ ] Employer des libellés orientés utilisateur et cohérents d'un écran à l'autre.
- [ ] Uniformiser les états actif/inactif, sélectionné, verrouillé, lecture seule, erreur et sauvegarde.
- [ ] Éviter les champs qui ressemblent à des zones éditables lorsqu'ils sont en consultation.
- [ ] Rendre les zones tactiles confortables et les gestes découvrables ; ne pas dépendre d'un geste caché pour une action essentielle.
- [ ] Ajouter des confirmations uniquement là où elles protègent réellement contre une perte ou une action irréversible.
- [ ] Vérifier les thèmes clair/sombre et les thèmes de couleur existants.

**Acceptation :** chaque écran expose une hiérarchie visuelle stable, les éléments interactifs sont identifiables, les états sont perceptibles et les actions essentielles restent accessibles sans geste caché.

### Lot 6 — Agenda : lisibilité sans régression

- [ ] Conserver le fonctionnement actuel de l'agenda et des rendez-vous.
- [ ] Distinguer visuellement les jours du mois courant des jours affichés en débordement du mois précédent/suivant.
- [ ] Rendre la date sélectionnée, aujourd'hui et les jours avec rendez-vous clairement différenciables entre eux.
- [ ] Conserver la navigation mensuelle, le retour à aujourd'hui, la liste des rendez-vous et l'ouverture d'une fiche liée.
- [ ] Préserver le format horaire 24 h et les notifications/rappels déjà configurés.
- [ ] Ne pas refondre l'agenda métier sans nouvel audit et validation explicite.

**Acceptation :** l'utilisateur comprend immédiatement le mois courant, la date sélectionnée, aujourd'hui et les rendez-vous, sans confusion sur les jours adjacents. Les scénarios agenda existants continuent de passer.

### Lot 7 — Préservation, qualité et validation réelle

- [ ] Préserver import/export, sauvegarde locale et sauvegarde externe ; aucune simplification UX ne doit supprimer une capacité existante.
- [ ] Ajouter des tests de régression pour recherche, filtres, tri, navigation, modes d'édition, autosave, annulation/récupération, structure, templates et agenda.
- [ ] Tester les migrations et la conservation des valeurs sur des données historiques représentatives.
- [ ] Exécuter le harness SQLite et le build Android Release sur le HEAD exact de la branche.
- [ ] Tester les parcours tactiles sur Android réel ou émulateur : glisser-déposer pages/blocs/champs, édition, navigation pendant une sauvegarde et reprise après erreur.
- [ ] Vérifier les thèmes clair/sombre et les différentes tailles d'écran.
- [ ] Ne déclarer un lot terminé qu'avec les preuves de test correspondantes et une revue UX du parcours complet.

**Acceptation :** aucun lot n'est « terminé » sur la seule base d'une compilation ou de la présence de contrôles XAML. Les scénarios utilisateur et la conservation des données sont vérifiés.

## Ordre de réalisation retenu

1. **Fondations UX :** navigation, repères, cohérence des modes et états d'écran.
2. **Fiche et moteur de construction :** autosave fiable, distinction contenu/structure, éditeur tactile et templates.
3. **Répertoire et organisation :** recherche, filtres, tri et actions contextuelles.
4. **Finition :** cohérence visuelle, agenda, accessibilité et validation multi-écrans.

Les lots peuvent être développés en sous-étapes techniques, mais les critères d'acceptation restent ceux de ce document. L'ordre ne permet pas de déclarer oubliées les recommandations des lots ultérieurs.

## Règle de gouvernance des audits validés

Lorsqu'un audit est validé par le propriétaire :

1. ses conclusions deviennent des objectifs persistants dans ce document ou un document dédié lié depuis la roadmap ;
2. chaque recommandation est transformée en tâche vérifiable et en critère d'acceptation ;
3. les objectifs sont classés par priorité, dépendances et risques ;
4. l'état est suivi explicitement : À faire, En cours, Implémenté non vérifié, Vérifié, Bloqué ;
5. chaque changement de statut cite le commit et les tests/preuves correspondants ;
6. aucun objectif validé n'est retiré, réduit ou remplacé sans décision explicite du propriétaire ;
7. avant chaque nouvelle mission, l'orchestrateur relit les objectifs validés et sélectionne le prochain objectif non terminé ;
8. après chaque lot, un rapport compare les critères d'acceptation aux résultats observés et met à jour ce document.

**Cette règle s'applique à tous les audits futurs du projet, pas uniquement à l'audit UX.**
