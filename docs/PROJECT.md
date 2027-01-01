# UltimateManager — vision produit et règles UX

> **Source de vérité produit.** Ce document regroupe la vision, les exigences UX validées et les recommandations durables. Les propositions futures ne sont pas des fonctionnalités acquises. L'état réellement livré est dans [STATUS.md](STATUS.md) ; l'architecture et les décisions techniques sont dans [ARCHITECTURE.md](ARCHITECTURE.md).


---

# Vision produit — UltimateManager

## Statut du document

Ce document décrit la vision cible. Les fonctionnalités mentionnées comme cibles ne sont pas nécessairement implémentées.

## Vision

UltimateManager est une application .NET MAUI .NET 10, local-first, destinée à la gestion de données métier personnalisables.

Elle doit pouvoir être utilisée :

- par une personne seule dans un espace personnel ;
- par plusieurs utilisateurs dans une organisation ;
- avec plusieurs Workspaces indépendants ;
- avec des groupes réunissant utilisateurs et contacts externes.

## Capacités cibles

- Contacts et clients.
- Tâches, projets et agenda.
- Documents.
- Objets métier standards personnalisables.
- Création de types d’objets personnalisés.
- Templates et vues configurables.
- Workflows métier.
- Fonctionnement offline.
- Synchronisation cloud future.
- Commercialisation par abonnement.

## Principes produit

- Les données sont isolées par Workspace.
- La modification des données d’une fiche ne modifie pas sa structure.
- La structure est éditée séparément via les templates.
- Les templates créés depuis une fiche ne sont ajoutés à la liste que sur demande explicite.
- L’utilisateur peut choisir un template lors de la création et visualiser un aperçu.
- La cartographie doit commencer avec OpenStreetMap derrière une abstraction remplaçable.

## État actuel vérifié

Le code actuel contient un modèle `Client`, un Workspace local, un moteur de templates/blocs/champs et des sauvegardes locales. Les utilisateurs, groupes, permissions, projets, tâches, événements, documents métier, workflows et synchronisation cloud ne sont pas encore implémentés comme sous-systèmes cibles.

## Charte graphique

La charte graphique, les six couleurs d'identité des modules, les couleurs fonctionnelles, la palette des visualisations, les tags, les surfaces neutres et les règles d'accessibilité sont définis dans [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md). Cette charte est une règle UX validée et doit être respectée par tous les écrans et agents.

## Références

- [Architecture](ARCHITECTURE.md)
- [Roadmap](STATUS.md)
- [État d’implémentation](STATUS.md)


---

# Objectifs produit — Audit UX validé

**Statut :** cahier des charges validé par le propriétaire, implémentation en cours.  
**Branche de référence :** la branche de travail explicitement autorisée dans la session Git en cours ; ne pas inscrire un nom de branche permanent ici.  
**Règle :** aucune recommandation de cet audit ne peut être considérée comme terminée sur la seule base d'un commit. Elle doit satisfaire ses critères d'acceptation et être vérifiée sur l'application.

Ce document transforme l'audit UX validé le 19 décembre 2026 en objectifs persistants du projet. Il complète la roadmap technique ; il ne la remplace pas.

## Objectif produit

Rendre UltimateManager immédiatement compréhensible et agréable à utiliser au quotidien par un professionnel : navigation évidente, actions prévisibles, écrans sobres, construction de fiches accessible sans expertise technique, absence de sauvegardes manuelles répétitives et retours visuels fiables.

Le problème principal identifié par l'audit n'est pas un bouton isolé : c'est le manque de cohérence entre les parcours, les modes d'édition, la construction des formulaires et les repères visuels. Les lots ci-dessous doivent donc être traités comme un ensemble cohérent.

## Principes non négociables

