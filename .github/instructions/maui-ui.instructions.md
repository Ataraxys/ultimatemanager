---
applyTo: "**/*.xaml,**/Views/**/*.cs,**/ViewModels/**/*.cs,**/MauiProgram.cs"
---

## Libellés et éditeur de formulaires dynamiques
- Un champ dynamique affiché à l'utilisateur doit toujours avoir un libellé non vide et stable. Ne jamais présenter un champ anonyme ou créer un champ sans nom en comptant sur une édition ultérieure.
- À la création, préremplir le libellé depuis le type choisi ou demander un nom ; empêcher la validation si le libellé est vide/blanc.
- Ne pas confondre le libellé du champ (métadonnée de structure) et sa valeur (contenu propre au contact). Le rendu et les bindings doivent lire la bonne propriété.
- Vérifier que le libellé reste visible et identique en consultation, édition, après autosauvegarde, navigation, rechargement, réorganisation et changement de template.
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
