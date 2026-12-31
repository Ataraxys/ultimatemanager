# Copilot Instructions — UltimateManager

> **Instruction permanente :** appliquer ces règles à chaque demande et avant toute modification du dépôt. Elles complètent `AGENTS.md` et les instructions spécialisées de `.github/instructions/`. En cas de doute, lire les fichiers concernés avant d'agir. Ne jamais supposer qu'une règle est facultative parce que la demande paraît limitée.

## 1. Lecture obligatoire avant toute modification

Lire intégralement :
- `AGENTS.md`
- `.github/copilot-instructions.md` (ce fichier)
- Les instructions applicables dans `.github/instructions/` :
  - `domain.instructions.md` pour Domain/Application ;
  - `maui-ui.instructions.md` pour XAML, Views, ViewModels et composition MAUI ;
  - `persistence.instructions.md` pour SQLite, persistance et sauvegardes ;
  - `testing.instructions.md` pour les tests.
- `docs/01-architecture/DECISIONS.md` et les documents d'architecture concernés.

Examiner le code existant, ses appels et ses tests avant de modifier un contrat, une abstraction ou un comportement. En cas de contradiction entre documents, préserver les données et le comportement existants puis signaler le conflit explicitement.

## 1 bis. Historique des retours et priorité des consignes
À chaque correction, retour négatif ou clarification de l'utilisateur, examiner les commentaires les plus récents sur le même sujet. La dernière consigne explicite prime sur les anciennes consignes contradictoires ; les anciennes règles compatibles restent valides. Mettre à jour dans le même lot les instructions canoniques et celles des agents spécialisés/QA lorsqu'un retour exprime une règle durable. Ne pas laisser les corrections uniquement dans le chat et ne pas recopier des règles contradictoires dans plusieurs fichiers.

## 2. Architecture et règles de développement non négociables

- Respecter la Clean Architecture modulaire et les frontières réellement présentes : Domain indépendant des frameworks et de l'infrastructure ; Application porte les cas d'utilisation et abstractions ; Infrastructure implémente la persistance et les intégrations ; MAUI compose les dépendances et présente l'interface.
- Respecter MVVM et l'injection par constructeur. Le code-behind reste limité à la présentation et à la navigation.
- Aucun accès SQLite depuis les Views ou ViewModels. Aucun service locator via `App.Services`.
- Ne pas ajouter de couche, interface, pattern, dépendance ou abstraction sans responsabilité indépendante et bénéfice concret démontrés.
- Ne pas déplacer en bloc les modèles historiques MAUI/SQLite vers Domain ou Application. Vérifier leurs usages et séparer les responsabilités progressivement.
- Préserver les données existantes, l'isolation par Workspace, les contrats et la compatibilité. Toute évolution de schéma doit être migratoire, conservatrice et testée.
- Ne jamais masquer une erreur, supprimer un test ou assouplir une validation pour obtenir une compilation verte.
- Garder les changements ciblés sur le besoin ; pas de refactoring opportuniste.

## 3. Règles produit — fiches, contenu, structure et templates

