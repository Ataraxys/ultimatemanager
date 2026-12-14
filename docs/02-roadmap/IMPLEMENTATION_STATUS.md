# État d’implémentation — UltimateManager

État vérifié sur la branche `refactor/architecture-foundation-clean`. Les capacités cibles non présentes dans le code restent explicitement planifiées.

## Présentation et architecture

| Fonction | État |
|---|---|
| Application .NET MAUI .NET 10 | Présent |
| MVVM avec CommunityToolkit.Mvvm | Présent |
| Navigation Shell et composition DI | Présent |
| Projets Domain/Application/Infrastructure dans la solution | Présent |
| Extraction de Value Objects purs vers Domain | Présent |
| Migration des entités métier vers Domain | À faire |
| Modèle métier Contact sans dépendance SQLite/MAUI | Présent; premier agrégat extrait |
| Port Application IContactRepository | Présent; signatures limitées au modèle Domain |
| Port Application IContactDeletionRepository | Présent; suppression isolée derrière un contrat sans dépendance SQLite |
| Port Application IContactBackupRepository | Présent; snapshot de sauvegarde sans dépendance SQLite, préserve le JSON historique brut |
| Port Application IContactDynamicFormRepository | Présent; réparation ciblée du parent Template d’un record Contact, sans modèle MAUI/SQLite dans le contrat |
| Port Application IContactDraftRepository et DTO de draft | Présents; création d’un Contact et de sa fiche dynamique via contrat Domain/Application, sans modèles MAUI/SQLite |
| Port Application IContactTemplateRepository et DTO de template réutilisable | Présents; sauvegarde d’un modèle privé sous forme réutilisable via contrat sans MAUI/SQLite |
| Port Application IContactTemplateDistributionRepository | Présent; propagation d’un snapshot de modèle vers tous ou une sélection de Contacts sans exposer SQLite/MAUI |
| Port Application IContactTemplateProvisioningRepository | Présent; garantit le template privé et le premier record d’un Contact sans exposer SQLite/MAUI |
| Modèle de ligne SQLite ContactRow sur la table historique Clients | Présent; colonnes historiques conservées |
| Adaptateur Infrastructure SqliteContactRepository | Présent pour lectures, création, modification et recherche |
| Adaptateur Infrastructure SqliteContactDeletionRepository | Présent; suppression transactionnelle du contact, rendez-vous liés et données dynamiques possédées |
| Adaptateur Infrastructure SqliteContactBackupRepository | Présent; lecture du snapshot Workspace et conservation sans normalisation du TagsJson historique |
| Entité Domain Meeting et port IMeetingRepository | Présents; aucune dépendance SQLite ou MAUI |
| Modèle de présentation Meeting | Conservé pour les pages MAUI; attributs SQLite retirés, propriétés d'affichage maintenues |
| Adaptateur Infrastructure SqliteMeetingRepository et MeetingRow | Présents; requêtes, conflits, sauvegarde, suppression et détachement Contact workspace-scoped; lecture globale dédiée aux snapshots |
| Contrat de service MAUI IMeetingService | Conservé; SqliteMeetingService mappe vers le repository sans SQL direct |
| Bootstrapper Infrastructure SqliteContactDynamicFormBootstrapper | Présent; seed idempotent par Workspace du template système et complétion des blocs Rendez-vous sur les templates privés |
| Adaptateur Infrastructure SqliteContactDynamicFormRepository | Présent; restaure transactionnellement un parent Template manquant en conservant les IDs et enfants historiques |
| Adaptateur Infrastructure SqliteContactDraftRepository | Présent; transaction Contact + template privé + record + blocs + champs + valeurs initiales, remappage des IDs de champs |
| Adaptateur Infrastructure SqliteContactTemplateRepository | Présent; création transactionnelle d’un template réutilisable à partir d’un snapshot Application |
| Adaptateur Infrastructure SqliteContactTemplateDistributionRepository | Présent; propagation transactionnelle, clonage privé par Contact, conservation des valeurs par (type, libellé), reprise des anciennes colonnes et isolation Workspace |
| Adaptateur Infrastructure SqliteContactTemplateProvisioningRepository | Présent; création atomique du template privé, record, blocs, champs et instances; vérifie l’appartenance Workspace du template source |
| Catalogue global des migrations SQLite | Présent; un seul catalogue ordonné partagé par le contexte Workspace et les initialiseurs Contacts/Dynamic Forms |
| Initialiseur de schéma Contacts dans Infrastructure | Présent; conserve la table `Clients` et les colonnes historiques, exécuté via le gestionnaire versionné |
| Façade MAUI Client compatible avec les ports Contact | Partiel; CRUD/recherche, initialisation et suppression délégués, orchestration de sauvegarde encore transitoire |
| Contrat de contexte Workspace dans Application | Présent |
| Contrat de sélection du Workspace dans Application | Présent |
| Initialisation SQLite du Workspace dans Infrastructure | Présent; l'adaptateur MAUI ne gère plus que les préférences de sélection |
| Cas d’utilisation métier et autres ports Application | À faire |
| Adaptateurs SQLite dans Infrastructure | Partiel; coordinateur et premier adaptateur Contact déplacés, autres adaptateurs encore dans l'hôte MAUI |
| Projet Presentation distinct | À faire |
| Projet App distinct pour la composition MAUI | À faire |
| Suppression de tous les accès Service Locator depuis les pages | Partiel |
| Modules métier isolés par domaine | Partiel |

