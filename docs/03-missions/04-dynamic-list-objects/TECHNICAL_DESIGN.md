# Objets Liste alimentés par une source — conception

## Objectif

Un objet Liste est un objet métier préconfiguré, construit sur un moteur générique. Le client choisit un objet compréhensible (par exemple « Historique agenda »), et non un mécanisme technique abstrait.

Le modèle Liste est un composant générique de premier niveau, réutilisable par plusieurs fonctionnalités. Il définit une collection d'objets-fiches, leur structure et leur présentation. Une liste peut être alimentée manuellement ou par une source de données.

Un objet Liste est associé à :
- une source de données ;
- des critères qui sélectionnent les occurrences ;
- un modèle de fiche, instancié une fois par occurrence correspondante ;
- un modèle d'affichage, qui définit les colonnes visibles dans la liste ;
- une liaison stable entre chaque fiche générée et son occurrence source.

Le moteur doit pouvoir accueillir d'autres sources que l'Agenda sans modifier le composant Liste.

## Distinction des modèles

### Réutilisation par les champs Liste déroulante

Le champ « Liste déroulante » ne doit pas devenir un mécanisme concurrent. Il pourra référencer un objet Liste comme catalogue d'options : chaque élément de la liste fournit une option, et la valeur sélectionnée conserve une référence stable à l'élément (plutôt qu'une simple copie du libellé). Le champ pourra aussi conserver son mode actuel à options statiques pour assurer la compatibilité des formulaires existants.

Ainsi, le même moteur de définition, de stockage, de lecture et de sélection des éléments est réutilisable :
- liste alimentée par une source : génère et affiche des fiches par occurrence ;
- liste statique : contient des éléments définis manuellement ;
- liste déroulante : présente les éléments d'une liste comme options sélectionnables.

La vue déroulante et la vue tabulaire sont deux présentations/consommateurs du même modèle de liste, pas deux structures de données différentes.

### Modèle métier proposé au client

Exemple : « Historique agenda ».

Il regroupe et préconfigure la source, les critères initiaux, le modèle de fiche et le modèle d'affichage. Son nom et sa description sont orientés métier.

### Modèle de fiche par occurrence

Il définit les champs disponibles dans la fiche détaillée créée pour chaque occurrence source. Il distingue :
- les champs alimentés par la source et synchronisés ;
- les champs personnalisables saisis dans UltimateManager et conservés lors des synchronisations.

### Modèle d'affichage de la liste

Il définit les colonnes affichées pour parcourir les fiches : champ lié, libellé, ordre, visibilité et éventuellement tri par défaut. Il ne doit pas être confondu avec la structure de la fiche détaillée.

## Premier modèle métier : Historique agenda

### Source et critères initiaux

- Source : Agenda.
- Contexte : contact auquel l'objet Liste est attaché.
- Critère initial : l'identifiant du contact de l'occurrence Agenda correspond à l'identifiant du contact porteur de la Liste.
- Les rendez-vous annulés sont exclus par défaut, mais ce critère doit être modifiable.
- Les rendez-vous passés et futurs sont inclus par défaut.

Le lien au contact est contextuel : il ne doit pas être codé en dur dans le fournisseur Agenda. Le critère doit être une configuration explicite du modèle métier.

### Modèle de fiche par défaut

| Champ | Origine | Règle |
|---|---|---|
| Client | Source Agenda / contact lié | Alimenté automatiquement, synchronisé |
| Date du rendez-vous | Agenda.StartAt | Alimenté automatiquement, synchronisé |
| Heure de début | Agenda.StartAt | Alimenté automatiquement, synchronisé |
| Heure de fin | Agenda.EndAt | Alimenté automatiquement, synchronisé |
| Objet | Agenda.Title | Alimenté automatiquement, synchronisé |
| Statut | Agenda.Status | Alimenté automatiquement, synchronisé |
| Lieu | Agenda.MeetingAddress / Location | Alimenté automatiquement, synchronisé |
| Compte rendu | Fiche personnalisée | Saisie libre, conservée |
| Commentaires | Fiche personnalisée | Saisie libre, conservée |
| Documents | Fiche personnalisée | Pièces jointes, conservées |
| URL | Fiche personnalisée | Saisie libre, conservée |

Les champs de source sont identifiés comme tels dans la définition. Une synchronisation ne doit jamais écraser les champs personnalisés. Les champs source peuvent être actualisés depuis l'occurrence Agenda.

### Modèle d'affichage de la liste par défaut

Colonnes visibles, dans cet ordre :
1. Client
2. Date
3. Heure
4. Objet
5. Statut

Le compte rendu, les commentaires, documents et URL restent disponibles dans la fiche détaillée, sans encombrer l'affichage initial. Le client pourra ensuite personnaliser les colonnes.

Tri initial : date du rendez-vous décroissante (les plus récents en premier). Le tri doit être modifiable.

## Identité, création et synchronisation des fiches

Chaque fiche générée conserve une référence stable à :
- l'espace de travail ;
- l'objet Liste installé ;
- la source de données ;
- l'identifiant de l'occurrence source.

Une contrainte d'unicité doit empêcher la création de plusieurs fiches pour la même occurrence dans le même objet Liste.

Comportement attendu :
- une occurrence qui satisfait les critères crée une fiche si elle n'existe pas ;
- une occurrence déjà liée met à jour les champs synchronisés de sa fiche ;
- une occurrence qui ne satisfait plus les critères ne doit pas provoquer une suppression silencieuse de la fiche enrichie : elle doit être marquée comme hors critères / inactive, avec une règle de visibilité explicite ;
- la suppression de l'occurrence source doit être traitée comme une perte de source, sans supprimer les notes et documents personnalisés ;
- une fiche enrichie ne doit jamais être recréée en doublon lors d'une nouvelle synchronisation.

Les règles de suppression, d'archivage et de visibilité devront être exposées dans la configuration du modèle métier, avec une politique sûre par défaut : conserver la fiche personnalisée et signaler que la source n'est plus disponible.

## Contrats génériques à prévoir

- IListDataSourceProvider : décrit une source et expose ses champs ainsi que la lecture des occurrences.
- ListDataSourceOccurrence : identifiant stable, type de source et valeurs typées de l'occurrence.
- ListObjectDefinition : configuration du modèle métier proposé au client.
- ListCriteriaDefinition : critères de sélection configurables, avec opérateurs validés selon le type de champ.
- ListOccurrenceRecordLink : lien unique entre une occurrence source et la fiche générée.
- ListRecordTemplate : référence au modèle dynamique utilisé pour construire chaque fiche.
- ListDisplayDefinition / ListDisplayColumn : colonnes, ordre, visibilité et tri.

Les fournisseurs de données ne doivent pas dépendre de l'interface MAUI. Le fournisseur Agenda adaptera les rendez-vous existants ; il ne dupliquera pas l'Agenda ni ne créera un second système de rendez-vous.

## Intégration à l'existant et précautions

Le projet possède déjà un moteur de fiches dynamiques (EntityTemplate, FieldDefinition, EntityRecord, FieldValue) et un Agenda autonome (Meeting). Le nouveau mécanisme doit réutiliser ces fondations quand elles conviennent. Le type Dropdown actuel doit rester rétrocompatible, puis évoluer pour pouvoir référencer une définition de Liste. Il ne faut pas assimiler l'objet Liste au type Dropdown : le premier est le modèle de données générique, le second est une présentation/interaction de sélection qui peut consommer ce modèle.

Avant toute migration, il faudra vérifier les modèles et usages de l'objet Liste mentionné dans l'interface existante. Ne pas remplacer ni supprimer une fonctionnalité existante sur la seule base du nom.

## Découpage d'implémentation recommandé

1. Introduire le modèle Liste générique (définition, fiche/élément, modèle de fiche, modèle d'affichage, source facultative, critères et liaisons), avec migration SQLite et isolation Workspace.
2. Préserver les listes déroulantes statiques existantes et permettre ensuite à un Dropdown de référencer une Liste comme catalogue d'options.
3. Définir les contrats génériques de source et implémenter Agenda comme premier fournisseur.
4. Fournir « Historique agenda » avec le modèle de fiche et les colonnes par défaut décrits ci-dessus.
5. Implémenter la synchronisation idempotente et les règles de conservation des données personnalisées.
6. Ajouter l'affichage et l'ouverture de la fiche générée depuis la liste.
7. Ajouter les tests de migration, isolation Workspace, unicité, synchronisation, sélection Dropdown et conservation des champs personnalisés.

## Hors périmètre de la première livraison

- Autres fournisseurs que l'Agenda.
- Envoi automatique de messages.
- Synchronisation bidirectionnelle des champs personnalisés.
- Suppression automatique des fiches enrichies.


## Implementation status (feature branch)

The first Agenda-backed implementation is now present on `feature/pre-playstore-hardening`:

- Workspace-scoped SQLite persistence for list definitions, saved list templates, and source-occurrence links.
- Stable source-to-record mapping and partial synchronization: only source-mapped fields are refreshed; user-entered fields are retained.
- Agenda provider with contact context, cancelled/past/future criteria, optional date bounds, and missing-source detection.
- On-demand default `Historique agenda` list, with one shared `ListItem` record template and one list instance per contact.
- Contact-detail entry point and history screen for configured columns, editable custom fields, report/comments/URL, and document attachment.
- Display editor: add/remove columns, reorder them, mark supported fields as required, edit the record template, and save/apply reusable list templates.
- Complete backup format version 4 includes list definitions, saved templates, and source links; version 3 validation remains supported.

Not yet implemented:
- Dropdown fields reference saved reusable list templates, not a single contact-specific list instance. Each client resolves its own Agenda-backed list instance from the shared template and stores the stable generated record ID as the selected value. Legacy inline static dropdown options remain supported.
- The generic List engine remains an internal mechanism; it is not exposed as a generic object in the contact field palette. The concrete "Historique agenda" object is shown directly on every client details page, with a recent-entry preview and access to the full history.
- A general-purpose visual criteria builder and source selector for providers beyond Agenda.
- Manual list-item creation and additional source providers are not yet implemented; the current end-to-end list source is Agenda.
- Restore/import of the new list data; the existing backup system still does not implement restore.
- Android emulator/device validation of the new flows.