1. **Une action principale claire par écran.** Les actions secondaires sont discrètes et contextuelles.
2. **Pas de sauvegarde manuelle répétitive.** Les modifications du contenu sont enregistrées automatiquement, avec un état de sauvegarde compréhensible et une possibilité de récupération/annulation.
3. **Contenu et structure sont deux responsabilités distinctes.** Modifier les valeurs d'un contact ne modifie jamais son modèle ; modifier le modèle ne doit jamais écraser les valeurs des contacts.
4. **La structure est manipulable simplement.** Toute insertion et tout déplacement sont accessibles par des commandes explicites et contextuelles. Le glisser-déposer est retiré ; l'utilisateur sélectionne l'élément puis sa destination.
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
- [ ] Insérer un élément exactement à l'endroit choisi : un bouton d'ajout contextuel apparaît entre les éléments et après le dernier élément, sans obliger à remonter en haut de la fiche.
- [ ] Ouvrir depuis ce point d'insertion un panneau inférieur tactile présentant les types de champs et les actions de création de bloc ; éviter les chaînes de menus et dialogues techniques.
- [ ] Ajouter un champ dans le bloc choisi ou comme champ indépendant, selon le contexte explicite de l'utilisateur.
- [ ] Ajouter un bloc à la position choisie, y compris après un bloc existant, et non systématiquement en fin de page.
- [ ] Déplacer un bloc ou un champ par une action « Déplacer » accessible depuis son menu contextuel ; choisir la page et la position cible avec des commandes tactiles explicites.
- [ ] Permettre de déplacer un bloc ou un champ indépendant entre pages sans modifier ses identifiants ni les valeurs du contact ; les champs appartenant à un bloc restent dans leur bloc.
- [ ] Supprimer complètement le glisser-déposer de l'éditeur de structure et de l'éditeur de modèles ; le déplacement par sélection de destination est l'unique interaction de déplacement proposée.
- [ ] Placer un bouton + d'ajout de page directement à côté des onglets de pages.
- [ ] Supprimer la palette horizontale permanente située au-dessus du formulaire : les outils d'ajout apparaissent à l'endroit où l'utilisateur souhaite agir.
- [ ] Corriger le contraste de la page sélectionnée : l'onglet actif doit être immédiatement reconnaissable dans toutes les surfaces et variantes d'apparence prises en charge.
- [ ] Clarifier visuellement la différence entre un bloc (groupe de champs) et un champ indépendant.
- [ ] Réduire les actions visibles en permanence ; afficher modifier, supprimer, enregistrer comme modèle et autres actions dans le contexte de l'élément.
- [ ] Permettre de modifier un champ directement depuis son crayon (nom, type, options et propriétés pertinentes), sans mode global ambigu.
- [ ] Simplifier le parcours de création et de modification des templates ; éviter de demander des décisions techniques inutiles.
- [ ] Fournir un aperçu fidèle du rendu réel du template, pas uniquement une liste abstraite de définitions.
- [ ] Autoriser les champs et blocs sans libellé ; leur identité repose sur un ID stable. Les libellés vides ou dupliqués ne doivent jamais bloquer création, déplacement, sauvegarde, rechargement, duplication ou application de template.
- [ ] Préserver les valeurs des contacts lors de toute évolution de structure, avec règles explicites pour les changements de type et suppressions.

**Acceptation :** un utilisateur peut créer une fiche complète, ajouter pages/blocs/champs à la position voulue, déplacer les éléments par commandes tactiles explicites, prévisualiser le résultat, enregistrer un template et appliquer le template sans perdre les valeurs existantes. Le glisser-déposer est absent ; le déplacement par sélection de destination est le seul parcours de déplacement. Chaque action a un résultat visuel évident.

### Lot 5 — Cohérence visuelle et réduction de la charge cognitive

- [ ] Réduire les actions simultanément visibles et les libellés techniques.
- [ ] Employer des libellés orientés utilisateur et cohérents d'un écran à l'autre.
- [ ] Uniformiser les états actif/inactif, sélectionné, verrouillé, lecture seule, erreur et sauvegarde.
- [ ] Éviter les champs qui ressemblent à des zones éditables lorsqu'ils sont en consultation.
- [ ] Rendre les zones tactiles confortables et les gestes découvrables ; ne pas dépendre d'un geste caché pour une action essentielle.
- [ ] Ajouter des confirmations uniquement là où elles protègent réellement contre une perte ou une action irréversible.
- [ ] Remplacer les thèmes de couleurs sélectionnables par une identité visuelle unique, cohérente et documentée ; vérifier ses variantes d'apparence et de contraste.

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
- [ ] Tester sur Android réel ou émulateur le déplacement par sélection de destination des pages/blocs/champs, l'édition, la navigation pendant une sauvegarde et la reprise après erreur.
- [ ] Vérifier l'identité visuelle unique, ses variantes d'apparence prises en charge, les contrastes et les différentes tailles d'écran.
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