Les trois projets de couches existent. Domain contient les Value Objects et les premiers modèles métier Contact/Meeting; Application expose les premiers ports. Un garde-fou de dépendances est désormais présent dans le harness pour empêcher les références inverses et les fuites MAUI/présentation. Les autres agrégats et les cas d’utilisation Application restent à migrer. Leur existence ne signifie pas que la Clean Architecture est achevée.

## Contacts et agenda

| Fonction | État |
|---|---|
| CRUD Contacts/Clients | Présent |
| Façade SQLite Contacts allégée et délégation par responsabilité | Présent dans l'hôte MAUI |
| Initialisation du schéma Contacts isolée | Présent dans Infrastructure; migration initiale Contacts versionnée et transactionnelle |
| Repository Contacts isolé (CRUD/recherche et filtrage Workspace) | Adaptateur SQLite déplacé dans Infrastructure; façade Client de compatibilité dans MAUI |
| Suppression Contacts isolée et transactionnelle | Adaptateur déplacé dans Infrastructure; façade de compatibilité MAUI conservée |
| Orchestration de sauvegarde Contacts isolée | Présente dans MAUI comme orchestration; lecture SQLite déplacée dans Infrastructure, mapping legacy conservé |
| Lecture des rendez-vous dans la sauvegarde complète | Passe par IMeetingRepository; le format JSON `meetings.json` et son DTO MAUI restent compatibles |
| Modèles métier et modèles SQLite séparés | Partiel; Contact/ContactRow et Meeting/MeetingRow séparés, Client historique reste à migrer |
| WorkspaceId sur Client et filtrage des opérations principales | Présent |
| Import depuis les contacts de l’appareil | Présent |
| Champs dynamiques sur les fiches | Présent |
| Isolation Workspace couverte par le harness | Présent pour les scénarios testés |
| Agenda et rendez-vous locaux | Présent; service MAUI conservé comme façade, repository et modèle métier déplacés dans Infrastructure/Domain |
| Rendez-vous indépendants pouvant être liés à un contact | Présent |
| Relations métier génériques entre entités | À faire |
| Utilisateurs, membres de Workspace et permissions | À faire |

Le modèle et la table portent encore le nom historique `Client`. Le renommage vers `Contact` doit être une migration dédiée, pas un renommage mécanique.

## Moteur de formulaires et objets dynamiques

| Fonction | État |
|---|---|
| Templates, blocs, champs et valeurs | Présent |
| Valeurs JSON par champ | Présent |
| Suppression de la notion obligatoire/facultatif dans l’éditeur | Présent |
| Persistance des records séparée de la façade du moteur | Présent |
| Mutations de structure séparées | Présent |
| Initialisation générique séparée de l’initialisation Contacts | Présent; les responsabilités métier restent séparées, le schéma est piloté par le catalogue global |
| Opérations Contacts séparées du moteur générique | Partiel; réparation, création Contact + draft et sauvegarde d’un modèle réutilisable déléguées à des ports Application/adaptateurs Infrastructure; propagation vers les contacts reste dans MAUI |
| Propriété de template générique `OwnerEntityId/OwnerEntityType` | Présent |
| Migration de l’ancien `OwnerClientId` vers la propriété générique | Présent et couverte par test |
| Versionnement des templates et des structures | À faire |
| Relations génériques entre objets | À faire |
| Vues configurables | À faire |
| Types d’objets déclarés et validés | Partiel; `EntityType` reste une chaîne |

