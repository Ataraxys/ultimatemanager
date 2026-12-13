---
applyTo: "**/*.xaml,**/Views/**/*.cs,**/ViewModels/**/*.cs,**/MauiProgram.cs"
---

# Règles d'interface .NET MAUI

- Respecter MVVM et privilégier l'injection des dépendances par constructeur.
- Garder le code-behind limité à la présentation et à la navigation.
- Aucun accès SQLite direct depuis Views/ViewModels ; aucun choix d'adaptateur local/distant dans l'interface.
- Séparer l'édition du contenu d'une fiche de l'édition de sa structure : « Modifier » = contenu ; « ✎ » = structure/template.
- Préserver un rendu cohérent entre consultation et édition, avec brouillon puis Enregistrer/Annuler lorsque le parcours le demande.
- La structure affichée provient du template réellement associé au record du contact, sans blocs statiques parallèles.
- Ne pas sauvegarder, quitter le mode édition ou naviguer prématurément lors d'une modale ou d'une sélection cartographique.
- Vérifier le fournisseur réellement enregistré dans DI : le code actuel utilise Google ; OpenStreetMap est une préférence cible, pas le fournisseur actuellement branché. Ne pas changer de fournisseur sans mission explicite.
- Prévoir états de chargement, erreur, vide, annulation et désactivation sans bloquer inutilement l'interface.
- Préserver la saisie lors des changements d'état, template, modale et annulation.
