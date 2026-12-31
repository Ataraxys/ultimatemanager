# AGENTS.md — UltimateManager

Ce fichier est le point d'entrée commun pour les agents de développement travaillant sur ce dépôt. Il décrit les règles transversales du projet. Les consignes spécialisées restent dans `.github/` et doivent être consultées selon le périmètre.

## 1. Avant de modifier le code

1. Lire ce fichier en entier.
2. Lire `.github/copilot-instructions.md` : il contient les décisions produit et les contraintes propres à UltimateManager.
3. Lire les consignes applicables dans `.github/instructions/` :
   - `domain.instructions.md` pour Domain/Application ;
   - `maui-ui.instructions.md` pour XAML, Views, ViewModels et composition MAUI ;
   - `persistence.instructions.md` pour SQLite, services de persistance et sauvegardes ;
   - `testing.instructions.md` pour les tests.
4. Examiner le code existant et les usages avant de créer une abstraction ou de modifier un contrat.
5. Vérifier les décisions d'architecture dans `docs/01-architecture/DECISIONS.md` et les documents d'architecture concernés.

En cas de contradiction, préserver les données et le comportement existants, puis signaler explicitement le conflit au lieu de choisir silencieusement une règle.

## Identité canonique inter-template

- `FieldDefinitionRow.Id` identifie une définition locale ; `SourceFieldDefinitionId` identifie le champ métier canonique à travers les clones et générations de templates.
- Toute création/clonage/publication/propagation doit transporter cette provenance. Lorsqu'un template privé est publié, conserver la provenance existante ; si le champ n'en a pas, son propre ID devient l'identité initiale.
- Ne jamais faire de matching par libellé, type, ordre, position ou texte. Les clones historiques sans provenance doivent échouer en mode fermé, sans modification ni perte de valeur.
- Une propagation ne doit ni supprimer une valeur de champ retiré ni copier un JSON vers un type différent sans procédure explicite d'archivage/conversion.
- Les tests couvrent les champs en bloc et autonomes, les générations successives, les valeurs retirées, les changements de type et les données legacy sans provenance.

## Priorité des retours utilisateur et règles consolidées
Avant chaque intervention, relire les retours les plus récents concernant le même parcours ou composant. En cas de contradiction sur un même sujet, la dernière consigne explicite de l'utilisateur prime ; conserver les décisions antérieures compatibles. Ne jamais réactiver une ancienne solution simplement parce qu'elle figure déjà dans un fichier d'instructions : la corriger ou la marquer comme obsolète dans le même lot.

Toute correction ou remarque qui exprime une attente durable (fonctionnelle, UX, données, qualité ou méthode) doit être reportée dans les consignes canoniques et les agents spécialisés concernés, y compris QA. Ne pas laisser la règle uniquement dans l'historique de conversation. Distinguer une règle produit durable d'un incident ponctuel. ChatGPT, Copilot, Codex et les autres agents appliquent le même ensemble consolidé.

Règles produit récemment confirmées à préserver :
- L'identité et les relations des blocs et champs reposent exclusivement sur leurs IDs stables. Les libellés/noms sont des métadonnées de présentation indépendantes : ils peuvent être vides, composés d'espaces ou dupliqués. Ne jamais bloquer création, déplacement, sauvegarde, rechargement, duplication, restauration ou application de template à cause d'un libellé vide. Ne jamais utiliser un libellé comme clé ou identité.
- Dans l'éditeur de fiche, l'utilisateur choisit explicitement d'ajouter un **Bloc**, un **Champ** ou une **Liste**. Agenda est un type de **Liste** sélectionnable dans l'éditeur, pas un champ imposé ni un composant injecté automatiquement dans les pages.
- L'ajout depuis une fiche dont un bloc est déverrouillé doit réutiliser exactement le même menu, les mêmes objets métier et les mêmes types que l'éditeur de structure ; ne pas créer un deuxième système d'objets ou un parcours parallèle.
- Le menu de personnalisation doit rester simple, compréhensible et contextuel ; ne pas exposer toutes les propriétés simultanément ni multiplier les commandes.
- Pour un crash de drag-and-drop, instrumenter d'abord le cycle complet et récupérer les exceptions/stack traces ; diagnostiquer la cause avant de réécrire le mécanisme. Une CI verte est requise avant de demander une nouvelle session de test manuel.
- Pour les lenteurs de chargement des contacts, mesurer séparément l'accès SQLite, l'initialisation, le mapping, le filtrage/tri et le rendu UI ; ne pas accuser la recherche locale sans preuve.