Le moteur reste un moteur de fiches et de records dynamiques ; il ne remplace pas les agrégats métier spécialisés tels que Contact, Meeting, Task ou Project.

## SQLite, migrations et sauvegardes

| Fonction | État |
|---|---|
| SQLite local | Présent |
| Contrat SQLite et coordinateur extraits dans `UltimateManager.Infrastructure.Persistence` | Présent |
| Contexte local Workspace extrait dans Infrastructure avec conservation du schéma `Workspaces` | Présent; sélection initiale via ligne legacy puis migration versionnée, test dédié ajouté |
| Chemin de base fourni par la composition MAUI (Infrastructure sans dépendance MAUI) | Présent |
| Services/adaptateurs SQLite métier déplacés dans Infrastructure | Partiel; repository, initialiseur de schéma, suppression, lecture de sauvegarde et bootstrap dynamique Contacts sont déplacés, autres adaptateurs encore dans l'hôte MAUI |
| Connexions indépendantes évitées dans les services extraits | Présent pour les services testés |
| Transactions multi-écritures | Présent pour plusieurs opérations critiques, à généraliser |
| Initialisation répartie par responsabilité | Partiel; les évolutions de schéma Contacts, Dynamic Forms et Workspace passent par le catalogue versionné; la sélection Workspace utilise un bootstrap legacy minimal avant migration |
| Contrat de migration SQLite et runner transactionnel | Présent dans Infrastructure; historique `SchemaMigrations`, ordre contigu et versions inconnues refusées |
| Migration initiale Contacts versionnée | Présent; mise à niveau additive de `Clients`, schéma et historique enregistrés dans la même transaction |
| Migration versionnée de Dynamic Forms | Présent; création additive des tables, ajout des colonnes génériques et conversion de OwnerClientId legacy |
| Migration de propriété des templates Contacts legacy | Présent en V4 dans Infrastructure; remplace le rattachement historique par nom par une référence générique workspace-scoped |
| Bootstrap des structures dynamiques Contacts par Workspace | Présent dans Infrastructure; template système et blocs Rendez-vous créés/vérifiés transactionnellement à chaque initialisation du module |
| Migration versionnée de Workspace | Présent; ajout de `DefaultTemplateId` en V3 après sélection du Workspace legacy |
| Migration versionnée du schéma Meetings | Présent en V5; table historique conservée via `MeetingRow` |
| Clés étrangères explicites et contraintes d’intégrité | À faire |
| Suppression logique et métadonnées de synchronisation | À faire |
| Sauvegarde JSON historique des contacts | Présent |
| Archive de sauvegarde complète | Présent |
| Restauration complète sûre et réversible | Bloqué/désactivé; le parcours refuse actuellement la restauration sans modifier la base |
| Synchronisation locale/distante | À faire |

## Tests et validation

| Fonction | État |
|---|---|
| Harness SQLite exécutable sous .NET 10 | Présent |
| Tests de concurrence, rollback et isolation | Présent dans le harness |
| Tests de régression Contacts, fiches, agenda et templates | Présent dans le harness; scénario d’édition Contact couvre rollback transactionnel et valeurs dynamiques, exécution à confirmer |
| Migration de l’ancien propriétaire de template | Présent, test dédié |
| Tests du runner SQLite (idempotence, historique, rollback) | Scénarios ajoutés au harness; exécution non confirmée |
| Garde-fou de frontières architecturales | Test 76 ajouté au harness; contrôle les dépendances Domain → rien, Application → Domain et Infrastructure → Domain/Application, interdit les références MAUI/présentation dans les couches internes; vérifie aussi les imports du code source; exécution non confirmée |
| Réparation du template dynamique Contact | Test 77 ajouté; vérifie restauration avec conservation des identifiants, idempotence et refus d’un template d’un autre Workspace; exécution non confirmée |
| Création atomique Contact + draft dynamique | Test 78 ajouté; vérifie création cohérente, remappage des IDs de champs, absence de doublon après rejet et validation préalable des valeurs; exécution non confirmée |
| Propagation de modèles Contacts | Tests 61 et 63 couvrent la propagation globale, la reprise des anciennes colonnes, la conservation des valeurs et le ciblage de Contacts; exécution sur le HEAD courant non confirmée |
| Provisionnement des templates privés Contacts | Tests 52 et 53 couvrent la création et la concurrence sur un record unique; exécution sur le HEAD courant non confirmée |
| Test d’adoption du schéma Dynamic Forms legacy | Scénario ajouté au harness; exécution non confirmée |
| Test de migration du schéma Workspace historique | Scénario ajouté au harness; exécution non confirmée |
| Tests unitaires via framework standard | À faire |
| Tests d’intégration organisés par adaptateur | À faire |
| Builds Android/iOS automatisés sur la branche de refactorisation | À faire |
| Validation sur appareil Android réel | À faire |

