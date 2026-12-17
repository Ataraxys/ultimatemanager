# Architecture — UltimateManager

## Statut

La migration vers une Clean Architecture modulaire est engagée et partiellement validée. Cette branche stabilise l'application locale avant l'introduction des groupes et de la collaboration. Les projets séparés matérialisent déjà plusieurs frontières réelles, mais l'hôte MAUI conserve encore des modèles, ViewModels, façades et adaptateurs de compatibilité.

## Architecture réellement présente

### Domain — `src/UltimateManager.Domain`

- Contient les Value Objects et les premières entités métier extraites, notamment Contact et Meeting.
- Porte les règles métier indépendantes de l'interface et de la persistance.
- Ne référence ni MAUI, ni SQLite, ni les modèles de présentation.

### Application — `src/UltimateManager.Application`

- Référence uniquement Domain.
- Définit les ports de persistance, de contexte et d'initialisation nécessaires aux cas d'utilisation et à l'hôte applicatif, dont `IContactSchemaInitializer` et `IContactDynamicFormBootstrapper`.
- Contient notamment les contrats Contact, Workspace, sauvegarde et Dynamic Forms.
- Contient des cas d'utilisation tels que `SaveContactDetails`, `CreateContactWithDraft`, `EnsurePrivateContactTemplate`, `SaveReusableContactTemplate` et `ApplyReusableContactTemplate`.
- Vérifie les invariants applicatifs, dont l'appartenance au Workspace actif, avant de déléguer les opérations transactionnelles aux ports.

### Infrastructure — `src/UltimateManager.Infrastructure`

- Référence Application et Domain, sans dépendance au projet MAUI.
- Implémente les ports avec les adaptateurs SQLite.
- Contient les modèles de persistance distincts des entités Domain, le coordinateur SQLite, le contexte Workspace, les repositories et les migrations versionnées.
- Centralise les migrations dans un catalogue ordonné et un runner transactionnel partagé par les services Contact et Dynamic Forms. Les migrations inconnues ou non contiguës sont refusées.
- Porte les opérations transactionnelles de persistance et les garanties d'isolation Workspace.

### Hôte MAUI — `UltimateManager.csproj`

L'hôte MAUI reste temporairement responsable de la composition DI dans `MauiProgram.cs`, de la navigation, des Views, des ViewModels et de plusieurs modèles historiques.

Il contient aussi des façades de compatibilité qui adaptent les anciens modèles de présentation aux contrats Application. Par exemple :

- `SqliteClientRepository` mappe le modèle MAUI `Client` vers l'entité Domain `Contact` et délègue les accès au port `IContactRepository`.
- `SqliteClientService` orchestre les opérations Contact et la sauvegarde automatique ; il dépend du port Application `IContactSchemaInitializer`, implémenté par `SqliteContactSchemaInitializer` dans Infrastructure, plutôt que de connaître directement le mécanisme de migration SQLite.
- `SqliteClientDetailsPersistenceService` délègue la sauvegarde à `SaveContactDetails`.
- `SqliteClientDynamicFormOperations` adapte encore les modèles historiques MAUI aux contrats Application pour les opérations spécifiques Contacts.
- `SqliteClientDynamicFormInitializer` orchestre le démarrage des formulaires dynamiques via le port Application `IContactDynamicFormBootstrapper`, implémenté par Infrastructure ; le détail du bootstrap SQLite reste hors de l'hôte.
- `SqliteDynamicFormService` expose le moteur générique aux consommateurs MAUI tout en déléguant les opérations de persistance aux repositories Infrastructure ; son initialisation utilise le même `IContactSchemaInitializer` singleton que `SqliteClientService`.

Ces façades sont transitoires : elles ne doivent pas devenir le lieu où réintroduire des règles métier ou du SQL.

### Frontière Dynamic Forms — état détaillé

Le moteur générique possède déjà des contrats Application indépendants de MAUI :

- `IDynamicFormTemplateCatalog` et ses read models `DynamicFormTemplate*` ;
- `IDynamicFormTemplateRepository` ;
- `IDynamicFormStructureRepository` ;
- `IDynamicFormBlockTemplateRepository` ;
- `IDynamicFormRecordRepository` et le read model `DynamicFormRecord`.

Les adaptateurs Infrastructure implémentent ces ports. Les services `SqliteDynamicFormQueryService`, `SqliteDynamicFormTemplateService`, `SqliteDynamicFormStructureService` et `SqliteDynamicFormRecordService` réalisent ensuite le mapping vers les anciens modèles consommés par les écrans.

Le schéma SQLite global est initialisé par un seul service singleton partagé : cela évite que les façades Contact et Dynamic Forms construisent chacune leur propre runner de migrations. Le bootstrap des données système reste séparé et idempotent via `IContactDynamicFormBootstrapper`.

La dette architecturale restante est donc principalement dans le contrat de présentation : `IDynamicFormService` et `IClientDynamicFormService` sont encore déclarés dans le projet MAUI et exposent `TemplateDefinition`, `EntityRecordModel`, `BlockDefinition` et d'autres modèles historiques. Plusieurs ViewModels consomment ces contrats.

Le fichier `Models/DynamicForms/DynamicFormModels.cs` mélange également des lignes de persistance historiques annotées SQLite et des agrégats utilisés par la présentation. Il ne faut pas déplacer ce fichier en bloc vers Application ou Infrastructure : ses responsabilités doivent d'abord être séparées et chaque usage réel vérifié.