- Une fiche contact est dynamique et son affichage est strictement dérivé du template privé référencé par son RecordId/TemplateId. Ne pas injecter de blocs ou champs statiques de présentation dans les données dynamiques. La suppression d'un bloc doit être visible immédiatement et après réouverture.
- Chaque contact possède sa propre structure privée. Aucun template par défaut global ne doit être appliqué automatiquement. Le template initial est minimal, avec adresse ; prénom et nom sont affichés en haut du contact, pas comme champs du template initial.
- Un template créé depuis une fiche n'est ajouté au catalogue et réutilisable pour d'autres contacts qu'après action explicite « Sauvegarder comme modèle ». Le menu Templates gère le choix du template par défaut pour la création ; la création peut aussi permettre de choisir un autre template et d'en voir un aperçu.
- La fiche utilise le même rendu en consultation et en édition des valeurs.
- Le bouton « Modifier » sert à modifier les valeurs/contenus uniquement. Il ne doit jamais changer la structure, le style, les dimensions, l'ordre, les blocs ou les champs.
- Les modifications de valeurs sont sauvegardées automatiquement dans SQLite après une courte temporisation et à la sortie de l'écran. Ne pas imposer un clic « Enregistrer » répétitif. Afficher un indicateur discret de sauvegarde et rendre les erreurs de persistance visibles. Préserver les mécanismes temporaires/Annuler existants lorsqu'ils sont explicitement nécessaires au parcours, sans contredire l'autosauvegarde des valeurs.
- Le bouton crayon « ✎ » est distinct : il ouvre l'édition de structure (pages, blocs, champs, ordre et templates). Modifier la structure ne doit jamais écraser les valeurs des contacts.
- Tous les blocs doivent pouvoir être édités, pas uniquement le premier.
- La sauvegarde d'une structure comme modèle est explicite ; ne pas demander de définir un modèle par défaut depuis la fiche.
- Les templates et les fiches sont indépendants. Les modifications d'une fiche ne doivent pas altérer le template d'origine.

## 4. Règles impératives des blocs et champs — UX

- Les blocs réels restent de vrais blocs. Ne jamais les transformer en une collection artificielle de champs indépendants.
- Les champs autonomes sont des éléments de premier niveau, individuellement identifiables, affichés aux côtés des blocs. Ne pas les regrouper dans un faux bloc « Champs indépendants ».
- **Chaque bloc possède son propre verrou.** Pas de verrou global qui remplace les verrous individuels.
- Déverrouiller un bloc autorise la modification de ses valeurs et l'ajout de champs dans ce bloc. Verrouiller ce bloc empêche ces opérations.
- Plusieurs blocs peuvent être déverrouillés indépendamment.
- Un champ autonome conserve son propre état de verrouillage et reste distinct des champs appartenant à un bloc.
- L'ajout d'un champ dans un bloc exige que ce bloc soit déverrouillé. L'ajout d'un champ autonome est une action distincte au niveau de la page.
- Le crayon d'édition de structure reste distinct des verrous de contenu.
- Les commandes de verrouillage doivent être discrètes et épurées : petite icône monochrome intégrée à l'en-tête, sans gros cadenas, gros bouton ni libellé encombrant. Garder une zone tactile confortable sur mobile et un état compréhensible.
- Ne pas ajouter de boutons redondants « Modifier », de commandes globales inutiles ou surcharger l'écran d'accueil.

## 5. Règles impératives de réorganisation et d'interactions modernes

Le résultat attendu est une interaction de réorganisation moderne de type **lift → hover → place**, pas une interface construite autour de grandes bandes de dépôt visibles en permanence. Les zones de détection peuvent être invisibles ; le feedback visuel doit montrer le résultat anticipé de façon naturelle.

