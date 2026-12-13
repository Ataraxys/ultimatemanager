---
applyTo: "Tests/**/*.cs,**/*Tests/**/*.cs,**/*.Tests/**/*.cs"
---

# Règles de test

- Vérifier le projet de test et ses mécanismes réels avant de nommer un framework ou d'affirmer une couverture.
- Le projet `Tests/SQLiteCoordinatorHarness` est un harness exécutable, pas automatiquement une suite xUnit/NUnit/MSTest.
- Tester les contrats Application avec des doubles/fakes fidèles ; tester les adaptateurs SQLite avec des bases temporaires et le coordinateur partagé du scénario.
- Ne pas réintroduire dans les ViewModels de production une dépendance historique uniquement pour faciliter les tests.
- Tester explicitement l'isolation Workspace, les transactions, annulations, erreurs, concurrence, idempotence et reprises selon le périmètre.
- Couvrir les migrations sur une base représentative des données existantes et vérifier les valeurs avant/après.
- Tester séparément la structure des templates et les valeurs des fiches, y compris les IDs stables et le remapping des identifiants de brouillon.
- Ne jamais utiliser la vraie base utilisateur ni des données client réelles.
- Distinguer analyse statique, compilation, harness, tests unitaires, tests d'intégration et test manuel sur appareil.
- Une compilation verte ne prouve pas la conformité fonctionnelle. Un harness qui ne compile pas signifie que ses scénarios ne se sont pas exécutés.
- Pour chaque contrôle : PASS / FAIL / BLOCKED / NOT RUN, commande exacte, résultat et preuve.
- Ne jamais réduire/supprimer une assertion pour obtenir un résultat vert.
