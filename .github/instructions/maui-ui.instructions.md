---
applyTo: "**/*.xaml,**/Views/**/*.cs,**/ViewModels/**/*.cs,**/MauiProgram.cs"
---

## Identité et libellés des formulaires dynamiques
- Référencer chaque bloc et champ exclusivement par son ID stable (Guid), jamais par son nom/libellé.
- Les noms/libellés sont des métadonnées d'affichage facultatives : chaîne vide, espaces ou doublons sont autorisés. Ne pas forcer de nom, bloquer l'ajout ou injecter un fallback générique.
- Distinguer Annuler (null) de Confirmer avec une chaîne vide ; seul null annule l'ajout.
- View déverrouillé et Edit doivent utiliser les mêmes types, objets et règles d'ajout ; tester les deux parcours.
- Ne pas confondre le libellé du champ (métadonnée de structure) et sa valeur (contenu propre au contact). Les valeurs sont liées par FieldId, pas par libellé.
- Vérifier la conservation des IDs et des libellés, y compris vides/dupliqués, après autosauvegarde, navigation, rechargement, réorganisation et changement de template.
- L'éditeur doit proposer explicitement Bloc / Champ / Liste. Agenda est un type de Liste sélectionnable par l'utilisateur, jamais un champ ajouté automatiquement.
- L'ajout depuis un bloc déverrouillé réutilise exactement les mêmes menus, modèles et types que l'éditeur de structure ; pas de parcours ou modèle d'objet parallèle.
- Garder le menu de personnalisation simple et contextuel ; les options doivent être compréhensibles au moment où elles sont utiles.

## Drag-and-drop et diagnostic runtime
- Pour tout crash ou blocage tactile, journaliser le début/fin du geste, les changements de cible, les opérations acceptées/refusées, le payload, les identifiants/types source-cible et les exceptions complètes avec stack trace.
- Encadrer les handlers async void et les callbacks de survol/entrée/sortie/nettoyage afin qu'une exception ne provoque pas un crash non diagnostiqué ; ne pas masquer l'erreur ni transformer silencieusement un échec en succès.
- Ne pas réécrire le drag-and-drop avant d'avoir identifié le point de crash. Ne pas ajouter de lourds traitements/layouts à chaque événement DragOver. Vérifier la CI/build Android avant de demander un test manuel.

# Règles d’interface .NET MAUI

- Respecter MVVM et injecter les dépendances par constructeur.
- Garder le code-behind limité à la présentation et à la navigation.
- Ne pas accéder directement à SQLite depuis les Views ou ViewModels.
- Séparer l’édition des données d’une fiche de l’édition de sa structure.
- Préserver un rendu cohérent entre affichage et édition, avec persistance temporaire puis Enregistrer/Annuler lorsque le parcours le demande.
- Isoler le fournisseur cartographique derrière `IMapProvider`; privilégier OpenStreetMap comme fournisseur initial.
- Prévoir des états de chargement, d’erreur et d’annulation sans bloquer inutilement l’interface.
