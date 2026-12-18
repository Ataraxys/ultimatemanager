# Dynamic Forms — conception Pages / champs autonomes / blocs facultatifs

## Statut
Audit du code existant et décision de conception préparatoire. Aucun changement de schéma ni de comportement utilisateur n'est introduit par ce document.

## Résultat de l'audit

Le moteur Dynamic Forms est déjà générique et dispose de contrats Application et d'adaptateurs SQLite dans Infrastructure. Il ne faut pas le réécrire.

### Modèle actuellement persisté

- `EntityTemplates` représente la structure d'un type d'entité.
- `BlockDefinitions` appartient à un template.
- `FieldDefinitions` appartient obligatoirement à un bloc via `BlockDefinitionId`.
- `EntityRecords` représente les données dynamiques d'une entité externe, avec WorkspaceId, ExternalEntityId et EntityType.
- `BlockInstances` matérialise les blocs d'un record.
- `FieldValues` stocke les valeurs par couple record / définition de champ. Les valeurs sont déjà indépendantes des instances de blocs.
- Les templates de blocs réutilisables sont séparés dans `BlockTemplates` et `BlockTemplateFields`.

### Limite centrale confirmée

Le modèle de définition impose aujourd'hui qu'un champ appartienne à un bloc : `FieldDefinitionRow.BlockDefinitionId` est obligatoire. Le modèle ne possède aucune entité Page ni aucun élément de contenu ordonné au niveau d'une page.

Le service d'édition et son ViewModel exposent donc une collection de blocs contenant chacun leurs champs. L'interface d'édition propose « Ajouter un bloc », puis « Ajouter un élément » dans ce bloc. Il n'existe pas de parcours natif pour ajouter un champ directement à la fiche.

### Points solides à conserver

- Les valeurs sont déjà persistées par `EntityRecordId + FieldDefinitionId`, ce qui permet d'ajouter des champs autonomes sans inventer un nouveau mécanisme de valeur.
- Les identifiants stables des définitions et les tests existants protègent la conservation des valeurs lors des renommages et changements de type.
- Les opérations de structure passent par le port Application `IDynamicFormStructureRepository`; SQLite reste dans Infrastructure.
- Les opérations sont Workspace-scoped et plusieurs invariants EntityType / Template sont déjà testés.
- Les sauvegardes complètes sérialisent explicitement les tables de définitions, records, instances et valeurs. Toute nouvelle table devra être ajoutée aux snapshots et archives avant d'être considérée comme prise en charge.
- Les templates réutilisables et la propagation de templates sont déjà des parcours sensibles : ils doivent cloner les nouvelles pages et leurs éléments, en remappant les IDs sans perdre les valeurs.

## Décisions de conception

### 1. Vocabulaire métier