## Décision complémentaire validée — refonte de l'éditeur tactile (19 décembre 2026)

Le propriétaire confirme le retrait complet du drag-and-drop. Cette décision remplace les recommandations historiques de réordonnancement gestuel ; celles-ci sont conservées dans l'historique Git mais ne constituent plus une cible produit.

### Objectifs complémentaires obligatoires

- [ ] Retirer la palette d'ajout permanente située avant le contenu de la fiche.
- [ ] Fournir un point d'insertion contextuel après chaque bloc et après le dernier élément visible.
- [ ] Ouvrir un panneau inférieur depuis ce point d'insertion, avec les types de champs et la création de bloc.
- [ ] Conserver le contexte d'insertion : ajouter un champ dans le bloc choisi, créer un champ indépendant ou insérer un bloc à cet emplacement.
- [ ] Utiliser exclusivement le parcours « Déplacer » : sélection de l'élément, destination compatible, position d'insertion et validation.
- [ ] Réutiliser les mêmes principes et comportements dans l'éditeur de modèles.
- [ ] Supprimer ou désactiver les anciens gestes obligatoires et les contrôles redondants lorsque le nouveau parcours les remplace.
- [ ] Vérifier sur Android tactile l'ajout au milieu et en fin de fiche, l'ajout de champ dans un bloc, le déplacement intra-page et inter-pages, puis la conservation des données après fermeture/réouverture.

**Priorité : P0.** Cette refonte est prioritaire sur les finitions visuelles. Les opérations de structure doivent rester compatibles avec les transactions SQLite, les IDs existants, les valeurs dynamiques, les sauvegardes et les templates privés par contact.


## Recommandations officielles transversales — validées le 25 décembre 2026

Ces recommandations complètent les lots précédents. Elles s'appliquent à l'ensemble des écrans et parcours, sans dénaturer le positionnement d'UltimateManager comme espace de travail professionnel personnalisable.

### Interaction et réorganisation

- [ ] Ne pas implémenter de réordonnancement par glisser-déposer. Utiliser une commande explicite « Déplacer » avec sélection de destination et d'emplacement, aperçu clair et validation atomique.
- [ ] Faire de « Déplacer vers… » le parcours unique de réorganisation, avec choix de page/conteneur et position. Le parcours doit être utilisable au tactile, au clavier et avec TalkBack.
- [ ] Le dépôt est une opération atomique ; la structure et les valeurs restent intactes en cas d'échec.
- [ ] Valider les interactions natives sur appareils Android réels ; ne pas conclure sur la seule compilation.

### Éditeur et templates

- [ ] L'ajout passe par trois catégories explicites : Bloc, Champ autonome, Liste. Agenda est un type de Liste, jamais un champ non éditable.
- [ ] Les propriétés sont contextuelles à l'élément sélectionné ; l'aperçu reflète le rendu réel.
- [ ] L'historique Annuler/Rétablir couvre toutes les mutations structurelles importantes.
- [ ] Avant application d'un template, présenter un aperçu des changements structurels et des règles de conservation des valeurs. Ne jamais apparier des champs uniquement sur leur libellé.

### Adaptation multi-écrans

- [ ] Adapter la présentation aux classes de largeur disponibles : navigation compacte sur téléphone, vues plus denses et éventuellement liste/détail côte à côte sur grand écran.
- [ ] Garder une seule logique métier multiplateforme et adapter uniquement la présentation et les interactions propres à la plateforme.
- [ ] Vérifier redimensionnement Windows, orientations, densités et tailles de texte.

### Formulaires, feedback et accessibilité

- [ ] Adapter le clavier et la validation au type de champ ; éviter les validations prématurées et conserver les brouillons lors des navigations vers cartes ou sélecteurs.
- [ ] Afficher des états de chargement, sauvegarde, succès et erreur exacts. Aucun faux succès si la persistance n'est pas confirmée.
- [ ] Fournir descriptions sémantiques, navigation clavier/focus, compatibilité TalkBack, contrastes et zones tactiles confortables.
- [ ] Les gestes cachés ne doivent jamais être le seul moyen d'accéder à une action essentielle.

