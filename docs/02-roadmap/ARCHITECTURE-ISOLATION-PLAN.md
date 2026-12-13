# Plan directeur — Isolation architecturale avant Groupes

Dernière mise à jour : 2026-12-13  
Branche de travail : `refactor/architecture-foundation`  

> Reprise vérifiée le 13/12/2026 : révision de code vérifiée `3d30b9981f8e576c128cda6350b61dde0141bad9` (puis commit documentaire `d5e24afc5295cbe8884c4fd1f44314980192c02f`). CI PR #9 associée à la révision de code : harness SQLite/DynamicForms **90 PASS / 0 FAIL**, avec 2 scénarios `NOT_TESTED` (injection des échecs de fermeture/libération SQLite) ; build Android encore en cours au dernier contrôle. `develop` et cette branche ont divergé : poursuivre exclusivement sur cette branche, sans merge, rebase ni changement de base de PR sans autorisation explicite. Les PR #10/#13/#14/#15 faites sur `develop` ne constituent pas des modifications de cette branche.
PR de suivi : https://github.com/Ataraxys/ultimatemanager/pull/9  
Révision de référence initiale : `9a4c25c22360e54f0b32dc8e4825147864739aa0`  
Dernière révision de code connue : `2bc708f58367a48ea2379457e9a95ca1e30cba8f` (migration du dernier ViewModel DynamicForms et retrait de l'enregistrement legacy DI)  
Dernière mise à jour documentaire : voir le HEAD actuel de la branche ; ne pas supposer que cette révision est le HEAD

> Ce document est le point de reprise commun pour ChatGPT, Copilot et les agents. Il prime sur les anciennes listes de tâches lorsqu'elles décrivent un état antérieur. Mettre à jour ce fichier à chaque tranche significative, sans déclarer une étape terminée avant preuve dans le code et tests.

 > État de reprise : CI du commit `4bd9b3118a80d164775c18e1dc5210956f26efc7` exécutée : harness 79 PASS / 0 FAIL; le build Android était encore en cours au dernier contrôle. Une nouvelle CI sur HEAD `2bc708f` est en cours.

> Complément Phase B : le partage interactif de l'archive ZIP a été déplacé de `CompleteBackupService` vers `ToolsPage`; le service conserve encore la lecture SQLite, la construction/sérialisation ZIP et les accès fichiers. Le changement n'a pas été compilé ni testé.

> Validation Visual Studio de reprise : build solution Debug PASS (4 projets réussis, 0 échec; MAUI Debug compilé Android/iOS/Mac Catalyst/Windows). Le harness reste non compilé/non exécuté : il n'est pas référencé par `UltimateManager.slnx`; build ciblé refusé « Project ... was not found in the current solution » et Test Explorer a trouvé 0 test. Android Release, CI et tests runtime restent NOT RUN.

> Mise à jour locale — extraction ZIP (reprise suivante) : ajout du port Application `IBackupArchiveWriter` et de l'entrée neutre `BackupArchiveEntry`, avec adaptateur `ZipBackupArchiveWriter` dans Infrastructure. `CompleteBackupService` conserve lecture SQLite, assemblage des données et transformation des pièces jointes, mais délègue maintenant l'écriture ZIP et la publication temporaire. Le format version 3 et les noms/ordre d'entrées sont conservés dans le code. Builds ciblé harness et solution : PASS. Le harness comporte maintenant 80 scénarios déclarés; Test Explorer en a exécuté 0, car le projet est console. CI, Android Release et exécution réelle du harness restent NOT RUN. Phase B reste partielle : le snapshot SQLite et la préparation métier restent dans le service historique.

> Complément de reprise : la lecture locale des pièces jointes est maintenant derrière `IBackupAttachmentReader` / `LocalBackupAttachmentReader`, avec validation test déclarée pour copie binaire et fichier absent. `CompleteBackupService` préserve le nom de fichier métier dans le message d'erreur. Le contrôle architectural statique vérifie aussi l'enregistrement DI des adaptateurs de sauvegarde et l'absence de `IDynamicFormService` dans `MauiProgram`. Builds ciblé harness et solution PASS après correction de la position de la méthode de test. Test Explorer trouve 0 test; les 81 scénarios du harness n'ont pas tourné.

## 1. Objectif et règles non négociables

Terminer la séparation des responsabilités et la sécurisation des données avant de commencer l'implémentation des Activités et Groupes.

- Travailler exclusivement sur `refactor/architecture-foundation`.
- Ne jamais pousser sur `develop`, merger la PR #9 ou changer sa base sans autorisation explicite.
- Préserver les données existantes et la compatibilité des bases SQLite historiques.
- Ne pas déplacer un service monolithique tel quel dans Infrastructure : extraire des contrats Application et des adaptateurs ciblés.
- Domain ne référence ni MAUI, ni SQLite, ni modèles de présentation.
- Application expose des contrats et DTO indépendants de l'interface et de la persistance.
- Les Contacts doivent pouvoir être servis par un adaptateur local SQLite ou distant API, sélectionné par le contexte de Workspace ; aucun ViewModel ni règle métier ne doit être couplé à un fournisseur.
- Les groupes collaboratifs nécessiteront un backend comme autorité ; la présence supplémentaire de groupes personnels locaux SQLite reste à arbitrer et ne doit pas être présentée comme une décision validée.
- Infrastructure porte SQLite, les lignes de persistance, mappings, migrations et adaptateurs.
- Presentation porte ViewModels et modèles d'affichage ; MAUI reste l'hôte/composition root et les intégrations plateforme.
- Éviter les abstractions prématurées et la multiplication de projets : privilégier des frontières nettes et testables.
- Aucun début du module Groupes tant que les critères de sortie de la section 7 ne sont pas satisfaits.

## 2. État de référence vérifié

### CI de la révision 9a4c25c

Workflow `49032953939` :
- Harness SQLite/DynamicForms : **SUCCESS**.
- Build MAUI Android : **IN_PROGRESS** au dernier contrôle du 12/12/2026.
- Ne pas annoncer la CI complète verte tant que le job Android n'est pas terminé avec succès.

Le harness précédent avait révélé une assertion de test incorrecte sur l'identité des champs clonés. Le test a été corrigé : l'identifiant technique du champ cloné doit être distinct, tandis que son `LogicalId` doit être conservé. Le harness passe sur la révision de référence.

Les scénarios de défaillance de fermeture/libération SQLite qui nécessitent un seam d'injection restent explicitement non testés. Ne pas les présenter comme validés.

### Progrès déjà présents dans le code

- Projets Domain, Application et Infrastructure créés et utilisés.
- Ports Application et adaptateurs Infrastructure pour une grande partie des contacts, rendez-vous et DynamicForms.
- Lectures DynamicForms isolées via `IDynamicFormQueries`.
- Écritures DynamicForms largement migrées via `IDynamicFormCommands` : valeurs, blocs, champs, modèles de blocs, clonage, cycle de vie des fiches, suppression et propagation.
- Initialisation du schéma DynamicForms extraite dans `SqliteDynamicFormSchemaInitializer`.
- Propagation de modèles avec templates privés par contact, conservation du `LogicalId` et copie des valeurs par identité logique ; protection contre les correspondances historiques ambiguës.
- Contrôle de dépendances Domain/Application et harness de régression existants.
- Le contrôle « obligatoire/facultatif » a été retiré de l'interface et de la validation. Les données historiques `IsRequired` restent provisoirement dans la persistance pour compatibilité ; ne pas supprimer ces colonnes sans migration démontrée.

### Écarts encore visibles à traiter

- `TemplatesViewModel` utilise les ports Application pour lecture, création, propagation et suppression ; la commande de création et son adaptateur SQLite sont présents.
- `TemplateEditorViewModel` ne dépend plus de `IDynamicFormService` ; ses opérations utilisent les ports Application.
- `ClientDynamicRecordViewModel` est désormais le dernier ViewModel de production identifié qui dépend encore de `IDynamicFormService` ; il possède des ports Application optionnels et plusieurs fallbacks legacy. Le migrer après adaptation du harness.
- `SqliteDynamicFormService` reste un service historique volumineux enregistré dans `MauiProgram`. Ne retirer son enregistrement/service qu'après migration de `ClientDynamicRecordViewModel`, recherche globale des consommateurs et CI verte.
- Le service de sauvegarde complète et la frontière snapshots / accès fichiers / partage MAUI restent à isoler.
- Le partage interactif de l'archive ZIP est maintenant côté `ToolsPage`; l'assemblage et la publication du fichier ZIP restent dans `CompleteBackupService`, qui dépend encore de SQLite et MAUI.
- Extraction d'un projet Presentation et clarification de la composition MAUI restent à faire ; supprimer progressivement les accès Service Locator / `App.Services`.
- Les migrations SQLite ne sont pas encore centralisées dans un mécanisme entièrement versionné et journalisé.
- La validation des types d'objets dynamiques, les cycles de vie SQLite, les contacts et l'agenda doit être consolidée ; ne pas annoncer les scénarios du harness tant que le projet ne compile pas.
- Aucun test manuel sur appareil ni benchmark chronométré n'est revendiqué à ce stade.

## 3. Ordre d'exécution obligatoire

### Phase A — Terminer DynamicForms (priorité immédiate)

État : ports Application queries/commands, DTOs et adaptateurs SQLite en place. Harness 79/79 PASS sur `4bd9b31`. `ClientDynamicRecordViewModel` a été migré vers les ports obligatoires et le binding legacy DI supprimé ; nouvelle CI sur le HEAD `2bc708f` en cours.

1. **Adapté dans le workspace** : les scénarios mémoire utilisent un double Application qui matérialise les DTO, remappe les IDs de brouillon et conserve les valeurs.
2. **Adapté dans le workspace** : les scénarios SQLite injectent les vrais `SqliteDynamicFormQueries` et `SqliteDynamicFormCommands` créés avec le même coordinator et Workspace.
3. **Adapté dans le workspace** : les 13 appels de constructeurs concernés (3 `ClientEditViewModel`, 10 `ClientDetailsViewModel`) utilisent les contrats actuels et injectent la persistance des détails lorsqu'elle est requise.
4. Les assertions métier existantes ont été conservées ; les compteurs des scénarios mémoire portent maintenant sur le double Application. Validation de ces assertions encore en attente d'exécution.
5. Ajouter/compléter les tests Application dédiés à `CreateClientWithDraftAsync` : succès, Workspace, remapping, valeurs, rollback, répétition et annulation. **Scénario ajouté localement ; exécution en attente.**
6. **À faire avant toute migration de production suivante** : lancer le harness et CI et attendre le résultat. Un échec de compilation signifie que les scénarios n'ont pas tourné. État de reprise : harness BLOCKED/NOT RUN dans l'intégration VS actuelle (absent de la solution; 0 scénario exécuté); 79 scénarios sont déclarés dans le tableau du harness.
7. Corriger les erreurs fonctionnelles révélées par l'exécution sans supprimer/réduire les assertions.
8. **Fait dans le code** : migrer `ClientDynamicRecordViewModel` vers les ports Application obligatoires et supprimer ses fallbacks vers `IDynamicFormService`.
9. **Fait dans la composition MAUI** : retirer l'enregistrement DI legacy après recherche des consommateurs de production ciblés. Le service historique reste présent uniquement pour les scénarios de compatibilité du harness. Validation CI post-migration encore en cours.

Critère de sortie A : aucun ViewModel de production ne dépend de `IDynamicFormService` ; toutes les lectures/écritures passent par les ports Application ; les scénarios harness et builds pertinents passent avec preuves sur le HEAD courant.

### Phase B — Sauvegardes et fichiers

1. Cartographier `CompleteBackupService`, `AutomaticBackupService`, `ClientBackupService`, snapshots, accès fichiers et partage.
2. Garder dans Application les contrats de sauvegarde et les abstractions de snapshot nécessaires ; aucune API MAUI/fichier concret ne doit fuiter dans Domain.
3. Déplacer les mécanismes de sérialisation/assemblage indépendants de la plateforme dans Infrastructure.
4. Garder les dialogues, sélecteurs de fichiers, partage et chemins plateforme dans l'hôte MAUI / adaptateurs plateforme.
5. Garantir cohérence Workspace, snapshot immuable, nettoyage des fichiers temporaires et échec fermé en cas de restauration risquée.
6. Ajouter des tests de sauvegarde, restauration autorisée, erreurs et nettoyage. Ne pas réactiver une restauration destructive non sécurisée.

Avancement local : `CompleteBackupService.CreateAndShareAsync` a été retiré du contrat et de l'adaptateur; `ToolsPage` appelle maintenant `CreateAsync`, puis le partage MAUI. `AutomaticBackupService` continue d'utiliser `CreateAsync`. Les appels résiduels à `CreateAndShareAsync` n'ont pas été trouvés. Le build solution Debug a réussi, mais le harness autonome n'est pas dans la solution et n'a pas été compilé ni exécuté; l'assemblage ZIP et les accès fichiers/SQLite restent dans le service historique.

Critère de sortie B : sauvegardes testables sans interface MAUI, frontières fichiers/plateforme explicites et aucun risque de mélanger les Workspaces.

### Exigence transverse — choix de la source de données

- Un Workspace local utilise les adaptateurs locaux ; un Workspace partagé utilise les adaptateurs distants pour les données autoritaires.
- Les Contacts doivent rester utilisables en local sans compte et pouvoir fonctionner avec un backend lorsqu'ils sont rattachés à un Workspace partagé.
- Les ViewModels appellent les mêmes cas d'utilisation Application quel que soit le fournisseur.
- La sélection des adaptateurs se fait au composition root à partir du type/contexte du Workspace, pas par des conditions SQLite/HTTP dans le métier.
- Pour les données partagées mises en cache localement, distinguer cache et source de vérité ; le cache ne donne aucun droit et ne permet pas de confirmer une mutation serveur.
- Les identifiants locaux et distants doivent être stables et reliés explicitement lorsqu'un contact local est publié ou associé à un contact distant.

### Phase C — Composition et Presentation

1. Inventorier tous les usages de `App.Services`, Service Locator et résolutions de dépendances depuis les pages.
2. Remplacer par injection constructeur ou navigation/factories explicites.
3. Extraire Presentation seulement lorsque les dépendances réelles le permettent ; ne pas créer un projet artificiel qui référence l'hôte MAUI.
4. Les ViewModels dépendent d'Application et de modèles de présentation, jamais des entités SQLite ni de l'implémentation Infrastructure.
5. Centraliser l'enregistrement des dépendances dans le composition root MAUI.
6. Ajouter un test architectural qui vérifie les références de projets et interdit les dépendances inverses.

Critère de sortie C : composition déterministe, aucun Service Locator dans les parcours métier principaux, tests de frontières verts.

### Phase D — Migrations SQLite versionnées

1. Inventorier toutes les créations de tables, `ALTER TABLE`, migrations additives et initialisations actuellement dispersées.
2. Définir un numéro de schéma central et un journal de migrations.
3. Chaque migration doit être idempotente ou marquée comme exécutée dans une transaction adaptée.
4. Ne jamais avaler une erreur SQLite inattendue ; distinguer explicitement une colonne/table absente d'une panne réelle.
5. Tester une base neuve et des copies représentatives de bases historiques, avec vérification des données avant/après.
6. Prévoir sauvegarde préalable et stratégie de reprise avant toute migration destructive. Aucune suppression de colonne historique sans preuve de non-usage et migration testée.

Critère de sortie D : installation neuve et upgrade depuis les schémas historiques passent les tests sans perte de données.

### Phase E — Validation fonctionnelle et technique

- Harness SQLite/DynamicForms complet, zéro FAIL ; les NOT_TESTED doivent être listés et justifiés.
- Build solution et build Android Release verts.
- Vérification des 14 types d'objets dynamiques (création, édition, affichage, sauvegarde, rechargement, options spécifiques).
- Régression contacts : création, édition, suppression, templates, valeurs, adresses/GPS, tags et isolation Workspace.
- Régression agenda : création depuis contact et agenda, association, modification, suppression, fuseaux/heures.
- Tests de sauvegarde/restauration et migrations.
- Test manuel sur appareil Android réel, distinct du build CI.
- Mesures de performance avant/après sur opérations représentatives ; ne pas inventer de benchmark si non exécuté.
- `git diff --check`, revue du diff complet de la PR et vérification qu'aucune modification non autorisée de `develop` n'existe.

## 4. Préparation Groupes / Activités — conception seulement

Ne pas implémenter les tables ni les écrans avant validation des phases A à E.

### Portée du futur module Groupes — décision partielle, point ouvert

Le propriétaire a confirmé que la partie collaborative des Groupes nécessitera un backend. Pour les groupes partagés, le backend sera l'autorité pour les groupes, activités partagées, membres, rôles et permissions. Le mobile pourra conserver un cache SQLite hors ligne, sans autorité de sécurité ; les mutations partagées devront être validées par le serveur.

**Point non arbitré :** le produit doit-il aussi offrir des groupes personnels locaux, utilisables sans compte et persistés dans SQLite, en plus des groupes collaboratifs backend ? Ne pas traiter l'ancienne mention « groupes locaux ET groupes partagés : décision validée » comme une décision toujours valide.

Modèle conceptuel conservé :
`Activity -> Groups -> GroupContactMembers`.

Règles structurantes confirmées :
- Un Contact ne stocke jamais directement une liste de groupes.
- DynamicForms reste indépendant des groupes.
- Un contact local ne rejoint un groupe partagé qu'après publication/création ou liaison explicite avec une identité distante stable.
- Ne jamais supposer qu'un identifiant SQLite local est une identité serveur.
- Domain/Application restent indépendants de SQLite et HTTP ; les adaptateurs locaux et distants sont sélectionnés hors des ViewModels.
- Le serveur vérifie toujours les permissions d'un groupe partagé ; le cache local n'accorde aucun droit.
- Les règles de Workspace s'appliquent aux activités, groupes, contacts et associations.
- Cardinalités, unicité d'appartenance, archivage, suppression, déplacement entre activités et comportement lors de la suppression/désassociation d'un contact restent à décider.

Conséquence sur le chantier actuel : maintenir les frontières Application/Infrastructure compatibles avec plusieurs adaptateurs, mais ne pas implémenter le backend, les tables ou les écrans Groupes avant les critères de sortie A à E et une mission dédiée.
 
## 5. Règles pour Copilot et les agents

Avant chaque mission :
- lire ce document, `docs/01-architecture/ARCHITECTURE_TARGET.md`, `docs/01-architecture/DECISIONS.md` et les instructions du dépôt ;
- vérifier le HEAD réel de `refactor/architecture-foundation` ;
- travailler sur cette branche uniquement ;
- choisir une tranche verticale petite, cohérente et testable ;
- ne pas réécrire des fichiers entiers ni faire de nettoyage hors périmètre ;
- préserver les données, API et compatibilités existantes ;
- lancer les tests ciblés puis le harness et les builds pertinents ;
- mettre à jour ce plan et `docs/02-roadmap/IMPLEMENTATION_STATUS.md` à la fin de chaque tranche ;
- publier un compte rendu final copiable dans la conversation.

Format obligatoire du compte rendu :
1. Statut (terminé / partiel / bloqué).
2. Périmètre réalisé.
3. Fichiers modifiés.
4. Décisions techniques et raisons.
5. Tests exécutés avec commandes et résultats exacts.
6. Risques, limites et scénarios non testés.
7. Commit SHA et branche.
8. Prochaine étape recommandée.

Ne jamais déclarer une tâche terminée sur la seule base d'une compilation. Ne pas masquer un test non exécuté. Ne pas merger.

## 6. Avancement de la tranche en cours

### Phase A, étape 2 — retrait de la dépendance inutile de TemplateEditorViewModel

Commit `a87f04a8d90629b1edea0a3c313ddcd15b0b2128` :
- Recherche complète dans `TemplateEditorViewModel` : le champ et le paramètre `IDynamicFormService` n'étaient plus utilisés.
- Suppression du paramètre et du champ ; le ViewModel dépend maintenant uniquement de `IDynamicFormQueries`, `IDynamicFormCommands` et du service de sauvegarde.
- Harness SQLite/DynamicForms : **SUCCESS** sur le workflow `49034837035`.
- Build MAUI Android : **IN_PROGRESS** au dernier contrôle. La tranche n'est pas entièrement validée avant la fin de ce job.

### Phase A, étape 1 — création de template via Application

Implémentation poussée sur la branche le 12/12/2026 :
- `IDynamicFormCommands.CreateTemplateAsync` ajouté avec paramètres nom/type et retour DTO Application.
- `SqliteDynamicFormCommands` crée le template dans une transaction, avec Workspace, identifiant, dates et validation des paramètres.
- `TemplatesViewModel` utilise maintenant obligatoirement `IDynamicFormCommands` pour créer, propager et supprimer ; il ne dépend plus de `IDynamicFormService`.
- Le scénario du harness de suppression utilise désormais la nouvelle commande pour créer le template, puis vérifie Workspace, propriétés et relecture via `IDynamicFormQueries`.
- Commits de la tranche : `6a199a9`, `42b262b`, `fa3afa7`, `08dac82`.
- **Validation automatisée de cette tranche : en attente** au moment de cette mise à jour. Ne pas considérer le code comme validé avant le résultat CI.

### Prochaine mission immédiate

**Phase A, étape 3 : terminer l'inventaire des consommateurs et combler les cas d'usage Application manquants avant suppression du service historique.** L'inventaire confirme que `ClientDynamicRecordViewModel`, `ClientEditViewModel` et `ClientDetailsViewModel` consomment encore `IDynamicFormService`. Ne pas supprimer l'enregistrement DI ni le service tant que ces parcours ne sont pas migrés.

Fichiers de départ à inspecter :
- `ViewModels/TemplateEditorViewModel.cs` (dépendance historique retirée dans `a87f04a`).
- `ViewModels/ClientDynamicRecordViewModel.cs` (fallback de compatibilité ; usages restants inventoriés : création/relecture de fiche, sauvegarde de valeurs, création/modification/suppression/réorganisation de champs et blocs, modèles de blocs, sauvegarde de changements de template).
- `ViewModels/ClientEditViewModel.cs` dépend encore du service historique pour charger les templates, créer/assurer les templates privés, propager un template, relire la fiche, créer un contact avec brouillon et sauvegarder un template client.
- `ViewModels/ClientDetailsViewModel.cs` dépend encore du service historique pour retrouver une fiche et assurer le template privé d'un contact.
- `ViewModels/TemplatesViewModel.cs` (migration effectuée sur cette branche).
- `MauiProgram.cs` (enregistrement historique à retirer seulement quand aucun consommateur de production ne reste).
- `Services/IDynamicFormService.cs` et `Services/SqliteDynamicFormService.cs` (inventaire des méthodes restantes).

Ne pas commencer la Phase B avant d'avoir migré les commandes restantes, les tests et les dépendances évidentes des ViewModels. Après chaque tranche, actualiser la section « État de référence vérifié » avec SHA et résultats CI.

Fichiers de départ à inspecter :
- `src/UltimateManager.Application/DynamicForms/IDynamicFormCommands.cs`
- `src/UltimateManager.Infrastructure/Persistence/DynamicForms/SqliteDynamicFormCommands.cs`
- `ViewModels/TemplatesViewModel.cs`
- `Services/IDynamicFormService.cs`
- `Services/SqliteDynamicFormService.cs`
- harness SQLite/DynamicForms et composition DI dans `MauiProgram.cs`.

Ne pas commencer la Phase B avant d'avoir supprimé les dépendances de production à `IDynamicFormService`, vérifié la composition DI et les tests. Après chaque tranche, actualiser la section « État de référence vérifié » avec SHA et résultats CI.

## 6 bis. Historique — migration des ViewModels (12/12/2026)

Cette section est un instantané historique daté ; les points d'action ci-dessous ont été supersédés par l'état courant de la Phase A et ne doivent pas être lus comme l'état actuel du workspace.

Commits successifs sur `refactor/architecture-foundation` :
- `80f67a4` : `ClientsViewModel` ne reçoit plus le service DynamicForms inutilisé.
- `bbb4497` / `f9db1b3` : `DynamicRecordDto` expose maintenant `TemplateId`, renseigné par l'adaptateur de lecture SQLite.
- `0b2506d` : ajout de `LoadForClientAsync` basé sur la requête Application.
- `6ce748b` : `ClientDetailsViewModel` utilise `IDynamicFormQueries` et `IDynamicFormCommands` ; l'initialisation d'une fiche manquante sélectionne un template système/réutilisable puis le propage au contact.
- `8948ff9` / `5de21ca` / `af614bb` : ajout du contrat et de l'adaptateur SQLite `CreateClientWithDraftAsync`, avec insertion atomique du contact, du template privé, de la fiche, des blocs/champs et des valeurs.
- `26d9610` : `ClientEditViewModel` migre les lectures, la propagation de template, la création de contact avec brouillon et l'enregistrement d'un template privé vers les ports Application.
- `ef4c9c9` / `286b67e` : correction des imports des contrats dans le ViewModel et le harness.

**État incomplet à ce stade :**
- `ClientDynamicRecordViewModel` conserve encore `IDynamicFormService` et plusieurs fallbacks historiques pour les lectures/écritures de fiches, blocs, champs et modèles de blocs.
- `MauiProgram` conserve l'enregistrement `IDynamicFormService -> SqliteDynamicFormService` tant que ce dernier ViewModel n'est pas migré.
- Le harness historique instancie encore les ViewModels avec `DynamicFormServiceStub` / `SqliteDynamicFormService` et doit être adapté aux ports Application avant de retirer les anciens constructeurs.
- La commande `CreateClientWithDraftAsync` doit être couverte par un scénario Application dédié : succès, Workspace, remapping des identifiants de champs et rollback complet.

Le workflow de validation du commit `286b67e` est en cours au dernier contrôle. Le run précédent `49037558821` a échoué sur un import manquant dans `ClientDetailsViewModel`; cet import a été corrigé dans `ef4c9c9`. Ne pas considérer les ViewModels migrés comme validés tant que le harness et le build Android ne sont pas verts sur le HEAD courant.

### Next steps obligatoires à cette date (historique)
1. Adapter le harness pour construire les ViewModels avec `IDynamicFormQueries` / `IDynamicFormCommands` et des doubles dédiés ; conserver les tests de brouillon en mémoire sans écrire en base.
2. Supprimer `IDynamicFormService` de `ClientDynamicRecordViewModel` et migrer chaque chemin historique vers les ports, sans branches de fallback en production.
3. Ajouter les tests du nouveau `CreateClientWithDraftAsync` et vérifier son rollback transactionnel.
4. Rechercher globalement `IDynamicFormService` dans les ViewModels et la composition ; aucun ViewModel de production ne doit le référencer.
5. Supprimer l'enregistrement DI historique, puis supprimer `IDynamicFormService` / `SqliteDynamicFormService` uniquement après recherche globale des usages hors tests.
6. Lancer harness, architecture tests, build Android Release et revue complète du diff ; actualiser les résultats exacts ici.

## 7. Conditions de feu vert pour démarrer Groupes

Toutes les conditions suivantes doivent être vraies :
- Phases A à D terminées ou chaque exception résiduelle explicitement justifiée et acceptée.
- Tests de non-régression de la phase E verts ; aucun FAIL.
- Les NOT_TESTED sont soit couverts, soit acceptés explicitement avec un risque documenté.
- Build Android Release vert et test sur appareil réel réalisé.
- Migrations historiques vérifiées sans perte de données.
- Aucun ViewModel métier ne dépend de SQLite / Infrastructure / service monolithique historique.
- Architecture et décisions Groupes/Activités validées et documentées.
- PR #9 relue intégralement ; merge uniquement après autorisation explicite du propriétaire.

---
Ce plan est un document vivant : chaque agent doit le mettre à jour avec des faits vérifiés, pas avec des intentions.


## 6 ter. Résultat CI historique après migration des ViewModels (13/12/2026)

Contrôle du HEAD `d91ec56773fa67286a657d703270a2a8492796d9` :
- Workflow `49037724711` — **FAILURE**.
- Job `.NET MAUI Android build` (`150836466721`) : **SUCCESS**.
- Job `SQLite and dynamic forms regression harness` (`150836466893`) : **FAILURE à la compilation**, avant exécution des 77 scénarios.
- Cause exacte : appels de constructeurs obsolètes dans `Tests/SQLiteCoordinatorHarness/Program.cs`.
  - `ClientEditViewModel` : lignes 766, 837 et 1324 — les appels ne fournissent pas `IDynamicFormQueries` et `IDynamicFormCommands` attendus par le constructeur actuel.
  - `ClientDetailsViewModel` : lignes 911, 972, 1079, 1130, 1225, 1257, 1367, 1450, 1483 et 1511 — les appels ne fournissent pas les ports Application et `IClientDetailsPersistenceService` selon la signature actuelle.
- Aucun test de régression du harness n'a été exécuté dans ce run ; le résultat Android vert ne valide donc pas les parcours DynamicForms.

Cet échec documente le run `49040106516` et non l'état actuel du code local. Depuis, l'adaptation statique du harness et un scénario Application dédié à `CreateClientWithDraftAsync` ont été ajoutés ; ils restent tous deux sans validation d'exécution observable.

### Correctif requis à l'époque (historique)

1. Adapter les doubles du harness pour implémenter les contrats Application `IDynamicFormQueries` et `IDynamicFormCommands`, ou créer des adaptateurs de test explicites autour des doubles existants. **Adaptation locale désormais effectuée, exécution toujours requise.**
2. Adapter les fabriques/helpers de ViewModels du harness afin que les scénarios mémoire restent isolés et que les scénarios d'intégration utilisent les adaptateurs SQLite réels. **Adaptation locale désormais effectuée, exécution toujours requise.**
3. Injecter explicitement `IClientDetailsPersistenceService` dans les scénarios `ClientDetailsViewModel`. **Adaptation locale désormais effectuée, exécution toujours requise.**
4. Relancer le workflow et traiter les erreurs suivantes jusqu'à obtenir les 77 scénarios exécutés et un résultat sans FAIL.
5. Ne pas réintroduire de constructeur de compatibilité qui ferait dépendre les ViewModels de production de `IDynamicFormService`.

Le HEAD de référence reste `d91ec56773fa67286a657d703270a2a8492796d9` ; aucun code n'est considéré validé par ce contrôle. La branche `develop` et la PR #9 restent inchangées.


### Diagnostic CI complémentaire — run `49040106516` (13/12/2026)

Le contrôle du commit documentaire `9835fd1` confirme les mêmes erreurs de compilation, avec les signatures exactes suivantes :
- `ClientEditViewModel(IClientService, IMapProvider, IDynamicFormQueries, IDynamicFormCommands, ClientDynamicRecordViewModel)` : appels historiques en `Program.cs:766`, `837` et `1324`.
- `ClientDetailsViewModel(IClientService, IDynamicFormQueries, IDynamicFormCommands, ClientDynamicRecordViewModel, IMapProvider, IClientDetailsPersistenceService)` : appels historiques en `Program.cs:911`, `972`, `1079`, `1130`, `1225`, `1257`, `1367`, `1450`, `1483` et `1511`.
- Le job Android reste vert ; le harness échoue avant l'exécution des tests.

**Correction du décompte :** il y a 3 appels ClientEditViewModel et 10 appels ClientDetailsViewModel concernés (13 appels au total).

La solution de test doit conserver deux niveaux :
1. Scénarios mémoire : doubles Application dédiés implémentant les contrats requis, sans écriture SQLite.
2. Scénarios SQLite : véritables `SqliteDynamicFormQueries` et `SqliteDynamicFormCommands`, créés avec le même `ISqliteDatabase` et le même `IWorkspaceContext` que le service historique du scénario. Le ViewModel détail doit recevoir explicitement `IClientDetailsPersistenceService`.

Ne pas contourner ces erreurs en ajoutant des constructeurs de compatibilité dans les ViewModels de production. Le ViewModel dynamique conserve encore son constructeur historique obligatoire et ses ports Application optionnels : sa migration reste une étape distincte, après adaptation et validation du harness.


## Mise à jour CI et migration — 13/12/2026

- Run `49055171345` sur `4bd9b3118a80d164775c18e1dc5210956f26efc7` : job SQLite harness **SUCCESS**, 79 PASS, 0 FAIL. Cas `16_CLOSE_FAILURE_INJECTION` et `17_RELEASE_FAILURE_INJECTION` restent `NOT_TESTED`, faute de seam d'injection.
- Le scénario `79_INFRASTRUCTURE_CLIENT_SNAPSHOT_JSON_ROUNDTRIP_ATOMIC_REPLACE_AND_CANCEL` couvre le writer JSON Infrastructure.
- Le scénario `68_BLANK_LABEL_FIELDS_KEEP_VALUES_BY_LOGICAL_ID` confirme les champs sans libellé et la conservation des valeurs par LogicalId.
- Le dernier ViewModel de production `ClientDynamicRecordViewModel` a été migré vers les ports Application obligatoires. Les fallbacks et l'import `IDynamicFormService` ont été retirés.
- `MauiProgram` ne contient plus l'enregistrement legacy `IDynamicFormService`/`SqliteDynamicFormService`. Les fichiers legacy restent temporairement présents pour les tests qui valident les comportements historiques ; suppression séparée après remplacement de ces tests.
- La CI sur HEAD `2bc708f` est en cours : le harness et le build Android doivent finir avec succès avant de marquer A terminé.
- Phases B, C, D et E non terminées. Aucun démarrage du module Groupes.


## Mise à jour vérifiée — Phase B, 13/12/2026

HEAD observé : 81e75dbf8e5d49dee2a08bf25bdfde6243c8dc5e sur refactor/architecture-foundation.

L'extraction de la sauvegarde a progressé au-delà du writer ZIP :
- Le contrat ICompleteBackupSnapshotReader et les DTO de sauvegarde ZIP v3 sont dans Application.
- SqliteCompleteBackupSnapshotReader dans Infrastructure lit les tables SQLite existantes et mappe les données vers ces DTO, sans importer les anciens modèles Models.DynamicForms.
- CompleteBackupService et ICompleteBackupService sont désormais dans Application. Le service consomme des ports Application; MAUI ne conserve que la composition DI et le partage interactif.
- Les adaptateurs ZIP et pièces jointes restent dans Infrastructure; l'écriture atomique, le nettoyage et les fichiers manquants sont couverts par le harness.
- Le scénario 46 valide la structure ZIP v3 et l'isolation Workspace.

CI workflow 49062165518 : harness SUCCESS (RESULT failed=0; scénarios 16 et 17 NOT_TESTED). Build Android Release IN_PROGRESS au dernier contrôle. Ne pas déclarer la CI complète verte avant sa conclusion.

Phase B reste PARTIELLE : restauration complète indisponible; validation de compatibilité approfondie et audit des effets secondaires du snapshot JSON encore nécessaires. Phases C/D/E restent à exécuter. Aucun démarrage Groupes.