- Au début du geste, la carte entière se soulève visuellement (élévation/ombre, légère réduction ou inclinaison sobre si pertinente) et devient un aperçu flottant/ghost qui suit le doigt ou le pointeur. Ne déplacer pas uniquement la poignée.
- Pendant le déplacement, la liste réagit en temps réel : les éléments voisins s'écartent et un espace/placeholder animé indique la position d'insertion prévue. Préférer un gap/placeholder dynamique ou un indicateur fin animé à de larges rectangles/bandes de dépôt.
- La position anticipée doit être compréhensible avant le relâchement. Le calcul de cible doit utiliser les intervalles avant/après les éléments, avec des hit targets tactiles suffisamment larges mais visuellement discrètes.
- N'animer que les changements utiles ; mouvements courts, cohérents, sans saccades. Respecter les préférences de réduction des animations lorsqu'elles sont disponibles.
- Un seul emplacement valide est actif à la fois. Une cible invalide ne doit jamais être présentée comme valide.
- À la fin du geste, animer la carte vers sa position finale. En cas d'annulation ou de dépôt invalide, la ramener à sa position initiale sans mutation.
- L'auto-scroll doit être progressif, déclenché par proximité des bords, borné et ne pas faire sauter les cibles.
- Le dépôt accepté constitue une seule opération structurelle atomique. La persistance doit être confirmée avant le feedback de succès ; en cas d'échec, conserver/restaurer l'ordre précédent et signaler clairement l'erreur.
- Utiliser les API natives MAUI/Android lorsqu'elles donnent un comportement fiable ; évaluer aussi une implémentation de réordonnancement visuel pilotée par la liste si elle offre une meilleure fluidité et un meilleur contrôle. Ne pas s'enfermer dans les DropGestureRecognizer et les bandes de dépôt actuelles par simple continuité technique.
- Le drag-and-drop ne doit pas être le seul moyen : fournir une action accessible « Déplacer vers… » avec choix de page et position. Cette alternative doit respecter exactement les mêmes règles métier.
- Tester sur appareil tactile réel. Un build réussi ne valide pas l'interaction.

### Règles produit actuelles des destinations

- Bloc : déplacement au niveau page, entre blocs.
- Champ autonome : déplacement au niveau page, entre éléments autonomes.
- Champ appartenant à un bloc : déplacement dans son bloc uniquement.
- Aucun dépôt sur le corps d'une carte.
- Aucun déplacement inter-blocs sans nouvelle décision explicite.
- Pendant la réorganisation, les contrôles d'édition ne doivent pas intercepter le geste.

### Garde-fou de conception

Ne pas présumer que des zones d'insertion visibles sont la meilleure solution. Les zones de hit-testing peuvent rester invisibles ; le feedback doit être assuré par l'élévation de la carte, le placeholder, l'espacement animé des voisins et l'aperçu du résultat. Garder une solution de repli plus explicite uniquement si les tests d'utilisabilité montrent que le modèle spatial est ambigu.

### Identité et libellés des champs/blocs dynamiques
- L'identité et le référencement d'un champ ou d'un bloc reposent exclusivement sur son ID stable (Guid). Ne jamais utiliser son libellé/nom comme clé, identifiant, relation, critère d'unicité ou condition d'existence.
- Le libellé d'un champ et le nom d'un bloc sont des métadonnées de présentation facultatives. Une chaîne vide ou composée d'espaces est valide et doit être conservée comme telle ; des libellés identiques sont autorisés.
- La création, le déplacement, la sauvegarde, le rechargement, la duplication, l'application d'un template et la restauration doivent fonctionner même si le libellé est vide. Ne jamais substituer silencieusement un nom générique au libellé vide.
- Distinguer strictement Annuler (valeur null) de Confirmer avec texte vide : seul Annuler interrompt la création.
- View déverrouillé et Edit doivent proposer les mêmes types, objets et comportements d'ajout. Aucun prompt de nom obligatoire et aucun contrôle de validation ne doit bloquer une création sur libellé vide.
- Les valeurs des contacts sont référencées par FieldId ; la structure par BlockId/FieldId. Ne jamais faire dépendre la persistance ou l'affectation de valeurs du texte du libellé.
- Ajouter des tests couvrant IDs distincts avec libellés vides/dupliqués, conservation après round-trip, déplacement, autosauvegarde, duplication et application de template.
- Pour les transferts inter-templates, `SourceFieldDefinitionId` est l'identité canonique ; `FieldDefinitionId` reste l'ID local. Préserver la provenance lors de chaque clone/publication/propagation.
- Un template privé publié conserve sa provenance ; un champ local sans provenance reçoit son propre ID comme identité initiale.
- Refuser sans perte toute propagation d'un clone legacy sans provenance, la suppression d'un champ renseigné ou un changement de type sans conversion explicite. Aucun fallback par libellé/type/ordre/position.

