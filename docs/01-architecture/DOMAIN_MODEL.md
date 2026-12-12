# Modèle de domaine — UltimateManager

## Statut

La première partie décrit les modèles effectivement observés. La seconde décrit la cible recommandée.

## Existant vérifié

Modèle métier fixe :

- `Client` dans `Models/Client.cs`.

Modèles dynamiques persistés :

- `Workspace`
- `EntityTemplate`
- `BlockDefinition`
- `FieldDefinition`
- `EntityRecord`
- `BlockInstance`
- `FieldValue`

Types de champs observés :

- texte court et long ;
- nombre ;
- date ;
- téléphone ;
- adresse ;
- coordonnées GPS ;
- email ;
- URL ;
- case à cocher ;
- liste déroulante ;
- commentaire ;
- document.

Le code contient des value objects pour adresse, téléphone, coordonnées, commentaire et document.

## Limites actuelles

- Aucun utilisateur, membre, groupe, rôle ou permission.
- Aucun objet relationnel générique.
- Aucune relation métier entre contacts.
- Aucun versionnement de définition.
- `EntityType` est une chaîne libre.
- `FieldDefinition.IsRequired` n’est pas appliqué par une validation métier centralisée.

## Modèle cible

### Collaboration

- `User`
- `Workspace`
- `WorkspaceMember`
- `Group`
- `GroupUserMember`
- `GroupContactMember`
- `Role`
- `Permission`

### Moteur dynamique

- `ObjectDefinition` : type d’objet configurable.
- `FieldDefinition` : champ d’une définition.
- `ObjectRecord` : instance d’un objet dynamique.
- `ObjectRelation` : relation entre instances.
- `ObjectTemplate` : structure initiale ou versionnée.
- `ObjectView` : configuration d’affichage.

### Objets standards

- `Contact`
- `Task`
- `Project`
- `Event`
- `Document`

## Principes de propriété

Toute entité Workspace-scoped doit porter son Workspace ou être atteignable par une relation contrôlée vers celui-ci.

Les champs personnalisés sont stockés dans des lignes séparées. Les valeurs personnelles sont séparées de la configuration de structure.

Les modifications de structure ne doivent pas détruire automatiquement les valeurs existantes.

Un `EntityTemplate` lié à un contact via `OwnerClientId` est privé et exclu du catalogue réutilisable. Un modèle réutilisable est publié explicitement. Les nouveaux contacts clonant un modèle ou utilisant la structure initiale reçoivent chacun leur propre template/record.

## Références

- [Architecture](ARCHITECTURE.md)
- [Conception SQLite](DATABASE_DESIGN.md)
- [Décisions](DECISIONS.md)


## Module Groupes et Activités — frontière métier à préserver

Ce module est prévu dans la cible, mais n'est pas encore implémenté dans le code ni dans SQLite.

- `Activity` représente un domaine d'activité fonctionnel de l'espace de travail (par exemple élevage, immobilier, association ou autre métier).
- `Group` représente un regroupement opérationnel de contacts et appartient à une seule `Activity`.
- Un contact peut appartenir à plusieurs groupes si le besoin métier le confirme ; la relation Contact–Group doit alors être une association dédiée, et non une liste d'identifiants sérialisée dans `Client`.
- Une activité peut contenir plusieurs groupes. Le groupe ne doit pas être confondu avec un rôle, une permission, un Workspace ou un template.
- Les groupes et activités sont Workspace-scoped. Les identifiants techniques restent des Guid et les noms/libellés ne sont jamais des clés.
- Les règles de suppression doivent traiter explicitement les contacts membres, les groupes et les activités ; aucune suppression en cascade implicite n'est autorisée.

La frontière logique visée est `Domain.Activities` et `Domain.Groups`, avec contrats de cas d'utilisation séparés dans `Application.Activities` et `Application.Groups`, puis adaptateurs de persistance dans `Infrastructure.Persistence`. Ces namespaces peuvent rester dans les trois projets existants : aucun projet .csproj supplémentaire n'est justifié à ce stade.

Avant la création du schéma, il faudra confirmer les règles de cardinalité, les opérations de déplacement d'un groupe entre activités, l'archivage, le partage et les droits d'accès.