### Performance et qualité

- [ ] Utiliser CollectionView pour les collections longues qui nécessitent virtualisation ; réserver BindableLayout aux petites collections adaptées.
- [ ] Activer les bindings compilés là où ils sont compatibles.
- [ ] Mesurer démarrage, ouverture de fiche, recherche, autosave et mémoire sur appareil réel avant de déclarer un gain.
- [ ] Préserver le fonctionnement local-first hors ligne pour les opérations essentielles.

### Évolutions produit proposées, non bloquantes pour la première livraison

- [ ] Détection et rapprochement assisté des contacts en doublon.
- [ ] Timeline d'activité du contact, sans dupliquer les données sources des rendez-vous et autres modules.
- [ ] Actions en masse avec aperçu, confirmation et tests d'isolation Workspace.
- [ ] Recherche globale indexée dans les données locales.
- [ ] Accueil personnalisable et bibliothèque de templates enrichie.

**Règle de priorité :** ces évolutions ne doivent pas retarder la stabilisation, les tests et la livraison de la version Android initiale. Elles sont planifiées après fiabilité de l'éditeur, autosave, persistance, agenda et communication.


---

# Recommandations officielles UX et ingénierie — UltimateManager

**Statut :** recommandations validées par le propriétaire produit le 25 décembre 2026.  
**Portée :** critères transversaux pour l'évolution de l'application ; ne remplacent pas les règles métier existantes.  
**Règle :** ne pas copier une interface de plateforme. Appliquer les principes officiels à l'identité et aux usages d'UltimateManager.

## Positionnement à préserver

UltimateManager est un espace de travail professionnel local-first permettant de gérer des contacts et de construire librement leurs fiches : pages, blocs, champs autonomes et listes. La personnalisation doit être puissante mais simple à comprendre. Les recommandations de navigation, de responsive et de design ne doivent pas transformer l'application en CRM standard ni introduire des modules hors périmètre.

## 1. Déplacement et réorganisation sans glisser-déposer

### Contrat d'interaction

- Le glisser-déposer est retiré des éditeurs de fiches et de modèles. Ne pas utiliser les API natives MAUI/Android/iOS de drag-and-drop pour déplacer des éléments.
- Le parcours unique est : sélectionner « Déplacer » sur la source → choisir une destination compatible → choisir une position → prévisualiser si nécessaire → confirmer.
- La sélection conserve l'identité stable de la source (Guid), son type et son parent. La destination est exprimée par des identifiants stables de page/conteneur et d'ancrage (avant/après un élément ou fin de collection), pas par le libellé ni un index UI conservé.
- Les règles de compatibilité sont centralisées dans Application : bloc au niveau page, champ autonome au niveau page, champ de bloc dans son bloc uniquement, page entre pages. Aucun déplacement inter-blocs implicite.
- Une seule session de déplacement est active. L'annulation avant confirmation n'effectue aucune mutation. La commande confirmée applique une seule mutation transactionnelle ; en cas d'échec, la structure et les valeurs précédentes sont conservées/restaurées.
- Les destinations incompatibles ne sont pas proposées comme choix. L'interface explique les destinations possibles avec des libellés compréhensibles.
- Le parcours est accessible au tactile, au clavier et avec TalkBack. Aucun geste caché n'est requis.

### Règles métier de déplacement

- Bloc : déplacement au niveau page, entre blocs.
- Champ autonome : déplacement au niveau page, entre éléments autonomes.
- Champ appartenant à un bloc : déplacement dans son bloc uniquement.
- Page : déplacement entre pages.
- Un bloc déplacé entraîne tout le bloc. Les champs appartenant à un bloc restent dans leur bloc ; aucun déplacement inter-blocs implicite.
- Les positions sont calculées à partir d'identifiants d'ancrage stables ; les index ne sont que des valeurs transitoires de présentation/persistance normalisée.

## 2. Éditeur de structure et templates