### Règles actuelles de l'éditeur
- L'éditeur présente trois choix explicites et distincts : **Bloc**, **Champ**, **Liste**. Agenda est exclusivement un type de Liste, jamais un champ ou un bloc spécial. Il est disponible dans le menu Liste ; le template de démarrage validé peut inclure une instance de cette liste, mais aucune liste Agenda ne doit être injectée dans une page ou un template utilisateur existant en dehors de ce modèle.
- Le rendu de la liste Agenda doit rester cohérent et stable quel que soit le contact ; ses données restent propres au contact.
- L'ajout de contenu depuis un bloc déverrouillé doit réutiliser le même menu, les mêmes types et les mêmes objets métier que l'éditeur de structure. Aucun système parallèle d'objets ou de types.
- Le menu de personnalisation doit être évident, court et contextuel. Les options avancées apparaissent selon l'élément sélectionné ; pas de panneau confus exposant toute la configuration d'un coup.

## 6. Persistance, formulaires dynamiques et cartes

- Pour les fiches dynamiques, préserver la persistance SQLite relationnelle : entités/lignes distinctes pour clients, blocs, champs et templates ; valeurs personnelles en `ValueJson`, configuration en `ConfigJson` ; pas de fiche entière dans un JSON unique ni de colonne par champ personnalisé.
- Utiliser des types C# fortement typés et extensibles, transactions pour les opérations multi-écritures et Value Objects pour les valeurs complexes/textuelles, sur le modèle de `AddressValue`.
- Les modifications d'une fiche restent isolées du template d'origine et compatibles avec les données existantes.
- Pour la Mission 1, garder une conception minimale : `SQLiteDatabaseCoordinator` centralise connexion, initialisation, verrouillage, transactions et sauvegarde pré-migration ; `SchemaMigrationRunner` gère les migrations ; `RestoreCoordinator` orchestre restauration, staging et journal. Ne pas multiplier les abstractions sans responsabilité indépendante.
- OpenStreetMap est le fournisseur cartographique initial préféré, derrière une abstraction remplaçable (`IMapProvider`). L'utilisateur peut toucher un point pour préremplir latitude/longitude.
- La sélection d'un point dans la carte doit mettre à jour le brouillon sans fermer le mode Modifier ni déclencher une navigation/sauvegarde qui ferait perdre l'édition. Ne pas confondre les préférences initiales OpenStreetMap avec le code actuellement présent : vérifier l'état réel avant toute intervention.

## 7. Workflow Git impératif

- Travailler directement sur la branche actuellement ouverte dans le dépôt Visual Studio : c'est la branche de travail de référence.
- Ne pas demander à l'utilisateur de préciser la branche si l'environnement Visual Studio/Git permet de lire la branche actuellement checkoutée.
- Ne jamais changer de branche, créer de branche ou basculer vers une autre branche de sa propre initiative.
- Ne jamais inscrire un nom de branche de travail en dur dans les instructions, prompts, scripts ou rapports permanents.
- Avant toute modification, vérifier la branche actuellement checkoutée, le statut Git et le SHA courant. Préserver les changements non commités de l'utilisateur.
- Si l'agent n'a pas accès au checkout local, il peut poursuivre directement via GitHub lorsque la branche de travail a déjà été explicitement établie dans la conversation et que l'utilisateur demande de continuer dessus. Cette branche est alors la cible autorisée ; vérifier son HEAD et le SHA du fichier avant chaque série d'écritures. Ne jamais supposer qu'une autre branche est la bonne, ni créer de branche de remplacement. Si aucune branche de travail n'est établie ou autorisée, demander une clarification.
- Ne jamais modifier une autre branche, ni fusionner vers une branche d'intégration ou de publication, sans accord explicite de l'utilisateur.
- Ne jamais supprimer de branche ni réécrire l'historique sans accord explicite.
- Toute écriture distante doit cibler exclusivement la branche de travail explicitement établie et autorisée. Vérifier le HEAD avant la série d'écritures et le SHA de chaque fichier juste avant sa mise à jour. Si la cible n'est pas établie ou si le HEAD a changé de façon inattendue, suspendre les écritures et réexaminer l'état du dépôt.

