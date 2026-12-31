Photographie historique issue de develop conservée dans les sections ci-dessous. **État courant vérifié :** branche feature/pre-playstore-hardening, HEAD 24ef4d641835bac0ffd2109fb901379a3133f523, workflow #52920975927 : harness SQLite/Dynamic Forms 158 PASS, 0 FAIL ; build MAUI Android Release PASS, 0 avertissement, 0 erreur. Aucun test runtime Android n'est revendiqué. La génération et la signature de l'APK restent effectuées localement par le propriétaire dans Visual Studio.

État de référence : photographie fonctionnelle issue de `develop` au démarrage du lot de préparation Play Store. Mise à jour courante : `feature/pre-playstore-hardening`, SHA `24f9ce33d5690e267697ff15dbc11d5dfbed0c2`, workflow #52906127886 — harness 133 PASS, Android Release PASS (0 warning, 0 error). Les corrections de durcissement sont suivies sur une branche dédiée dérivée de `develop`. Les résultats techniques historiques ci-dessous conservent leur SHA d'origine ; ils ne valent pas validation du HEAD courant.

## Mise à jour de l'audit global — 31 décembre 2026

- Dernier SHA validé : `24f9ce33d5690e267697ff15dbc11d5dfbed0c2`.
- Workflow #52906127886 : harness SQLite/formulaires **133 PASS, 0 échec** ; build Android Release **PASS, 0 avertissement, 0 erreur**.
- Aperçu de propagation disponible pour l'application à tous les contacts et à une sélection ; les cas non sûrs bloquent avant mutation et sont revalidés dans la transaction d'application.
- Le cycle de session Contact/Rendez-vous, les essais tactiles/accessibilité et les autres éléments Play Store restent ouverts.

- Branche auditée : `feature/pre-playstore-hardening`.
- SHA de code observé : `03616c5`.
- Workflow GitHub Actions #52902940903 sur ce SHA : harness SQLite **PASS** et build Android Release **PASS**.
- Le run #52902095386 sur le parent `012349e` avait le harness **PASS**, mais le build Android a été annulé après l'arrivée d'un commit plus récent ; il ne valide donc pas le SHA courant.
- Les migrations SQLite sont versionnées jusqu'à la version 12. La migration 12 ajoute la provenance source des champs ; elle ne peut pas reconstruire automatiquement l'identité des anciens clones qui n'ont jamais persisté cette provenance.
- Les valeurs transférées entre templates utilisent l'identité canonique `SourceFieldDefinitionId`, désormais incluse dans les DTO d'archive et le mapping de restauration. Les valeurs non mappées, les champs renseignés supprimés du modèle cible et les changements de type sans conversion sont refusés sans modifier la fiche source.
- `MauiStrictXamlCompilation` est activé. Les contrôles icon-only des principaux écrans ont reçu des descriptions sémantiques et les principales cibles tactiles ont été portées à 48×48 dp ; la vérification TalkBack/Voice Access reste à faire sur appareil.
- Les résultats historiques de ce document restent des snapshots de leurs SHA d'origine. Seul un run terminé sur le SHA exact valide le code courant.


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
| Cas d’utilisation Application SaveReusableContactTemplate et ApplyReusableContactTemplate | Présents; validation du Workspace, de la propriété privée/réutilisable et orchestration de la sauvegarde/propagation sans modèles MAUI |
| Cas d’utilisation Application CreateContactWithDraft | Présent; vérifie le Workspace actif et délègue la création atomique Contact + fiche dynamique au repository |
| Cas d’utilisation Application EnsurePrivateContactTemplate | Présent; valide le Workspace, orchestre le provisionnement privé et la réparation du record via les ports Application |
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
| Adaptateur Infrastructure SqliteContactTemplateDistributionRepository | Présent; propagation transactionnelle par identité canonique SourceFieldDefinitionId, clonage privé par Contact, reprise des anciennes colonnes et isolation Workspace; refus sans perte pour provenance absente, valeur retirée ou changement de type non converti |
| Adaptateur Infrastructure SqliteContactTemplateProvisioningRepository | Présent; création atomique du template privé, record, blocs, champs et instances; vérifie l’appartenance Workspace du template source |
| Catalogue global des migrations SQLite | Présent; un seul catalogue ordonné partagé par le contexte Workspace et les initialiseurs Contacts/Dynamic Forms |
| Initialiseur de schéma Contacts dans Infrastructure | Présent; conserve la table `Clients` et les colonnes historiques, exécuté via le gestionnaire versionné |
| Façade MAUI Client compatible avec les ports Contact | Partiel; CRUD/recherche, suppression et lecture du snapshot de sauvegarde consomment leurs ports Application injectés; l’initialiseur de schéma Infrastructure est désormais injecté depuis la composition racine MAUI; mapping Client/Contact et sérialisation JSON historique restent dans l’hôte MAUI |
| Contrat de contexte Workspace dans Application | Présent |
| Contrat de sélection du Workspace dans Application | Présent |
| Initialisation SQLite du Workspace dans Infrastructure | Présent; l'adaptateur MAUI ne gère plus que les préférences de sélection |
| Cas d’utilisation métier et autres ports Application | Partiel; SaveContactDetails est présent et orchestre la sauvegarde des détails du Contact avec contrôle du Workspace actif |
| Adaptateurs SQLite dans Infrastructure | Partiel; coordinateur, repositories Contact (CRUD, suppression, snapshot backup) et initialiseur de schéma déplacés; orchestrations JSON/backup encore dans l'hôte MAUI |
| Projet Presentation distinct | À faire |
| Projet App distinct pour la composition MAUI | À faire |
| Suppression de tous les accès Service Locator depuis les pages | Complété côté Views/ViewModels ; factory `Func<ClientEditPage>` injectée depuis la composition racine ; activation runtime à tester |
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
| Orchestration de sauvegarde Contacts isolée | Présente dans MAUI derrière IClientBackupOrchestrator; CRUD et sauvegarde des fiches dynamiques partagent le même snapshot lossless Infrastructure, la régénération JSON et la sauvegarde automatique suivent désormais le même chemin |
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
| Ports Application IDynamicFormTemplateCatalog et IDynamicFormTemplateRepository avec DTO indépendants de SQLite/MAUI | Présents; lecture, création, clonage et suppression des templates génériques passent par des contrats Application |
| Port Application IDynamicFormStructureRepository | Présent pour ajout, modification, suppression et réordonnancement des blocs/champs; contrats indépendants de SQLite/MAUI |
| Port Application IDynamicFormBlockTemplateRepository | Présent; lecture, sauvegarde et application transactionnelle des modèles de blocs réutilisables, DTO sans dépendance MAUI/SQLite |
| Adaptateurs Infrastructure SqliteDynamicFormTemplateCatalog, SqliteDynamicFormTemplateRepository, SqliteDynamicFormStructureRepository et SqliteDynamicFormBlockTemplateRepository | Présents; lecture, cycle de vie des templates, mutations de structure, modèles de blocs réutilisables et conversion des valeurs via lignes SQLite propres à Infrastructure |
| Façade MAUI des templates | Présente; lecture et mutations mappent les contrats Application vers les modèles historiques pour préserver les ViewModels |
| Templates, blocs, champs et valeurs | Présent |
| Valeurs JSON par champ | Présent |
| Suppression de la notion obligatoire/facultatif dans l’éditeur | Présent |
| Persistance des records séparée de la façade du moteur | Présent |
| Mutations de structure séparées | Présent pour les blocs/champs; transactions, isolation Workspace, protection des templates système, nettoyage des valeurs et conversion de types sont dans Infrastructure; modèles de blocs réutilisables également déplacés dans Infrastructure |
| Initialisation générique séparée de l’initialisation Contacts | Présent; les responsabilités métier restent séparées, le schéma est piloté par le catalogue global |
| Opérations Contacts séparées du moteur générique | Partiel; façade MAUI injecte les ports Application et le bootstrapper Infrastructure; provisionnement privé, réparation du record, création du draft, sauvegarde et propagation des modèles réutilisables passent désormais par des cas d’utilisation Application; le mapping des modèles de présentation et l’initialisation des objets Rendez-vous restent dans l’hôte MAUI |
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
| Sauvegarde JSON historique des contacts | Présent; les snapshots préservent TagsJson brut et les mutations Contacts (création, modification, suppression, détails) utilisent l’orchestration commune |
| Archive de sauvegarde complète | Présent; export ZIP versionné et stockage temporaire atomique |
| Partage automatique au premier changement | Supprimé; une modification ordinaire ne déclenche plus de partage externe |
| Sauvegarde Android automatique du répertoire privé | Désactivée via `android:allowBackup=\"false\"`; export applicatif explicite conservé |
| Restauration complète sûre et réversible | Bloqué/désactivé; le parcours refuse actuellement la restauration sans modifier la base |
| Synchronisation locale/distante | À faire |

