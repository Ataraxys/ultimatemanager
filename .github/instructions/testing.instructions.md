---
applyTo: "**/*Tests/**/*.cs,**/*.Tests.cs,**/test/**/*.cs"
---

## Tests d'identité et de libellés dynamiques
- Vérifier que chaque bloc/champ est relié par son ID stable, jamais par son nom/libellé.
- Couvrir les libellés vides, composés d'espaces et dupliqués ; aucun ne doit empêcher la création ni provoquer de collision.
- Tester View déverrouillé et Edit avec les mêmes types et objets : ajout sans saisie de libellé, sauvegarde, navigation/rechargement et conservation de la valeur par FieldId.
- Couvrir réorganisation, duplication/copie, application de template et sauvegarde/restauration en vérifiant les relations par ID.
- Tester séparément le libellé (métadonnée facultative) et la valeur du champ (donnée du contact).
- Pour les crashes tactiles, les tests automatisés et la compilation ne remplacent pas la validation Android runtime ; attendre une CI verte avant de solliciter un test manuel utilisateur.

# Règles de test

- Tester les invariants métier et les cas d’utilisation sans dépendre de MAUI lorsque cela n’est pas nécessaire.
- Tester explicitement l’isolation entre Workspaces.
- Couvrir les migrations sur une base représentative des données existantes.
- Vérifier les transactions, annulations, erreurs et reprises après échec.
- Tester séparément la structure des templates et les valeurs des fiches.
- Ajouter un scénario de non-régression pour chaque perte de données potentielle identifiée dans `docs/01-architecture/ARCHITECTURE.md` et `docs/01-architecture/DATABASE_DESIGN.md`.
- Pour la Mission 1, reporter séparément les tests passants, échouants et bloqués dans `docs/03-missions/01-sqlite-security/TEST_PLAN.md` et `IMPLEMENTATION_REPORT.md`.
- Ne pas considérer une simple compilation comme une preuve de conformité fonctionnelle.