- Trois catégories d'ajout explicites : Bloc, Champ autonome, Liste.
- Agenda est un type de Liste, jamais un champ non éditable.
- Présenter les types après le choix de catégorie, plutôt qu'un menu plat et surchargé.
- Afficher les propriétés en contexte de l'élément sélectionné.
- Prévisualiser le rendu réel, pas seulement la définition abstraite.
- Annuler/rétablir toutes les mutations structurelles importantes.
- Avant propagation d'un template, montrer un aperçu des changements et expliquer la conservation des valeurs.
- Ne jamais faire correspondre deux champs uniquement sur leur libellé ; utiliser identité stable et règles de compatibilité typées.

## 3. Responsive et navigation

Android recommande les Window Size Classes et une adaptation basée sur la largeur réelle de la fenêtre. Fluent recommande une hiérarchie visuelle, une navigation claire et l'usage raisonné de l'espace.

Application :
- téléphone : navigation compacte et parcours séquentiels ;
- tablette : densité et disposition adaptées, éventuellement liste/détail ;
- Windows/grands écrans : navigation latérale si elle améliore le parcours, liste/détail et éditeur à deux zones lorsque l'espace le permet ;
- garder une logique métier commune, adapter la présentation et les interactions propres à la plateforme ;
- vérifier redimensionnement, orientation, DPI, taille de texte et clavier.

Ne pas imposer une navigation latérale ni une vue en deux panneaux sur tous les écrans.

## 4. Formulaires, feedback et accessibilité

- Adapter le clavier et la validation au type de champ.
- Valider au bon moment ; ne pas interrompre prématurément la saisie.
- Conserver les brouillons lors d'une navigation vers une carte, un document ou un sélecteur.
- Présenter des états de chargement, enregistrement, enregistré, échec et absence de données.
- Ne jamais afficher « enregistré » avant confirmation effective.
- Donner des descriptions sémantiques aux contrôles iconographiques, maintenir un ordre de focus logique, prendre en charge le clavier et TalkBack, assurer contraste et taille tactile.
- Aucun geste caché ne doit être le seul moyen d'accomplir une action essentielle.

## 5. Performance

Les choix de virtualisation et de rendu doivent être guidés par les principes ci-dessous et par des mesures reproductibles sur Android réel. L'état des mesures, les risques actifs et la prochaine priorité sont maintenus dans [STATUS.md](STATUS.md) ; les décisions d'architecture durables sont consignées dans [ARCHITECTURE.md](ARCHITECTURE.md).


- Utiliser `CollectionView` pour les collections longues qui nécessitent défilement/virtualisation.
- Réserver `BindableLayout` aux petites collections adaptées et non virtualisées.
- Concevoir les listes de destinations sans dépendance à des cibles de drag ; préserver des identifiants d'ancrage stables et des commandes métier testables.
- Utiliser les bindings compilés lorsque les types et templates le permettent.
- Mesurer sur appareils réels : démarrage, ouverture de fiche, recherche, autosave et mémoire.
- Ne déclarer un gain que sur la base de mesures comparables avant/après.

## 6. Local-first, données et sécurité

- Les opérations métier essentielles doivent fonctionner hors ligne.
- Les services distants ne doivent pas bloquer la consultation et la modification des données locales.
- Séparer données durables et cache.
- Les sauvegardes doivent inclure les données et fichiers nécessaires, être vérifiées et restaurables de façon transactionnelle et réversible.
- Les logs ne doivent pas exposer les données personnelles.
- Évaluer le chiffrement au repos des bases et archives avec une gestion de clés adaptée.

## 7. Pistes produit futures — non bloquantes

Après stabilisation de l'éditeur, des sauvegardes, de la persistance et des parcours métier :
- détection assistée des doublons ;
- timeline d'activité du contact ;
- actions en masse ;
- recherche globale locale indexée ;
- accueil personnalisable ;
- bibliothèque de templates enrichie.

Ces propositions ne sont pas des exigences pour la première livraison Android.

## 8. Références officielles