La sauvegarde complète utilise désormais des DTO d'archive explicites (`BackupArchive*`) dans l'hôte MAUI pour les sections dynamiques du ZIP. Ces types n'ont pas d'attributs SQLite et reproduisent les propriétés historiques, y compris les valeurs numériques de `FieldType`. `CompleteBackupService` ne désérialise donc plus ces sections dans les modèles MAUI annotés SQLite. Le harness vérifie la désérialisation des sections avec les DTO dédiés et le filtrage Workspace. Les noms des entrées ZIP, la version de format 2, les noms JSON et le schéma SQLite restent inchangés. Les anciens modèles demeurent nécessaires ailleurs dans l'interface et ne sont pas supprimés. La restauration complète restant désactivée, aucune nouvelle capacité de restauration ne doit être déduite de ce travail.

Ordre de migration retenu :

1. inventorier les consommateurs des contrats et modèles historiques ;
2. distinguer les modèles de présentation des anciennes lignes SQLite ;
3. faire consommer aux ViewModels des contrats de présentation explicites, sans exposer de repositories ;
4. isoler les lignes de persistance historiques et supprimer uniquement celles dont l'usage et la compatibilité sont démontrés ;
5. envisager un projet Presentation seulement si la séparation obtenue correspond à une vraie frontière de dépendances.

Aucun changement de schéma SQLite ni création de module métier n'est requis pour cette étape.

## Flux de dépendances

Le graphe de références des projets est le suivant :

```text
UltimateManager (hôte MAUI / composition)
    ├──> Application
    └──> Infrastructure

Infrastructure ──> Application ──> Domain
       └────────────────────────> Domain
```

La présentation consomme les contrats et cas d'utilisation Application. Seul l'hôte de composition connaît les implémentations concrètes Infrastructure.

Règles à préserver :

- Domain ne dépend ni de MAUI, ni de SQLite, ni de HTTP.
- Application dépend de Domain et définit des ports métier étroits.
- Infrastructure implémente les ports et confine les détails SQLite/fichiers/HTTP.
- Les contrats Application n'exposent aucun modèle SQLite ou MAUI.
- Les ViewModels ne doivent pas accéder directement aux repositories Infrastructure.
- La composition des implémentations est centralisée dans l'hôte.
- Les modules Contacts, Groups, Agenda et futurs modules ne doivent pas dépendre directement les uns des autres.
- Le moteur Dynamic Forms fournit des mécanismes génériques ; il ne porte pas les règles métier des modules.

Un test de frontière architecturale dans le harness vérifie les références des projets et recherche plusieurs dépendances interdites dans les sources Domain, Application et Infrastructure. Ce garde-fou est utile mais ne remplace pas à terme des tests d'architecture dédiés plus complets.

## Principes de conception

- **Local-first** : SQLite reste la source opérationnelle locale ; l'application doit fonctionner hors ligne.
- **Workspace** : toutes les lectures et écritures d'une entité Workspace-scoped sont filtrées par le contexte actif.
- **Transactions** : une opération multi-table atomique possède sa transaction dans l'adaptateur Infrastructure concerné.
- **Compatibilité** : une migration de schéma doit être testée depuis une base historique représentative, être idempotente et préserver les données.
- **Métier** : les objets standards (Contact, Meeting, Task, Project, Document) restent spécialisés. Le moteur dynamique est réservé aux types réellement configurables.
- **Sauvegardes** : les snapshots complets doivent être cohérents, Workspace-scoped et restaurables de manière sûre avant d'activer le parcours de restauration.
- **Synchronisation** : aucune dépendance à une base distante directement depuis le mobile ; le futur mode connecté passera par une API et une couche de synchronisation dédiée.
- **Évolution** : ne pas commencer les modules collaboratifs tant que les frontières, migrations, sauvegardes et tests de régression de la fondation locale ne sont pas suffisamment solides.

## État et limites connues

- L'extraction Domain/Application/Infrastructure est réelle, mais la migration des entités métier et des opérations Contacts n'est pas terminée.
- Certains adaptateurs et mappings historiques restent dans le projet MAUI.
- La composition DI reste dans `MauiProgram.cs`.
- Presentation et App ne sont pas encore des projets séparés.
- Les contraintes de clés étrangères explicites, la suppression logique et les métadonnées de synchronisation restent à traiter.
- La restauration complète est actuellement désactivée/refusée de manière sûre ; ne pas la présenter comme opérationnelle.
- Les tests unitaires avec framework standard et les tests d'intégration organisés par adaptateur restent à structurer.
- Le build Android Release est automatisé dans GitHub Actions. Le build iOS et la validation sur appareil Android réel restent à faire.

## Prochaines extractions

1. Terminer l'audit des responsabilités SQLite et des migrations historiques.
2. Extraire progressivement les adaptateurs et mappings encore hébergés dans MAUI, sans casser les modèles historiques ni modifier le schéma par inadvertance.
3. Déplacer les cas d'utilisation restants vers Application et migrer les ViewModels pour qu'ils consomment des contrats/cas d'utilisation plutôt que les services SQLite concrets.
4. Clarifier la séparation Presentation et l'hôte App, puis déplacer la composition DI dans le bon projet de démarrage.
5. Compléter les tests unitaires, d'intégration, d'architecture et les validations Android/iOS.
6. Seulement après validation des fondations, concevoir et implémenter Groups comme module métier indépendant, avec appartenance Workspace explicite.

## Références

- [Architecture cible](ARCHITECTURE_TARGET.md)
- [État d'implémentation](../02-roadmap/IMPLEMENTATION_STATUS.md)
- [Modèle de domaine](DOMAIN_MODEL.md)
- [Conception SQLite](DATABASE_DESIGN.md)
- [Décisions](DECISIONS.md)
