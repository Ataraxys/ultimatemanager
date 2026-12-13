---
applyTo: "src/**/*.cs,**/MauiProgram.cs,*.csproj,*.slnx"
---

# Architecture et frontières de couches

- Lire `docs/01-architecture/ARCHITECTURE.md` et `ARCHITECTURE_TARGET.md` avant tout déplacement de responsabilité.
- Distinguer systématiquement architecture actuelle, migration en cours et cible future.
- Dépendances autorisées : Domain sans dépendance technique ; Application -> Domain ; Infrastructure -> Application/Domain ; MAUI/Presentation -> Application et composition Infrastructure dans le root.
- Application définit des ports métier et DTOs neutres. Les types MAUI, SQLite, HTTP, fichiers physiques et détails du fournisseur restent dans leurs adaptateurs.
- Ne pas déplacer un fichier monolithique tel quel si son contrat expose encore des modèles de persistance ou de présentation.
- Avant modification d'un contrat : inventorier toutes les implémentations, tous les appelants, l'enregistrement DI et les tests/harness. Adapter les tests sans réintroduire l'ancien couplage dans le code de production.
- Ne pas introduire une abstraction générique au seul motif qu'un backend pourrait exister ; concevoir des ports métier étroits.
- Ne pas créer de projet ou de couche supplémentaire sans bénéfice démontré.
- Toute décision transversale doit être consignée dans `DECISIONS.md`.