## 2. Architecture et qualité

- Projet .NET MAUI, cible principale Android sur .NET 10 ; vérifier les frameworks réellement déclarés dans le projet avant toute commande.
- Respecter les responsabilités existantes : Domain indépendant des frameworks et de l'infrastructure ; Application porte les cas d'utilisation et abstractions ; Infrastructure implémente la persistance et les intégrations ; MAUI compose les dépendances et présente l'interface.
- Respecter MVVM, l'injection par constructeur et les abstractions existantes. Ne pas accéder à SQLite depuis les Views ou ViewModels et ne pas contourner l'injection via un service locator.
- Ne pas ajouter de couche, interface, pattern ou dépendance sans bénéfice concret et démontré.
- Préserver la compatibilité des données, l'isolation par Workspace et les comportements existants. Toute évolution de schéma doit être migratoire, conservatrice et testée.
- Garder les changements ciblés sur le besoin. Éviter les refactorings opportunistes sans lien avec le lot.
- Ne pas masquer une erreur, supprimer un test ou assouplir une validation simplement pour obtenir une compilation verte.

## 3. Protocole de recherche, UX et qualité de décision

Avant chaque intervention non triviale, appliquer obligatoirement `docs/02-roadmap/ENGINEERING_WORK_PROTOCOL.md`. Ce protocole est commun à Codex, Copilot et aux agents : il exige recherche de sources officielles et d'exemples de référence lorsque pertinente, revue UX du parcours complet, vérification de l'architecture et des décisions produit, analyse des causes structurelles de performance, validation par preuves et suivi chiffré par partie.

- Ne pas attendre que le propriétaire demande explicitement de consulter les bonnes pratiques, de vérifier l'UX, d'anticiper les régressions ou de comparer les options.
- Si une meilleure solution existe que celle suggérée dans la demande, la présenter et la recommander avec ses compromis avant de modifier une règle produit validée.
- Pour chaque passe, rapporter les pourcentages séparés du code, des tests automatisés et de la validation runtime ; les relier aux critères d'acceptation stables.
- Ne pas déclarer un gain de performance sans mesure comparable, ni un drag-and-drop fonctionnel sur la seule base d'un build vert.

## 3. Façon de travailler

- Traiter une demande comme un lot cohérent : analyser le périmètre, identifier les impacts, modifier tous les éléments nécessaires, puis vérifier l'ensemble.
- Préférer une correction complète et groupée à une succession de micro-changements.
- Ne pas s'arrêter à un audit ou à un plan lorsque l'implémentation est demandée et que les informations nécessaires sont disponibles.
- Ne pas élargir le périmètre sans raison. Si un blocage réel empêche de terminer, livrer les parties sûres et expliquer précisément ce qui reste bloqué.
- Pour les changements d'interface, conserver la navigation et les parcours existants sauf demande explicite contraire.
- Mettre à jour la documentation des décisions lorsque le changement modifie une règle ou un choix d'architecture durable.

## 4. Git et collaboration

