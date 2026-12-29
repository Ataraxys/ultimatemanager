---
applyTo: "**/*Tests/**/*.cs,**/*.Tests.cs,**/test/**/*.cs"
---

## Tests de conservation des libellés dynamiques
- Toute modification des champs dynamiques doit vérifier qu'aucun champ ne perd son libellé et qu'aucun champ vide n'est créé silencieusement.
- Couvrir au minimum : création depuis palette, validation du nom, renommage, autosauvegarde, fermeture/réouverture, réorganisation, duplication/copie, application d'un template et sauvegarde/restauration lorsque ces parcours sont concernés.
- Tester séparément le libellé (métadonnée de définition) et la valeur du champ (donnée du contact).
- Ajouter un scénario pour une ancienne définition au libellé vide : fallback d'affichage déterministe, absence de perte de données et correction explicite.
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