- Android — Window size classes : https://developer.android.com/develop/ui/compose/layouts/adaptive/window-size-classes
- Microsoft Fluent 2 — Design principles : https://fluent2.microsoft.design/design-principles
- Microsoft .NET MAUI — CollectionView : https://learn.microsoft.com/dotnet/maui/user-interface/controls/collectionview
- Microsoft .NET MAUI — Compiled bindings : https://learn.microsoft.com/dotnet/maui/fundamentals/data-binding/compiled-bindings
- Microsoft .NET MAUI — Accessibility : https://learn.microsoft.com/dotnet/maui/fundamentals/accessibility
- Microsoft .NET MAUI — Performance : https://learn.microsoft.com/dotnet/maui/deployment/performance
- Microsoft .NET MAUI — SQLite : https://learn.microsoft.com/dotnet/maui/data-cloud/database-sqlite

## 9. Gouvernance

Une recommandation n'est pas considérée comme implémentée parce qu'elle est documentée ou compilée. Chaque objectif doit être relié à un comportement, des critères d'acceptation et des preuves de test. Les interactions tactiles, responsive et accessibilité nécessitent une validation sur appareil/plateforme réelle.




---

## Exigences fonctionnelles confirmées par le propriétaire

Ces règles expriment le comportement attendu du produit. Elles ne signifient pas que chaque fonctionnalité est déjà implémentée ; consulter STATUS.md pour l'état réel.

### Contacts et relations métier
- Les contacts peuvent être regroupés dans des Groupes ; les Groupes sont rattachés à des Activités. Le modèle doit rester extensible et ne pas réduire un Groupe à un simple filtre.
- Chaque contact peut porter plusieurs tags, plusieurs numéros de téléphone et plusieurs adresses.
- Une adresse est un objet structuré avec coordonnées latitude/longitude et accès cartographique ; ne pas créer un champ GPS autonome visible comme substitut à l'adresse.
- Les champs téléphone et e-mail proposent des actions contextuelles : appeler le numéro et ouvrir l'application de messagerie.
- Intégration WhatsApp personnelle MVP : si un numéro est présent, proposer l'ouverture du contact ou l'appel WhatsApp. Aucun message ne doit être prérempli.

### Templates, fiches et listes
- Les templates sont facultatifs : l'utilisateur peut créer une fiche sans imposer un modèle.
- L'utilisateur peut sauvegarder un template explicitement et choisir de l'appliquer à tous les contacts ou à une sélection. Une propagation doit afficher son périmètre et préserver les valeurs selon les identités canoniques.
- Le constructeur propose explicitement Bloc, Champ ou Liste. Un objet Agenda est un type de Liste sélectionné par l'utilisateur ; il n'est pas injecté automatiquement dans les pages.
- La présentation de la liste Agenda reste une présentation métier stable ; le modèle de fiche associé est personnalisable séparément.
- Les objets Liste doivent être génériques et réutilisables par plusieurs sources métier, pas codés uniquement pour l'Agenda.

### Modes d'édition
- Consultation : contenu lisible, actions contextuelles pertinentes.
- Modification du contenu : seules les valeurs des champs déverrouillés changent ; les définitions, l'ordre et les blocs ne changent pas.
- Modification de structure : création, suppression, déplacement et configuration des pages, blocs, champs et listes.
- Le cadenas de bloc reste discret : fermé coloré, ouvert neutre, sans popup décorative. Un bloc déverrouillé expose les mêmes actions d'ajout et les mêmes objets que l'éditeur de structure, sans contourner le brouillon structurel.
- Pendant une session « Déplacer », les champs ne sont pas éditables ; une seule session est active et seules les destinations compatibles sont proposées.
- Un bloc déplacé entraîne tout le bloc. Un champ appartenant à un bloc reste dans ce bloc ; les champs autonomes restent au niveau de la page. Aucun déplacement inter-blocs implicite.
- L'heure des rendez-vous est toujours présentée et saisie en format 24 heures.

### Principes visuels
- Préférer des icônes petites et discrètes aux gros boutons textuels lorsque l'action est secondaire.
- Éviter la saturation de commandes ; présenter les actions selon le contexte et l'élément sélectionné.
- Consultation et édition conservent la même hiérarchie visuelle. Ne pas simuler un champ de saisie avec un contrôle désactivé ou en lecture seule.
- Toute action importante doit avoir un état de chargement, succès, erreur et annulation compréhensible.


## Décision produit — identité visuelle multicolore, joyeuse et accessible

**Statut : direction produit validée ; palette et affectations proposées à prototyper avant gel ; implémentation à réaliser.**