## 8. Vérifications et honnêteté des résultats

Après un lot significatif, exécuter les vérifications pertinentes dans l'environnement disponible :
1. Build de la cible concernée, notamment Android Release pour les changements MAUI.
2. Harness SQLite/dynamic forms si la persistance, les templates ou les fiches dynamiques sont concernés.
3. Tests ciblés de non-régression.
4. Essai sur émulateur/appareil Android pour les interactions tactiles lorsque possible.

Distinguer explicitement les tests réussis, échoués, non exécutés et bloqués. Une compilation ou un harness ne prouve pas à lui seul que le parcours réel fonctionne. Ne jamais prétendre qu'un test manuel, une installation ou un essai sur appareil a été effectué s'il ne l'a pas été.

## 9. Rapport final obligatoire

À la fin de chaque intervention, fournir en français un rapport directement copiable contenant :
- **Statut** : terminé, partiel ou bloqué.
- **Périmètre** : objectif et comportements traités.
- **Fichiers modifiés** : liste et rôle.
- **Décisions** : choix techniques importants et raisons.
- **Tests / résultats** : commandes réellement exécutées et résultats exacts.
- **Risques / points bloquants** : limites restantes et vérifications manuelles nécessaires.
- **Prochaines étapes** : actions utiles uniquement.

Ne pas inventer de pourcentage d'avancement. Si un pourcentage est demandé, le rattacher à des critères de livraison explicites.

## 10. Priorités produit

Privilégier la fiabilité, la simplicité d'utilisation, la préservation des données et les fonctionnalités réellement livrables. Une architecture suffisamment propre, testée et évolutive vaut mieux qu'un refactoring perpétuel visant une perfection théorique. Ne pas retarder indéfiniment les fonctionnalités par des nettoyages non essentiels.


## 12. Protocole permanent de travail approfondi

Appliquer obligatoirement `docs/02-roadmap/ENGINEERING_WORK_PROTOCOL.md` à chaque passe, comme défini dans `AGENTS.md`. Ne pas attendre que l'utilisateur demande une recherche, une revue UX, une comparaison de solutions ou un contrôle d'architecture.

- Rechercher les sources officielles et exemples de code pertinents avant les décisions techniques/UX non triviales ; citer ce qui a réellement été consulté.
- Vérifier le parcours utilisateur complet et anticiper les problèmes adjacents, sans élargir gratuitement le périmètre.
- Examiner les causes structurelles de performance et mesurer avant/après lorsque possible ; ne pas présenter une hypothèse comme un diagnostic confirmé.
- Comparer les options et recommander la meilleure au regard de la vision produit, de l'architecture, de l'accessibilité, des performances et de la maintenabilité.
- À chaque passe, rapporter séparément l'avancement du code, des tests automatisés et de la validation runtime pour chaque partie, sur la base de critères d'acceptation explicites.
- Continuer les lots cohérents jusqu'au prochain blocage réel ; ne pas attendre un nouveau « continue » si le travail peut avancer en sécurité.

## 11. Recommandations officielles de qualité UX et d'ingénierie

Appliquer les recommandations détaillées dans `docs/02-roadmap/OFFICIAL_UX_ENGINEERING_RECOMMENDATIONS.md`. Ce document complète les règles produit sans les remplacer.