- Travailler directement sur la branche actuellement ouverte dans Visual Studio : c'est la branche de travail de référence.
- Ne pas demander à l'utilisateur de préciser la branche si l'environnement Visual Studio/Git permet de lire la branche actuellement checkoutée.
- Ne jamais changer de branche, créer de branche ou basculer vers une autre branche de sa propre initiative.
- Ne jamais inscrire un nom de branche de travail en dur dans les instructions, prompts, scripts ou rapports permanents.
- Avant toute modification, vérifier la branche actuellement checkoutée, le statut Git et le SHA courant. Préserver les changements non commités de l'utilisateur.
- Si l'agent n'a pas accès à l'état Git local/à la branche ouverte dans Visual Studio, ne pas deviner la branche. En revanche, si la branche de travail a déjà été explicitement établie dans la conversation et que l'utilisateur demande de continuer dessus, cette branche constitue la cible autorisée pour les opérations GitHub distantes ; ne pas créer de branche de remplacement.
- Ne jamais modifier une autre branche, ni fusionner vers une branche d'intégration ou de publication, sans accord explicite de l'utilisateur.
- Lorsqu'une intervention est réalisée via GitHub faute d'accès au checkout local, cibler exclusivement la branche de travail explicitement établie, vérifier le SHA avant chaque série d'écritures et signaler clairement que les builds/tests locaux n'ont pas été exécutés. Ne pas présenter une modification distante comme testée.
- Ne jamais supprimer de branche ni réécrire l'historique sans accord explicite.
- Toute écriture distante doit cibler exclusivement la branche de travail explicitement établie et autorisée. Vérifier le HEAD avant la série d'écritures et le SHA de chaque fichier juste avant sa mise à jour. Si la cible n'est pas établie ou si le HEAD a changé de façon inattendue, suspendre les écritures et réexaminer l'état du dépôt.

## 5. Vérification et tests

Après un lot significatif, exécuter les vérifications pertinentes dans l'environnement disponible :

1. Build de la cible concernée, notamment Android Release lorsque le changement touche l'application MAUI.
2. Harness de régression SQLite/dynamic forms si la persistance, les templates ou les fiches dynamiques sont concernés.
3. Tests ciblés supplémentaires pour les nouveaux comportements et les régressions identifiées.
4. Examiner les résultats complets et corriger les erreurs introduites avant de conclure.

Commandes indicatives (à adapter aux frameworks et chemins réellement présents) :

```powershell
dotnet build .\UltimateManager.csproj -f net10.0-android -c Release
dotnet run --project .\Tests\SQLiteCoordinatorHarness\SQLiteCoordinatorHarness.csproj
```

Ne pas prétendre qu'un test, un build, une installation ou un parcours réel a réussi s'il n'a pas été exécuté et observé. Distinguer clairement :
- tests exécutés et réussis ;
- tests exécutés et échoués ;
- tests non exécutés ou bloqués ;
- vérifications automatisées et essais manuels sur appareil.

Un harness n'est pas une preuve que le comportement de l'application réelle ou d'une base utilisateur est correct.

## 6. Rapport final obligatoire

À la fin de chaque intervention, fournir un rapport en français, directement copiable, avec les rubriques suivantes :

- **Statut** : terminé, partiel ou bloqué.
- **Périmètre** : objectif et comportements traités.
- **Fichiers modifiés** : liste et rôle des changements.
- **Décisions** : choix techniques importants et raisons.
- **Tests / résultats** : commandes réellement exécutées et résultats exacts.
- **Risques / points bloquants** : limites restantes, migrations ou vérifications manuelles nécessaires.
- **Prochaines étapes** : uniquement les actions utiles pour poursuivre.

Être pédagogique : expliquer brièvement ce qui a changé, pourquoi cela compte et comment les éléments techniques s'articulent. Fournir à chaque passe un tableau d'avancement par partie (code, tests automatisés, validation runtime), calculé selon des critères d'acceptation explicites et stables. Ne jamais confondre code terminé et fonctionnalité validée.

## 7. Priorités produit