- UltimateManager possède une seule identité graphique de marque, accueillante, facile à comprendre, joyeuse et ludique avec une finition professionnelle. L'utilisateur ne choisit pas entre plusieurs thèmes/palettes de marque.
- La direction privilégie des couleurs vives et expressives, presque enfantines dans leur énergie, associées à des fonds doux et des surfaces neutres. Le résultat doit être chaleureux et vivant sans devenir criard, confus ou infantilisant.
- Chaque grande fonctionnalité métier possède une couleur d'identification stable, réutilisée dans la navigation, les icônes, les repères et les accents de ses écrans. Première proposition à prototyper : Contacts bleu vif, Groupes violet, Activités corail/orange, Agenda turquoise/menthe, Documents ambre, Statistiques rose. Les modules non encore livrés ne doivent pas être présentés comme disponibles.
- Les fonctionnalités utilisent des variantes coordonnées de leur couleur (accent vif, fond teinté doux, variante lisible) ; les écrans restent majoritairement neutres afin de préserver la lisibilité et d'éviter de colorer chaque surface.
- Les tags disposent d'un système indépendant : palette initiale de 10 couleurs distinctes, réutilisables et attribuables par l'utilisateur. Le nombre de tags n'est pas limité par le nombre de couleurs ; plusieurs tags peuvent partager une couleur. Un tag conserve la même couleur partout dans l'application.
- Les couleurs des fonctionnalités et des tags ne remplacent jamais les couleurs sémantiques système. Succès, erreur, avertissement, information et neutralité ont des tokens dédiés et une signification stable dans tous les modules.
- Définir un système de design centralisé avec tokens sémantiques pour couleurs de fonctionnalités, couleurs de tags, états, surfaces, textes, bordures, espacements, rayons, typographie et élévation. Aucun code couleur arbitraire ne doit être dispersé dans les pages.
- Distinguer identité de marque et apparence système : aucune galerie de thèmes de marque. Une adaptation claire/sombre ou le suivi du système peut être conservé, mais doit décliner la même identité multicolore avec des contrastes adaptés.
- Respecter WCAG 2.2 AA pour les contrastes applicables ; ne jamais transmettre une information uniquement par la couleur ; vérifier focus, sélection, erreur, succès, désactivation et lisibilité des tags.
- Valider la palette et les associations sur les écrans réels (répertoire, fiche, éditeur, agenda, navigation) avant de figer les hexadécimaux et de généraliser.

## UX de référence — actions contextuelles et couleurs globales

L'utilisateur accède aux actions de structure directement depuis la consultation au moyen d'un menu discret « … » sur chaque élément compatible. Il n'existe pas de mode global distinct d'édition de structure. La modification des valeurs reste séparée et suit le contrat explicite brouillon / Enregistrer / Annuler.

Les menus contextuels proposent les actions adaptées à l'élément. Le déplacement propose les emplacements compatibles dans la page courante et dans les autres pages, avec insertion avant/après un élément ou à la fin. Les champs appartenant à un bloc restent soumis aux règles de compatibilité de leur type.

Cette expérience est identique dans Contacts et Agenda. Les données historiques des rendez-vous sont conservées ; les éléments système obligatoires restent protégés.

La palette de modules est globale : Contact bleu, Group violet, Activity corail, Agenda turquoise, Documents ocre, Statistics rose. Elle s'applique à la navigation, aux icônes, accents, états sélectionnés et surfaces de chaque module, y compris toutes les pages Agenda. Les couleurs de feedback et les dix couleurs de tags restent indépendantes.

## Menu principal unique pour la structure

Tous les actes de structure sont regroupés dans les menus contextuels disponibles en consultation. Le menu principal de la page permet d'ajouter page/bloc/champ autonome et de gérer la page. Le menu d'un bloc permet notamment d'ajouter un champ dans ce bloc, de déplacer/copier/enregistrer comme modèle/supprimer. Le menu d'un champ ou objet permet notamment déplacer/copier/supprimer selon ses protections. Les commandes d'ajout et de suppression ne sont pas cachées derrière un mode global d'édition. Les valeurs des champs restent modifiables selon leur propre mécanisme de verrouillage et d'enregistrement.