- Concevoir des présentations adaptatives selon l'espace disponible (téléphone, tablette, fenêtre Windows), sans dupliquer la logique métier ni imposer une navigation latérale partout.
- Dans l'éditeur, afficher les options de manière contextuelle : choix explicite Bloc / Champ / Liste, propriétés de l'élément sélectionné, aperçu fidèle et retour arrière fiable. Ne pas exposer toutes les propriétés en permanence.
- Fournir des états explicites de chargement, sauvegarde, succès, erreur et absence de données. Ne jamais annoncer une sauvegarde réussie avant confirmation effective de la persistance.
- Prévoir des libellés sémantiques, un ordre de focus cohérent, des contrastes suffisants, des zones tactiles confortables et des alternatives accessibles aux gestes.
- Utiliser CollectionView pour les collections longues virtualisables et BindableLayout pour les collections petites/non défilantes ; ne pas remplacer les listes de l'éditeur sans vérifier la stabilité des cibles de drag-and-drop.
- Préférer les bindings compilés dans les vues compatibles et mesurer les performances sur appareil réel avant/après optimisation.
- Préserver le fonctionnement local-first et hors ligne. Les intégrations réseau ne doivent pas bloquer les opérations locales essentielles.
- Toute nouvelle fonction (recherche globale, détection de doublons, actions en masse, timeline, accueil personnalisable) est une proposition de roadmap, pas une autorisation de gonfler le périmètre de la livraison Android initiale.
- Toute amélioration doit être reliée à un problème utilisateur ou un critère mesurable ; ne pas copier un design Fluent/Android/Apple sans tenir compte de la vision UltimateManager.


## 8. Exigence de travail propre en une passe

Appliquer le protocole renforcé de livraison défini dans `AGENTS.md`. Pour toute demande d'implémentation non triviale :
1. Cartographier les appels et dépendances de bout en bout avant de toucher au code.
2. Identifier la cause racine et les implémentations concurrentes.
3. Définir les états, transitions et critères d'acceptation avant le XAML.
4. Implémenter le comportement partagé dans le composant/service commun, puis migrer tous les écrans concernés.
5. Vérifier les bindings XAML, notifications, ressources de thème, événements, navigation, persistance et annulation.
6. Supprimer les chemins legacy uniquement après recherche de références.
7. Revoir le diff complet et exécuter build/tests sur le SHA final exact.
8. Ne pas annoncer terminé si une étape essentielle est NOT RUN, BLOCKED ou en échec.

### Cohérence des éditions et sauvegardes
- Distinguer strictement édition de valeurs et édition de structure.
- La règle de sauvegarde des valeurs doit être cohérente partout et explicitement documentée par parcours. Ne jamais laisser un autosave et un bouton de sauvegarde écrire simultanément le même état.
- Un verrou de bloc doit utiliser le même contrat et les mêmes transitions sur contact et rendez-vous.
- Annuler restaure les données de la session sans fermer l'écran, sauf demande explicite contraire.
- Le bandeau d'actions n'est visible que dans les états qui le justifient et doit être masqué après succès/annulation ; les erreurs doivent rester visibles et réessayables.
- Le bouton Ajouter, les menus et les actions de structure doivent utiliser les mêmes objets métier et le même menu partagé dans View déverrouillé et Edit.


## Règles complémentaires — agenda et sessions d'édition

- Traiter le dirty tracking, la sauvegarde et l'annulation comme un seul contrat de cycle de vie, pas comme trois mécanismes indépendants.
- Identifier la source de vérité de chaque valeur dynamique ; ne jamais écraser une cellule modifiée par une propriété historique stale.
- Faire circuler BlockDefinitionId jusqu'aux projections UI qui déclenchent le verrouillage d'un groupe.
- Garder l'identité des blocs/champs/listes indépendante de leurs libellés et noms.
- Pour toute évolution agenda, garder Agenda comme type de Liste choisi dans l'éditeur ; ne pas injecter de champ agenda ni créer un parcours de personnalisation parallèle.
- Après un échec CI, récupérer le log du job concerné avant de diagnostiquer ou de poursuivre. Ne pas solliciter de validation manuelle tant que les contrôles automatisés disponibles ne sont pas tous verts.
- Documenter séparément les faits observés, risques déduits du code et comportements reproduits sur appareil.