- Privilégier la fiabilité, la simplicité d'utilisation et les fonctionnalités livrables.
- Une architecture suffisamment propre, testée et évolutive vaut mieux qu'un refactoring perpétuel visant une perfection théorique.
- Ne pas commencer un grand module métier tant que ses fondations nécessaires ne sont pas prêtes ; inversement, ne pas retarder indéfiniment les fonctionnalités pour des nettoyages non essentiels.
- Préserver les données des utilisateurs et rendre visibles les états de chargement, d'erreur et d'annulation lorsque pertinent.


## 8. Protocole de livraison renforcé — obligatoire pour chaque lot

### Pré-vol et diagnostic
- Lire les consignes canoniques, décisions d'architecture et instructions spécialisées applicables avant de coder.
- Lire les retours utilisateur récents liés au parcours et identifier explicitement les règles encore valides et celles remplacées.
- Tracer le parcours complet : point d'entrée UI, binding/commande, ViewModel, service/cas d'utilisation, persistance, navigation et autres écrans réutilisant le composant.
- Établir la cause racine à partir du code et des preuves ; séparer faits, hypothèses et points non vérifiés.
- Rechercher les implémentations concurrentes, composants legacy, événements doublés et états de sauvegarde concurrents avant d'ajouter du code.

### Contrat avant implémentation
Pour chaque parcours modifié, écrire les états et transitions attendus : consultation, édition, changement, sauvegarde, succès, échec, annulation, navigation et rechargement. Définir les invariants de données et les critères d'acceptation observables.
- Une source de vérité pour chaque état métier.
- Réutiliser le même composant et le même comportement quand le produit exige une cohérence ; ne pas se contenter d'une ressemblance visuelle.
- Ne pas introduire d'autosave et de sauvegarde explicite concurrents sur les mêmes données. Si l'autosave est une règle produit, ne pas la supprimer sans décision explicite ; afficher un statut cohérent et empêcher les courses.
- Les changements structurels et les valeurs métier doivent avoir des cycles de persistance clairement séparés.

### Implémentation complète
- Modifier ensemble tous les points d'entrée, appelants, bindings, ViewModels, services, tests et ressources nécessaires.
- Retirer les anciens chemins devenus obsolètes uniquement après avoir vérifié leurs usages.
- Préserver les données existantes, l'isolation Workspace et les identifiants stables.
- Ne pas multiplier les commits intermédiaires qui déclenchent des builds concurrents ; regrouper les changements cohérents avant validation.
- Ne jamais faire passer une propriété XAML comme existante sans vérifier sa déclaration, son type, sa notification et son contexte de binding.

### Revue et validation avant livraison
- Faire une seconde lecture du diff complet en cherchant les régressions et les comportements oubliés.
- Vérifier les trois thèmes, les tailles tactiles, les états vides/chargement/erreur, les anciennes ressources et les contrôles dupliqués.
- Vérifier au minimum : ouverture sans changement, changement, sauvegarde, annulation, échec de sauvegarde, fermeture/réouverture, navigation entre pages, plusieurs blocs déverrouillés, et persistance après rechargement.
- Pour le drag-and-drop : vérifier source, cible, annulation, dépôt invalide, auto-scroll, alternatives accessibles et absence de crash ; un build vert ne valide pas le tactile.
- Exécuter build Android Release, harness de régression et tests ciblés lorsque disponibles. Vérifier le résultat du workflow associé au SHA exact du dernier commit.
- Si l'environnement ne permet pas l'exécution, marquer NOT RUN/BLOCKED et ne pas annoncer la tâche comme terminée.

### Rapport et barres de qualité
- Fournir un rapport structuré : statut, cause racine, périmètre, fichiers, décisions, tests/preuves, risques, limites et prochaines étapes.
- Donner des taux séparés code/tests/runtime uniquement avec critères de calcul explicites ; ne pas inventer de pourcentages.
- « Implémenté », « compilé », « tests automatisés passés » et « validé sur appareil » sont quatre états distincts.
- Ne jamais demander un test manuel tant que les validations automatisées disponibles ne sont pas vertes.