- **Dossier / Record** : instance dynamique rattachée à une entité métier (Contact aujourd'hui).
- **Template** : structure réutilisable applicable à un type d'entité.
- **Page** : section nommée d'un template, ordonnée dans le dossier.
- **Élément de page** : élément ordonné affiché dans une page ; il référence soit un champ autonome, soit un bloc.
- **Champ** : définition d'une donnée (libellé, type, options), avec une valeur par dossier.
- **Bloc** : regroupement facultatif de champs, lui-même placé dans une page.

### 2. Règle de composition

Une page contient une liste ordonnée d'éléments. Chaque élément est exactement l'un des deux types :
- champ autonome ;
- bloc.

Un bloc contient ses champs dans un ordre propre. Un champ autonome n'a pas de bloc parent. Un champ ne doit apparaître qu'une seule fois dans la structure d'un template.

Un template possède toujours au moins une page. Une page par défaut est créée pour les templates historiques lors de la migration.

### 3. Modèle de persistance cible

Introduire des lignes Infrastructure dédiées :
- `TemplatePages`: Id, TemplateId, Title, DisplayOrder.
- `TemplatePageItems`: Id, PageId, ItemType, FieldDefinitionId nullable, BlockDefinitionId nullable, DisplayOrder.

Faire évoluer `FieldDefinitions` afin que `BlockDefinitionId` puisse être NULL pour un champ autonome. La relation et l'ordre d'affichage des éléments de premier niveau sont portés par `TemplatePageItems`; l'ordre des champs à l'intérieur d'un bloc reste porté par `FieldDefinitions.DisplayOrder`.

Les définitions de blocs restent dans `BlockDefinitions`. Les valeurs restent dans `FieldValues`. Les identifiants historiques des champs, blocs, records et valeurs sont préservés.

Le premier incrément utilise une colonne JSON additive et le runner de migrations versionné. La migration est compatible avec les tables historiques et ne reconstruit pas les tables de champs.

### 4. Modèle Application

Les read models doivent représenter explicitement les pages et leurs éléments ordonnés, sans exposer de types SQLite ou MAUI. Les contrats Application doivent permettre :
- créer / renommer / supprimer / réordonner une page ;
- ajouter un champ autonome à une page ;
- ajouter un bloc à une page ;
- déplacer un champ autonome ou un bloc dans l'ordre de la page ;
- continuer à gérer les champs à l'intérieur d'un bloc ;
- charger et sauvegarder les valeurs d'un record sans dépendre de la présentation.

Les ViewModels ne doivent pas appeler les repositories Infrastructure.

### 5. Présentation MAUI

Le contenu des pages et des cartes reste défini en XAML. Les ViewModels fournissent des collections de pages et d'éléments. La navigation interne du dossier utilise une rangée horizontale d'onglets/segments en haut, avec un geste horizontal facultatif entre pages. Le swipe ne doit pas être ajouté à la navigation globale Contacts/Agenda dans la même livraison afin d'éviter les conflits de gestes.

Le bouton d'ajout doit proposer clairement « Champ » ou « Bloc ». Un champ autonome reçoit directement un libellé et un type, sans étape de création de bloc.

## Migration et compatibilité

La migration doit être additive, transactionnelle et idempotente :
1. ajouter la colonne `PageLayoutJson` avec une page « Général » pour chaque template existant ;
2. ajouter dans cette page une référence ordonnée vers chaque bloc existant ;
3. conserver les IDs et valeurs historiques ;
4. les prochaines étapes rendront le parent de bloc nullable pour autoriser les champs autonomes ;
5. les templates de blocs réutilisables restent utilisables ;
6. chaque nouveau template reçoit une page initiale par défaut.

Ne jamais reconstruire les IDs des définitions historiques pour les « faire rentrer » dans le nouveau modèle.

## Impacts obligatoires à couvrir

- Catalogue / read models de templates.
- Repositories de structure et de record.
- Services de compatibilité MAUI et ViewModels d'édition / consultation.
- Templates privés par Contact, clonage, propagation à tous ou à une sélection de contacts.
- Sauvegarde ZIP : snapshot SQLite, DTO d'archive, export/import éventuel. Le format existant est version 2 ; toute évolution de format doit être explicite et rétrocompatible.
- Suppression de champs / blocs / pages et nettoyage des valeurs sans supprimer les données d'un autre Workspace.
- Bootstrap des templates système.
- Harness de régression et build Android Release.

## Séquence d'implémentation recommandée

1. **Fondation données** : migration versionnée + lignes Page/PageItem + tests de migration des templates historiques.
2. **Contrats et repositories** : read models ordonnés, CRUD de pages et placement des éléments, invariants Workspace/Template.
3. **Valeurs autonomes** : lecture/écriture des champs directs et tests de round-trip après redémarrage.
4. **Templates et sauvegardes** : clonage, propagation, bootstrap et archives.
5. **UI XAML** : éditeur et consultation multi-pages, ajout direct de champs ou de blocs.
6. **Navigation tactile** : swipe interne aux pages, seulement après validation de la navigation tap.
7. **Validation** : harness complet, CI Android Release et essai sur appareil.

## Risques à ne pas masquer

- Les migrations SQLite ne doivent pas supposer qu'une colonne NOT NULL peut être rendue nullable par un simple ALTER TABLE ; une reconstruction contrôlée de la table peut être nécessaire selon SQLite-net.
- Les sauvegardes existantes doivent continuer à être lisibles. Ajouter des tables à la base sans les inclure dans les snapshots créerait des sauvegardes incomplètes.
- Les templates clonés/propagés sont un risque de perte de données si les identifiants de champs ou les valeurs ne sont pas remappés de façon cohérente.
- Les gestes de swipe peuvent interférer avec les ScrollView, CollectionView et le drawer Shell ; le swipe est donc une étape UI séparée.

## Hors périmètre de cette fondation

Groupes, activités, chat, collaboration multi-utilisateur, synchronisation cloud et navigation gestuelle globale. Le moteur de dossiers doit être générique sans lancer ces modules maintenant.