Dernière exécution historique connue : **68 PASS, 0 FAIL, 2 NOT_TESTED**. Ce résultat précède les scénarios de migration ajoutés depuis; aucun résultat d’exécution récent n’est disponible. Les deux scénarios historiquement non testés concernent l’injection d’échecs pendant la fermeture et la libération interne du coordinateur.

## Collaboration et fonctionnalités futures

| Fonction | État |
|---|---|
| Utilisateurs et authentification | À faire |
| Membres de Workspace | À faire |
| Groupes et membres de groupe | À faire |
| Rôles et permissions | À faire |
| Tâches et projets | À faire |
| Workflows métier | À faire |
| API distante et synchronisation | À faire |

## Conception des groupes et de la collaboration

| Capacité cible | État |
|---|---|
| Groupe comme agrégat métier indépendant rattaché à un Workspace | Conçu, non implémenté |
| Distinction Contact externe / Utilisateur authentifié | Règle d'architecture documentée, identité non implémentée |
| Adhésions typées, rôles, invitations et permissions de groupe | À faire |
| Tâches de groupe avec affectations et cycle de vie spécialisé | À faire |
| Discussions persistées, participants et messages | À faire |
| Documents partagés et liens métier explicites | À faire |
| Activité de groupe et historique | À faire |
| Temps réel, notifications et synchronisation multi-utilisateur | À faire |

La conception cible est documentée dans [GROUP_COLLABORATION_DESIGN.md](../01-architecture/GROUP_COLLABORATION_DESIGN.md). Elle sépare Groups, Tasks, Discussions, Documents, Calendar/Events et Activity. Le moteur Dynamic Forms pourra personnaliser des champs descriptifs, mais ne portera ni les adhésions, ni les permissions, ni les messages ou le cycle de vie des tâches.

Le chat est prévu comme un module avec historique durable, pagination, auteur, pièces jointes et marqueurs de lecture. Le temps réel n'est qu'un transport complémentaire ; il ne remplace ni la persistance ni la synchronisation. Un Contact externe n'obtient jamais automatiquement un compte ou un accès.

## Ordre de travail retenu

1. Terminer l’audit des dépendances métier et des responsabilités SQLite; un garde-fou automatique Domain/Application vient d’être ajouté au harness.
2. Étendre les tests de migration depuis plusieurs générations de schémas historiques et valider le bootstrap complet.
3. Extraire les opérations Contacts de Dynamic Forms vers des ports Application et des adaptateurs Infrastructure sans faire remonter les modèles MAUI/SQLite dans les contrats; la réparation des templates orphelins est la réparation, la création de draft, la sauvegarde, la propagation et le provisionnement des templates privés sont désormais délégués à des ports Application/adaptateurs Infrastructure; les scénarios de régression correspondants existent dans le harness, mais leur exécution sur ce HEAD est à confirmer.
4. Déplacer les modèles de persistance puis les adaptateurs SQLite métier vers Infrastructure; le coordinateur, le contexte local Workspace et le bootstrap du schéma Contacts sont extraits; les ports de contexte et de sélection sont dans Application.
5. Introduire les cas d’utilisation Application, puis migrer les ViewModels.
6. Extraire Presentation et clarifier la composition MAUI.
7. Vérifier les builds et les parcours sur Android.
8. Concevoir Groups comme module métier indépendant, avec relations Workspace et règles d’appartenance explicites.

Aucune étape de collaboration ou de synchronisation ne doit contourner les garanties de conservation, d’isolation et de migration.
