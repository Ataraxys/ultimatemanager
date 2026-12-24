# Objets Liste alimentés par une source — conception

## Objectif

Un objet Liste est un objet métier préconfiguré, construit sur un moteur générique. Le client choisit un objet compréhensible (par exemple « Historique agenda »), et non un mécanisme technique abstrait.

Un objet Liste est associé à :
- une source de données ;
- des critères qui sélectionnent les occurrences ;
- un modèle de fiche, instancié une fois par occurrence correspondante ;
- un modèle d'affichage, qui définit les colonnes visibles dans la liste ;
- une liaison stable entre chaque fiche générée et son occurrence source.

Le moteur doit pouvoir accueillir d'autres sources que l'Agenda sans modifier le composant Liste.

## Distinction des modèles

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

Le projet possède déjà un moteur de fiches dynamiques (EntityTemplate, FieldDefinition, EntityRecord, FieldValue) et un Agenda autonome (Meeting). Le nouveau mécanisme doit réutiliser ces fondations quand elles conviennent, sans détourner le type Dropdown : le champ actuellement nommé « Liste » dans la palette est une liste déroulante de valeurs, pas une Liste alimentée par une source.

Avant toute migration, il faudra vérifier les modèles et usages de l'objet Liste mentionné dans l'interface existante. Ne pas remplacer ni supprimer une fonctionnalité existante sur la seule base du nom.

## Découpage d'implémentation recommandé

1. Identifier précisément le type d'objet Liste déjà présent et son mécanisme de réplication de structure.
2. Introduire les définitions de modèle métier, modèle de fiche, modèle d'affichage, critères et liaison source, avec migration SQLite et isolation Workspace.
3. Définir les contrats génériques de source et implémenter Agenda comme premier fournisseur.
4. Fournir « Historique agenda » avec le modèle de fiche et les colonnes par défaut décrits ci-dessus.
5. Implémenter la synchronisation idempotente et les règles de conservation des données personnalisées.
6. Ajouter l'affichage et l'ouverture de la fiche générée depuis la liste.
7. Ajouter les tests de migration, isolation Workspace, unicité, synchronisation et conservation des champs personnalisés.

## Hors périmètre de la première livraison

- Autres fournisseurs que l'Agenda.
- Envoi automatique de messages.
- Synchronisation bidirectionnelle des champs personnalisés.
- Suppression automatique des fiches enrichies.