## Tests et validation

| Fonction | État |
|---|---|
| Harness SQLite exécutable sous .NET 10 | Présent |
| Tests de concurrence, rollback et isolation | Présent dans le harness |
| Tests de régression Contacts, fiches, agenda, templates et frontières architecturales | 85 PASS, 0 FAIL, 2 NOT_TESTED sur le commit `c27a11d` (workflow #1125); le scénario 85 vérifie le snapshot de sauvegarde complet (Contacts + rendez-vous) et son isolation Workspace |
| Migration de l’ancien propriétaire de template | Présent, test dédié |
| Tests du runner SQLite (idempotence, historique, rollback) | Exécutés sur le HEAD `b97b0e2`; idempotence, historique contigu, versions inconnues et atomicité validés |
| Garde-fou de frontières architecturales | Test 76 PASS sur `6d1e652`; dépendances Domain/Application/Infrastructure et absence de fuites MAUI/présentation vérifiées |
| Tests du cas d’utilisation SaveContactDetails | Ajoutés : succès Workspace actif et rejet inter-Workspace; harness de régression validé sur le commit `358e5e1` |
| Test de l’orchestration de sauvegarde Contacts | Scénario 82 ajouté : préservation exacte du TagsJson historique et déclenchement de la sauvegarde automatique; harness de régression validé sur le commit `358e5e1` |
| Réparation du template dynamique Contact | Test 77 PASS sur `6d1e652`; restauration, conservation des identifiants, idempotence et isolation Workspace vérifiées |
| Création atomique Contact + draft dynamique | Test 78 PASS sur `6d1e652`; création cohérente, remappage des IDs, rejet des doublons et des structures invalides vérifiés |
| Propagation de modèles Contacts | Tests 61 et 63 couvrent la propagation globale, la reprise des anciennes colonnes, la conservation des valeurs et le ciblage de Contacts; exécution sur le HEAD courant non confirmée |
| Provisionnement des templates privés Contacts | Tests 52 et 53 couvrent la création et la concurrence sur un record unique; exécution sur le HEAD courant non confirmée |
| Test d’adoption du schéma Dynamic Forms legacy | PASS sur `b97b0e2`; les colonnes GUID ajoutées utilisent désormais un GUID vide valide |
| Test de migration du schéma Workspace historique | PASS sur `b97b0e2`; DefaultTemplateId est ajouté avec une valeur GUID lisible |
| Tests unitaires via framework standard | À faire |
| Tests d’intégration organisés par adaptateur | À faire |
| Build Android MAUI Release automatisé sur la branche de refactorisation | PASS sur `358e5e1` (workflow #1065); build iOS et validation appareil réel à faire |
| Validation sur appareil Android réel | À faire |

Dernière exécution CI vérifiée : workflow #1125, commit `c27a11d7196a0777aa15fb9b305736aba9734840` (15 décembre 2026). Le harness SQLite/Dynamic Forms et le build `net10.0-android` Release sont tous deux **PASS**. Le harness exécute 85 scénarios : 85 PASS, 0 FAIL et 2 NOT_TESTED (injections de panne de fermeture/libération SQLite non disponibles sans seam de test). Le scénario 85 vérifie qu’un snapshot de sauvegarde complet contient uniquement les Contacts et rendez-vous du Workspace demandé. Le build Android Release est exécuté sur GitHub Actions avec .NET 10 et le workload MAUI Android. Le harness compile les projets Domain, Application, Infrastructure et les services MAUI explicitement liés.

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
3. Terminer l’extraction des opérations Contacts de Dynamic Forms vers des ports Application et des adaptateurs Infrastructure sans faire remonter les modèles MAUI/SQLite dans les contrats; la réparation, la création de draft, la sauvegarde, la propagation et le provisionnement des templates privés sont délégués à ces couches et les scénarios correspondants passent dans le harness.
4. Déplacer les modèles de persistance puis les adaptateurs SQLite métier vers Infrastructure; le coordinateur, le contexte local Workspace et le bootstrap du schéma Contacts sont extraits; les ports de contexte et de sélection sont dans Application.
5. Introduire les cas d’utilisation Application, puis migrer les ViewModels.
6. Extraire Presentation et clarifier la composition MAUI.
7. Vérifier les builds et les parcours sur Android.
8. Concevoir Groups comme module métier indépendant, avec relations Workspace et règles d’appartenance explicites.

Aucune étape de collaboration ou de synchronisation ne doit contourner les garanties de conservation, d’isolation et de migration.

## Audit UX validé — 19 décembre 2026

La feuille de route et les critères d'acceptation sont maintenus dans [UX_PRODUCT_OBJECTIVES.md](UX_PRODUCT_OBJECTIVES.md). État initial après inscription des objectifs : **En cours — aucun lot UX n'est encore intégralement vérifié sur le HEAD de `feature/ux-experience`**.

| Domaine | État initial | Vérification encore nécessaire |
|---|---|---|
| Navigation et repères | Partiel | IA Contacts/Groupes/Activités/Agenda, outils secondaires, parcours complet |
| Répertoire Contacts | Partiel | Recherche, filtres, tri et actions contextuelles |
| Fiche et autosave | Implémenté non vérifié | Tests de persistance, navigation, erreur, récupération/annulation |
| Éditeur structure / drag-drop | Implémenté non vérifié | Test tactile Android des pages, blocs et champs |
| Templates et aperçu | Partiel | Aperçu réel, simplification et validation du parcours complet |
| Cohérence visuelle | À faire | Contraste, hiérarchie, thèmes, tailles d'écran |
| Agenda | Partiel | Jours hors mois visuellement distincts ; non-régression des rendez-vous |
| Export et sauvegardes externes | À préserver / vérifier | Tests de non-régression et restauration sûre |

Aucune ligne de ce tableau ne constitue une validation finale. Le statut doit être mis à jour avec le SHA exact du commit, les résultats du harness, du build et des tests manuels.


## Suivi d'exécution de l'audit UX — 19 décembre 2026

- **Navigation / outils secondaires :** première correction appliquée dans `Views/ClientsPage.xaml` : « Outils » passe du groupe principal au menu secondaire de la barre d'outils. Cela réduit la concurrence avec l'action métier principale du répertoire. Statut : **Implémenté non vérifié** jusqu'au contrôle visuel sur Android.
- **Destinations Groupes et Activités :** non ajoutées à la navigation active, car les modules métier ne sont pas encore utilisables. Cette décision respecte le critère anti-destination vide de `UX_PRODUCT_OBJECTIVES.md`.
- **Contacts au démarrage :** déjà configuré dans `AppShell.xaml.cs`; à vérifier dans le parcours réel.
- **Limites de validation :** aucune compilation ni validation tactile Android n'a été exécutée dans cette session. Ne pas considérer le Lot 1 comme terminé.


- **Onglets de pages — contraste de sélection :** les onglets comparent maintenant leur identifiant à `SelectedPageId` et appliquent un fond/texte contrasté en thème clair et sombre. Statut : **Implémenté non vérifié** ; le comportement doit être contrôlé sur les deux thèmes et après changement de page.

- **Correction CI — converters d'onglets :** le premier build Android du commit `441d629` a détecté une signature incorrecte de `IMultiValueConverter` (les valeurs doivent être reçues en `object[]`). Correction appliquée ; statut toujours **Implémenté non vérifié** jusqu'au nouveau build.


- **Répertoire Contacts — filtre et tri :** ajout d'un filtre par tags disponibles dans le jeu de résultats, d'un tri par nom ou date de modification, et d'un compteur qui reflète la liste réellement affichée. La recherche existante reste déléguée au repository ; une temporisation de 250 ms évite les requêtes à chaque frappe. Statut : **Implémenté non vérifié** jusqu'au build Android et aux tests de parcours (tags multiples, aucun résultat, tri et recherche combinés).


### Mise à jour UX — répertoire Contacts (19 décembre 2026)

- **Filtres et tri :** filtre par tags, tri par nom/date de modification et compteur des résultats ajoutés dans le ViewModel du répertoire. Commit : `52504f0`. Statut : **Implémenté non vérifié**.
- **États vides :** le message varie selon une recherche sans résultat, un filtre sans contact ou un répertoire réellement vide. Commit : `aef8db6`. Statut : **Implémenté non vérifié**.
- **États d'erreur :** les échecs de chargement, de recherche et de suppression ne sont plus silencieux ; un message compréhensible et une action « Réessayer » sont proposés pour le chargement/la recherche. Commit : `aef8db6`. Statut : **Implémenté non vérifié**.
- **Actions contextuelles :** balayage d'une fiche vers la gauche pour appeler ou composer un e-mail ; balayage vers la droite pour supprimer avec confirmation ; toucher la fiche ouvre toujours sa consultation. Commit : `76b91ef`. Statut : **Implémenté non vérifié**. Les actions téléphone/e-mail dépendent des données présentes et des applications disponibles sur l'appareil.
- **Convertisseurs des onglets :** correction de la compilation (`Length` sur le tableau et qualification complète de `Microsoft.Maui.Controls.Application`). Commit : `72f4c11`. La CI de ce commit et celle des commits suivants est en cours au moment de cette mise à jour ; ne pas considérer le build Android comme validé.
- **Limite de validation :** aucune interaction tactile Android n'a encore été vérifiée. Le tri, la combinaison recherche/filtre, les erreurs, les gestes de balayage et les actions externes restent à tester sur l'application.

- **Autosave des champs indépendants :** correction d'un oubli détecté en revue de code : les observateurs d'autosave couvrent désormais les champs contenus dans les blocs ET les champs indépendants, dans les deux parcours de fiche. Commit : `1d8937e`. Statut : **Implémenté non vérifié** ; test de saisie/sauvegarde/réouverture à effectuer pour chaque type de champ.


- **Consultation de la fiche — identité non éditable visuellement :** en mode consultation, l'identité est désormais rendue comme un texte (Label) et non comme un champ Entry simplement verrouillé. Le champ de saisie n'apparaît qu'en mode modification. Cela réduit le faux affordance d'édition et clarifie la séparation consultation / modification. Commit : `c32853f`. Statut : **Implémenté non vérifié** ; vérifier le rendu, le retour en mode édition et les tailles d'écran Android.

- **Consultation de la fiche — titres de blocs :** les noms de blocs sont désormais rendus en texte plutôt qu'en champs de saisie verrouillés. Avec le changement d'identité du commit `c32853f`, la consultation n'affiche plus de contrôles ressemblant inutilement à des zones éditables. Commit : `294fa34`. Statut : **Implémenté non vérifié** ; vérifier le rendu des blocs sans champ, avec longs titres et en mode sombre.

- **Autosave — reprise après échec :** si la sauvegarde automatique échoue, la fiche affiche désormais une action « Réessayer » uniquement dans cet état. Elle relance immédiatement le flush de la fiche, sans réintroduire un bouton de sauvegarde systématique. Les erreurs restent visibles si la nouvelle tentative échoue. Commit : `ca2165a`. Statut : **Implémenté non vérifié** ; vérifier panne temporaire, reprise, absence de modifications et navigation pendant une sauvegarde.

- **Autosave — cohérence de la reprise dans l'éditeur complet :** la même action conditionnelle « Réessayer » est maintenant disponible dans l'éditeur de structure/contenu lorsqu'une sauvegarde échoue. Elle appelle le flush existant ; elle n'apparaît pas en fonctionnement normal. Commit : `f4ca223`. Statut : **Implémenté non vérifié** ; vérifier les échecs du cœur Contact et des champs dynamiques, puis la reprise sans doublon de sauvegarde.

- **Éditeur — poignée de déplacement des champs :** la poignée de drag-and-drop des champs n'est maintenant visible qu'en mode structure, comme celles des pages et des blocs. Elle ne pollue plus la consultation ou la modification de contenu et possède une description d'accessibilité. Commit : `93a310f`. Statut : **Implémenté non vérifié** ; vérifier l'affichage dans les trois modes et le drag-and-drop tactile.

- **Drag-and-drop inter-pages :** les onglets de pages acceptent maintenant le dépôt d'un bloc ou d'un champ indépendant. Le déplacement met à jour la composition des pages sans modifier les identifiants ni les valeurs du contact. Le déplacement d'un champ appartenant à un bloc vers un onglet n'est volontairement pas proposé : ce champ reste dans son bloc. Commit : `3ce5476`. Statut : **Implémenté non vérifié** ; vérifier le geste tactile sur Android et les déplacements dans les deux sens.
- **Test de non-régression structure inter-pages :** extension du harness SQLite pour déplacer un bloc et un champ indépendant entre deux pages, recharger le modèle et vérifier que la valeur du champ est inchangée. Commit : `6edd5fb`. **Harness SQLite : réussi sur ce SHA.** Le build Android Release de ce commit et les tests tactiles restent à confirmer.

- **Drag-and-drop — retour visuel de cible :** les cibles de dépôt des pages, blocs et champs réagissent maintenant au survol du glisser-déposer (opacité temporaire) et annoncent une opération de déplacement ; le retour visuel disparaît à la sortie de la cible. Commit : `77e8d09`. Statut : **Implémenté non vérifié** ; vérifier le retour visuel, le dépôt et la restauration de l'apparence sur Android tactile.

- **Drag-and-drop — restauration de la cible :** l'indication visuelle est aussi réinitialisée dès la réception d'un dépôt, y compris si l'opération ne produit aucun déplacement (dépôt invalide ou élément déjà à sa place). Commit : `0a072a4`. Statut : **Implémenté non vérifié**.

- **Correction CI — opération de glisser-déposer :** le build Android a révélé que `DataPackageOperation.Move` n'existe pas dans l'API MAUI utilisée. La zone accepte désormais le transfert de données (`Copy`) tandis que le ViewModel effectue le déplacement réel de l'élément dans la structure locale. Cela sépare l'acceptation du geste de la mutation métier. À revalider sur build Android Release et appareil tactile.

- **Aperçu des modèles :** ajout d'un mode aperçu distinct de l'éditeur de structure. Il présente la page sélectionnée, les blocs, les champs indépendants et des exemples de rendu adaptés au type de champ, sans exposer les commandes de modification. Statut : **Implémenté non vérifié** ; vérifier le rendu des 14 types de champs, la navigation entre pages et les thèmes clair/sombre sur Android.


### Validation technique — prévisualisation des modèles et drag-and-drop (19 décembre 2026)

- **CI du commit `d06ad72ea39c2f53f7fbd057a3fe06bdca5dd189` : réussie.** Le job « SQLite and dynamic forms regression harness » et le job « MAUI Android Release build » sont tous deux terminés avec succès (workflow run `50434057032`). Cela valide la compilation Android Release et le harness sur ce SHA, pas les interactions tactiles sur appareil.
- **Aperçu des modèles :** implémentation présente dans le code ; le build Android et le harness passent sur le SHA ci-dessus. Reste à vérifier visuellement les 14 types de champs, la navigation entre pages et les thèmes clair/sombre sur appareil.
- **Drag-and-drop :** la compilation est validée, mais les déplacements de pages, blocs et champs, y compris inter-pages, restent à tester tactilement sur Android.
- **Règle d'édition validée par le propriétaire :** autosauvegarde silencieuse avec état discret ; « Terminer » ferme la session après confirmation de la dernière sauvegarde ; « Annuler » restaure l'état initial de la session même si l'autosave l'a déjà persisté. L'objectif produit a été précisé dans `UX_PRODUCT_OBJECTIVES.md`. La restauration de session est implémentée dans `ClientDetailsViewModel` ; le premier test a révélé une attente incorrecte sur l'identité historique normalisée (`Identity` vide dans l'objet de création, `FullName` chargé dans la fiche). L'assertion compare maintenant l'état réellement présent au début de la seconde session (`Client Carte`). Commit correctif du test : `4c8d0458f307d8708afed8b9bd7faaa8db331c73`. Validation CI de ce HEAD en attente.



### Corrections UX demandées après premier test (19 décembre 2026)

Le premier retour utilisateur a identifié quatre défauts bloquants : filtres Contacts peu ergonomiques, recherche tag/nom insuffisante, glisser-déposer non fonctionnel sur appareil, emplacement incohérent du + page et absence de palette visuelle.

- **Répertoire Contacts :** remplacement du Picker de tags par des chips sélectionnables ; la saisie recherche maintenant simultanément dans le nom et les tags existants. Le tri est accessible par une action compacte et le filtrage peut être effacé. Commits : `45ae8fd`, `9331738`, `76a4575`, `10ca366`, `89750cc`, `66dcaa9`. **Build Android et tests du HEAD courant : en attente CI.** Vérifier visuellement les chips, la recherche nom/tag combinée, le filtre actif et le retry après erreur.
- **Ajout de page :** le bouton + est placé à côté des onglets de pages ; le bouton + Page en bas de la fiche a été supprimé. Commit : `317caf9`. **Build Android en attente CI.**
- **Palette de structure :** une palette horizontale propose un bloc et les 14 types de champs comme sources de glisser-déposer. Les dépôts sur une page créent un bloc ou un champ indépendant ; les dépôts sur un bloc/champ ajoutent un champ au bloc cible. Commits : `46d0aa1`, `716c75d`, `ad18d65`. **Build Android en attente CI ; comportement tactile non vérifié.**
- **Glisser-déposer des éléments existants :** le mécanisme de déplacement des pages, blocs et champs existants est toujours à vérifier sur appareil. La compilation et le code XAML ne suffisent pas à déclarer le geste fonctionnel. Un test Android tactile reste obligatoire avant de rouvrir le test utilisateur comme validé.
- **Écart assumé :** la palette est maintenant visible dans le mode structure ; les gestes de glisser-déposer de la palette et des éléments existants doivent être éprouvés sur appareil Android réel. Aucun objectif n'est marqué « Vérifié » à ce stade.



### Validation CI — recherche Contacts et transfert natif Android (19 décembre 2026)

- **HEAD validé :** `f78f7a70e94e4de3fe719d34ace8cb20bb16e2d2` sur `feature/ux-experience`.
- **Workflow GitHub Actions #50436925666 : PASS.** Le harness « SQLite and dynamic forms regression harness » et le build « MAUI Android Release build » sont tous deux terminés avec succès.
- **Répertoire Contacts :** la recherche nom/tag, les chips de tags, le tri compact et la réinitialisation des filtres sont inclus dans le HEAD validé. Les interactions et le rendu restent à contrôler sur appareil.
- **Éditeur de structure :** bouton + page adjacent aux onglets et palette visuelle des blocs/14 types de champs inclus dans le HEAD validé.
- **Transfert Android :** les sources de glisser-déposer renseignent maintenant un payload texte natif en plus des propriétés MAUI. Au dépôt, le code privilégie les propriétés MAUI puis lit `DropEventArgs.Data.GetTextAsync()` comme solution de repli pour reconstruire le type et les identifiants. Cela traite le cas où Android transporte le ClipData texte sans restituer le dictionnaire de propriétés.
- **Limite explicite :** cette CI prouve la compilation et les régressions couvertes par le harness, pas le déclenchement tactile des événements MAUI Drag/Drop ni le comportement réel de ClipData sur un téléphone. Le drag-and-drop reste **Implémenté non vérifié** ; aucun lot UX n'est déclaré terminé.
- **Prochaine vérification :** test sur appareil Android réel des 3 catégories de gestes : palette vers page/bloc/champ, déplacement page/bloc/champ existant, déplacement inter-pages. Contrôler également le feedback de cible et la conservation des valeurs après fermeture/réouverture.


### Refonte UX validée — éditeur tactile contextuel (19 décembre 2026)

- **Nouvelle décision produit :** le propriétaire a validé un nouvel audit qui remplace le drag-and-drop obligatoire par des actions tactiles explicites. Le détail est inscrit dans `UX_PRODUCT_OBJECTIVES.md` (priorité P0).
- **Retrait de la palette permanente :** la palette horizontale située avant le contenu de la fiche a été supprimée.
- **Ajout contextuel dans une fiche :** un bouton « + Ajouter ici » apparaît après chaque bloc et après le groupe des champs indépendants. Il ouvre un panneau inférieur avec les 14 types de champs, la création d'un bloc et le choix d'un champ indépendant.
- **Insertion de blocs :** l'ajout d'un bloc après un bloc existant repositionne l'élément à l'emplacement choisi dans l'ordre de la page, au lieu de le laisser systématiquement en fin.
- **Éditeur de modèles :** le même panneau inférieur et les points d'insertion contextuels sont ajoutés ; ajout de blocs/champs et choix de position entre pages.
- **Déplacement explicite dans une fiche :** menu de déplacement pour les blocs et champs indépendants, choix de la page puis de la position ; correction de l'index lors d'un déplacement vers un élément situé après la source.
- **Drag-and-drop :** les anciennes poignées sont masquées et les gestes natifs désactivés dans les éditeurs concernés. Aucun parcours essentiel ne repose désormais sur ces gestes.
- **Commits de la refonte :** objectifs `5506914`; panneau/ajout fiche `ede1b81`, `a6f5402`, `5db09dd`; éditeur modèle `4cde744`, `5ff3e67`; déplacements explicites `8251288`, `76cd311`, `a1b258e`, `db7297e`, `96ef6b2`, `5976ffe`, `a95f5b4`, `ad84be9`, `8020a4b`; correction du test d'annulation `4c8d045`.
- **Validation :** le build Android a réussi sur le commit `5ff3e6761a1c670ad757d3b993b452f1a26d62d5` (workflow `50438806375`), qui contient le panneau contextuel initial. Le harness échouait sur une assertion de test d'identité initiale, corrigée dans `4c8d045`. Les workflows des commits plus récents sont encore en cours/à terminer ; ne pas déclarer la refonte vérifiée avant succès du HEAD final.
- **Limites restantes :** le déplacement des champs appartenant à un bloc se fait avec leur bloc afin de préserver la structure ; les champs indépendants ont leur action de déplacement propre. La validation tactile réelle Android reste obligatoire.
- **Statut du Lot 4 :** En cours — les interactions sont implémentées, mais les validations CI du HEAD final et les essais tactiles ne sont pas encore tous établis.


### Compléments de la refonte tactile — déplacement et modèles (19 décembre 2026)

- **Réorganisation des fiches :** les pages disposent d'une action explicite « Déplacer » avec choix de destination ; les blocs et champs indépendants disposent d'un parcours de déplacement avec choix de page et position ; les champs à l'intérieur d'un bloc se réordonnent dans leur bloc, sans en sortir.
- **Réorganisation des modèles :** même principe pour les pages, les blocs, les champs indépendants et les champs à l'intérieur d'un bloc. Les actions de structure sont masquées dans le mode aperçu.
- **Modèles de blocs conservés :** le panneau inférieur permet de créer un bloc vide ou de réutiliser un bloc enregistré, dans l'éditeur de fiche comme dans l'éditeur de modèles. Le bloc est replacé après le point d'insertion choisi.
- **Insertion précise :** lorsqu'on ajoute un bloc après le groupe des champs indépendants, l'ancrage utilise le dernier champ indépendant ; le nouveau bloc n'est pas simplement envoyé en fin de page.
- **Commits complémentaires :** déplacement de page fiche `daf5f51`, `85247db`, `fc0a94e`; réutilisation de blocs `649a1cc`, `1b14636`, `9681d80`, `1ce9f83`, `18fb13d`; déplacement de pages/modèles `d8a1ead`, `ebab6a6`, `271353c`; déplacement des champs dans les blocs `07f4f4d`, `346f643`, `4dd0d8e`, `3e337db`; nettoyage `94dc792`, `c508f02`; visibilité aperçu `b01040b`.
- **Harness SQLite : PASS** sur le commit `c508f028d2fc125974f6770825dbc84b038d35d0`, workflow `50439632916`. Le scénario d'annulation de session valide maintenant la restauration de l'identité réellement persistée au début de la session (`Client Carte`), ainsi que tags, adresse, coordonnées GPS et champs dynamiques.
- **Build Android Release :** encore en cours pour le commit `c508f028d2fc125974f6770825dbc84b038d35d0` au moment de cette mise à jour. Le HEAD courant est `46f3459989dd66d44b48fd99415089b873c82c4b` ; le harness SQLite est PASS et le build Android Release est en cours. Ne pas déclarer la refonte vérifiée avant succès du build sur le HEAD courant.
- **Validation tactile :** reste à effectuer sur l'émulateur Android puis appareil réel. Les critères prioritaires sont : ajout après un bloc du milieu, ajout après le dernier bloc, ajout dans un bloc, création/réutilisation d'un bloc, déplacement de page/bloc/champ, réouverture et contrôle des valeurs.

- **Retrait définitif des anciens gestes :** les `DragGestureRecognizer` et `DropGestureRecognizer` ont été retirés des deux éditeurs XAML ; les poignées de drag obsolètes et leur aide de dépôt ne sont plus affichées. Le déplacement passe par les commandes « Déplacer ».


## Préparation de la publication Android

Le suivi des critères de sortie, des blocages Play Store et des vérifications requises est centralisé dans [`PLAY_STORE_READINESS.md`](PLAY_STORE_READINESS.md). L'export de sauvegarde existe mais la restauration complète reste bloquée ; ne pas publier avant décision explicite et parcours de reprise fiable.


## Validation continue — HEAD de la branche pre-playstore-hardening

La photographie historique ci-dessus conserve les résultats et SHA de leur période d'exécution. Pour éviter de les présenter comme des validations du HEAD courant, les résultats récents sont consignés séparément :

- HEAD vérifié : `16fa27b73d09447a29f6baf2dfe3f81a28d5c024` sur `feature/pre-playstore-hardening`.
- Workflow GitHub Actions #51134405308 : **PASS**.
- Harness SQLite / Dynamic Forms : **PASS**.
- Build MAUI Android Release : **PASS**.
- Contrôle de la cible Android API 36 : **PASS**.
- Contrôles négatifs du gate de publication (package placeholder, API obsolète, signature absente) : **PASS**.
- Le harness déclare 117 scénarios dans son catalogue à ce HEAD. Le nombre de scénarios déclarés ne doit pas être confondu avec le détail des assertions exécutées ; le statut du workflow confirme l'exécution réussie du harness.
- Aucune validation sur appareil Android réel n'est déduite du build CI.
- Aucun APK de distribution n'a été préparé ni livré dans le cadre de ce lot.
- La restauration complète reste non implémentée et doit rester un critère bloquant avant toute promesse de restauration utilisateur.

## Suivi du durcissement Play Store — branche dédiée

Photographie vérifiée le 23 décembre 2026 sur la branche `feature/pre-playstore-hardening`, commit `75dbb3ec44909a3f62a02756ed4f46889bc4eb71`. Cette section complète les résultats historiques ci-dessus sans les réinterpréter comme des validations du HEAD.

| Contrôle | État vérifié |
|---|---|
| Harness SQLite et formulaires dynamiques | PASS — 124 scénarios, 0 échec, workflow #51358486000 |
| Build MAUI Android Release (.NET 10) | PASS — workflow #51358486000 |
| Garde API Android | PASS — API 36 minimum contrôlée |
| Garde-fous de configuration Play Store | PASS — tests négatifs pour identifiant provisoire, API obsolète, signature absente, clé Maps factice et version invalide |
| Contrôle d’intégrité des archives de sauvegarde | Présent — structure ZIP/JSON, références relationnelles, pièces jointes référencées et flux de pièces jointes vérifiés avant publication |
| Limites des pièces jointes | Présentes — 512 Mio par entrée et 1 Gio cumulés |
| Restauration complète | Toujours indisponible; l’API refuse explicitement la restauration |
| Validation sur émulateur/appareil | À réaliser dans Visual Studio; non prouvée par la CI |

La CI confirme la compilation et les régressions automatisées, pas le comportement sur appareil ni l’acceptation d’une version par Play Console. L’identifiant Android définitif, la configuration de signature, la clé Google Maps restreinte et la configuration de la piste de tests internes restent des prérequis de mise en service. Aucune restauration complète n’est annoncée comme disponible.


## Mise à jour de référence — audit global (31 décembre 2026)

Cette section décrit le code sur la branche \`feature/pre-playstore-hardening\`, SHA \`05ab2a4\`. Les sections précédentes sont des photographies historiques de leurs SHA et ne doivent pas être interprétées comme l'état actuel.

| Élément | État observé |
|---|---|
| Harness SQLite / Dynamic Forms — workflow #52899932460 | **PASS** sur le SHA \`05ab2a4\` |
| Build MAUI Android Release — workflow #52899932460 | **IN_PROGRESS** au moment de la rédaction |
| Migration SQLite | Version 12 ; ajout de \`SourceFieldDefinitionId\` |
| Identité des champs | IDs locaux stables et provenance canonique inter-template ; aucun matching par libellé/type/ordre |
| Libellés | Vides et dupliqués acceptés ; null invalide dans les contrats non-nullables |
| Propagation multi-générations | Provenance conservée lors de la publication d'un template privé et des clones successifs |
| Valeur de champ retiré | Propagation refusée sans suppression |
| Changement de type avec valeur | Propagation refusée sans conversion explicite |
| Ancien clone sans provenance | Refus fermé ; aucun rapprochement par libellé |
| Agenda | BlockDefinitionId projeté ; cadenas de groupe lié à l'ID stable |
| Dirty tracking Agenda | Capture des cellules dynamiques prioritaire sur les propriétés legacy ; à valider runtime |
| Service Locator dans Views | Retiré des pages Agenda ; factory \`Func<ClientEditPage>\` injectée depuis la composition racine |
| Compilation XAML stricte | Non activée ; reste à traiter |
| Performance de l'éditeur | BindableLayout encore utilisé pour les listes dynamiques ; prototype CollectionView non validé |
| Accessibilité | Descriptions sémantiques et vérification TalkBack/Voice Access incomplètes |
| Runtime Android | **NOT RUN / non validé** |
| APK de distribution | Non produit par ce workflow |
| Restauration complète | Toujours indisponible ; reste bloquante avant toute promesse de restauration utilisateur |

### Corrections intégrées dans ce lot

1. Provenance canonique propagée dans les DTO Application, le catalogue, les repositories de création/clonage/publication et la distribution.
2. Champs autonomes inclus dans le transfert de provenance.
3. Tests de libellés vides/dupliqués, de propagation sur plusieurs générations, de sélection de contacts, de refus de suppression de valeurs et de refus de changement de type.
4. Dirty tracking et identité stable des blocs de l'historique agenda.
5. Service Locator retiré des pages Agenda au profit d'une factory injectée.
6. Documentation de décision, objectifs UX, consignes agents et audit performance réalignés sur les règles actuelles.

### Décision sur les tests

Le harness SQLite et le build Android Release sont verts sur le SHA de code `05ab2a4`. La prochaine validation est la passe tactile Android, qui doit vérifier les parcours de contact et rendez-vous, les locks, l'annulation, la navigation, le drag/drop, l'auto-scroll et la reprise après erreur.


## Validation continue — 31 décembre 2026, mise à jour

**Branche :** `feature/pre-playstore-hardening`  
**HEAD :** `e9ad26cd522953f20aaa57fa86b39f2ef9bf4461`  
**Workflow :** [#52917281512](https://github.com/Ataraxys/ultimatemanager/actions/runs/52917281512)

| Contrôle | Résultat |
|---|---|
| SQLite and dynamic forms regression harness | **PASS** |
| MAUI Android Release build | **PASS** |
| Verrouillage groupé piloté par BlockDefinitionId | Implémenté ; assertion dédiée incluse dans le harness |
| Choix de page avec titres dupliqués | Résolution indexée, indépendante du titre |
| Collage d'un champ vers un bloc | Résolution de destination indexée |
| Tests tactiles sur Android | **NOT RUN** |
| APK installable livré | Non produit par ce workflow |

Le harness a d'abord détecté une assertion devenue incohérente avec le verrouillage groupé. Cette assertion a été corrigée et le workflow complet a ensuite réussi sur le HEAD indiqué. Les résultats des SHA antérieurs restent historiques et ne remplacent pas cette validation.

La réussite CI n'autorise pas encore à déclarer l'éditeur validé sur appareil. Les parcours de déverrouillage, modification, annulation, sauvegarde, navigation, réouverture et drag-and-drop doivent encore être vérifiés au runtime Android avant d'ouvrir les tests manuels utilisateur.


## État courant après ré-audit — 31 décembre 2026

- HEAD vérifié : 24ef4d641835bac0ffd2109fb901379a3133f523.
- Workflow #52920975927 : 158 scénarios PASS, 0 FAIL ; Android Release PASS, 0 warning, 0 error.
- Identité/provenance : migrations v12/v13, SourceFieldDefinitionId et SystemRole présents ; sauvegardes complètes conservent la provenance et les rôles.
- Propagation : aperçu et contrôles transactionnels présents.
- P0 UX : commit structurel déclenché sur Unfocused ; mutations structurelles immédiates depuis le mode contenu ; autosave approuvé mais non implémenté ; sortie AgendaHistory sans garde dirty ; pièce jointe persistée hors session.
- P1 : verrouillage de groupe Contact non atomique ; cibles 44/43/40 dp ; format 24 h non forcé ; sauvegardes ZIP complètes répétées ; MapProvider couplé à Shell/Views ; clés étrangères SQLite non activées.
- Performance : BindableLayout encore utilisé dans les zones défilantes de l'éditeur ; prototype CollectionView et profilage appareil non réalisés.
- Restauration complète indisponible ; ne pas présenter l'export ZIP comme une restauration.
- Tests tactiles, TalkBack, Voice Access, grandes polices et performances Android : NOT RUN.
- Référence détaillée : docs/02-roadmap/ULTIMATEMANAGER_GLOBAL_AUDIT_2026-12-31.md, section 11.
