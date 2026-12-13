# Conception SQLite — UltimateManager

## Statut

La conception actuelle est inventoriée à partir du code. Le schéma cible est une proposition de migration et n’est pas encore implémenté.

## Schéma actuel vérifié

Tables créées par `sqlite-net-pcl` :

- `Clients`
- `Workspaces`
- `EntityTemplates`
- `BlockDefinitions`
- `FieldDefinitions`
- `EntityRecords`
- `BlockInstances`
- `FieldValues`

Les relations sont exprimées par des Guid, sans clés étrangères déclarées.

Les colonnes dynamiques utilisent :

- `FieldDefinition.OptionsJson` pour certaines configurations ;
- `FieldValue.ValueJson` pour les valeurs.

## État et risques actuels (à distinguer des objectifs)

- Le coordinateur `SQLiteDatabaseCoordinator` / `ISqliteDatabase` centralise déjà une grande partie de l'accès, de l'initialisation, du verrouillage et des transactions ; toutes les responsabilités de schéma et migrations ne sont toutefois pas encore réunies dans un runner versionné.
- `SqliteDynamicFormSchemaInitializer` centralise une partie de l'initialisation DynamicForms, mais le versionnement/journalisation des migrations reste à terminer.
- Plusieurs opérations multi-écritures critiques utilisent déjà des transactions ; la couverture et l'atomicité doivent être vérifiées opération par opération.
- Les relations reposent encore largement sur des Guid et des contrôles applicatifs ; les contraintes SQL et l'unicité doivent être auditées avant toute modification.
- Le modèle `Client` possède un `WorkspaceId` et le service SQLite filtre les opérations par Workspace ; la couverture complète de l'isolation et des scénarios de non-régression reste partielle.
- La restauration complète est protégée/indisponible dans le parcours actuel tant que sa sûreté n'est pas garantie ; ne pas la décrire comme une restauration destructive active ni la réactiver sans stratégie vérifiée.
- Les formats de sauvegarde JSON historiques et archive ZIP coexistent encore.
- Une transaction SQLite ne rend pas atomiques les modifications SQLite et les fichiers physiques ; staging, journal et reprise restent nécessaires.
- Les suppressions métier exigent une politique de conservation et de désassociation, pas seulement une transaction.

## Schéma cible recommandé

Tables de collaboration :

- `Users`
- `Workspaces`
- `WorkspaceMembers`
- `Groups`
- `GroupUserMembers`
- `GroupContactMembers`
- `Roles`
- `Permissions`
- tables d’association de rôles et permissions.

Tables métier :

- `Contacts`
- `ContactAddresses`
- `ContactPhoneNumbers`
- tables spécialisées pour tâches, projets, événements et documents si nécessaire.

Tables dynamiques :

- `ObjectDefinitions`
- `FieldDefinitions`
- `ObjectRecords`
- `ObjectFieldValues`
- `ObjectRelations`
- `ObjectTemplates`
- `ObjectTemplateFields`
- `ObjectViews`

## Règles de persistance cible

- Identifiants Guid.
- `WorkspaceId` sur les entités Workspace-scoped.
- `CreatedAt`, `UpdatedAt`, `CreatedBy`, `UpdatedBy`, `Version` et `DeletedAt` pour les entités synchronisables.
- Unicité de `(RecordId, FieldDefinitionId)`.
- Migrations numérotées et journalisées.
- Transactions pour les opérations atomiques multi-tables.
- Une politique de conservation doit être définie avant toute suppression métier.
- Valeurs en `ValueJson`, configuration en `ConfigJson`.
- Pas de colonne par champ personnalisé ni de fiche complète dans un JSON unique.
- Les restaurations avec pièces jointes utilisent un staging temporaire, un journal de reprise et un nettoyage différé.

## Migration sans perte

1. Sauvegarder et copier la base.
2. Inventorier et vérifier les données orphelines.
3. Ajouter un gestionnaire de versions de schéma.
4. Centraliser la propriété des connexions et sérialiser les écritures.
5. Définir les règles de conservation avant les transactions destructives.
6. Mettre en place une restauration en deux phases pour SQLite et fichiers physiques.
7. Vérifier la couverture complète de l'isolation Workspace des contacts, imports, exports et sauvegardes ; le WorkspaceId existe déjà dans le modèle.
8. Ne pas renommer `Clients` en `Contacts` sans besoin produit/technique démontré et décision explicite.
9. Conserver les anciens records et valeurs lors des changements de template.
10. Introduire toute nouvelle table avec une migration et une couche de compatibilité testées.
11. Unifier les sauvegardes après validation des migrations et de la restauration.

## Références

- [Architecture](ARCHITECTURE.md)
- [Mission 1 — Plan](../03-missions/01-sqlite-security/PLAN.md)
- [Mission 1 — Tests](../03-missions/01-sqlite-security/TEST_PLAN.md)


## Groupes et activités — modèle conceptuel (non implémenté ; portée à arbitrer)

Le modèle conceptuel doit isoler les regroupements des données de contact. Le backend sera requis pour les groupes collaboratifs/partagés. L'existence supplémentaire de groupes personnels locaux SQLite reste à arbitrer ; ne pas créer de schéma local de groupes avant cette décision.

- `Activities` : `Id`, `WorkspaceId`, `Name`, dates de création/modification et métadonnées de cycle de vie.
- `Groups` : `Id`, `WorkspaceId`, `ActivityId`, `Name`, dates de création/modification et métadonnées de cycle de vie.
- `GroupContactMembers` : `Id`, `WorkspaceId`, `GroupId`, `ContactId`, date d'ajout et éventuellement ordre d'affichage.

Contraintes à prévoir :
- unicité de l'association `(GroupId, ContactId)` ;
- index sur `WorkspaceId`, `ActivityId`, `GroupId` et `ContactId` ;
- vérification que Activity, Group et Contact appartiennent au même Workspace ;
- suppression/archivage contrôlé, sans cascade destructive ;
- opérations multi-tables atomiques.

Ce schéma est une proposition et ne doit pas être créé avant validation des cardinalités et de la politique de suppression. Ne pas modifier la table `Clients` pour stocker une liste de groupes en JSON.
