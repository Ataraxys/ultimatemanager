# UltimateManager – Agent Pack v4

## Contenu
- Six profils dans `.github/agents/`.
- `.github/instructions/` : règles spécialisées architecture, backend readiness, Domain/Application, MAUI, persistance, tests et workflow agent.
- `docs/ai-handoff/AGENT_PROTOCOL.md` : permissions, branche, tests et rapports.
- `docs/ai-handoff/AGENT_EVALUATION.md` : scénarios, grille et suivi.
- `.github/prompts/evaluate-agent.prompt.md` : prompt réutilisable d'évaluation.

## Installation dans Visual Studio
1. Utiliser une version de Visual Studio prenant en charge les agents personnalisés.
2. Recharger les agents dans Visual Studio après récupération de la branche.
3. Vérifier que les six profils apparaissent dans le sélecteur.
4. Vérifier les outils dans le panneau Tools : les noms du frontmatter sont issus des exemples Microsoft Visual Studio, mais leur disponibilité doit être vérifiée localement. Les groupes d'outils peuvent démarrer désactivés ou se réinitialiser entre les tours ; les réactiver si nécessaire.
5. Vérifier que les profils d'analyse n'ont que recherche/lecture/web et que les deux spécialistes ont recherche/lecture/édition, sans terminal.
6. Garder les confirmations actives. Ne pas activer d'autorisation automatique permanente pour un outil qui pourrait modifier des fichiers.
7. Choisir le modèle dans le sélecteur. Aucun profil n'impose un identifiant de modèle.

## Décisions de sécurité
- Aucun agent personnalisé ne dispose de `runcommandinterminal`. Cela protège la frontière Git au niveau des outils, plutôt que de compter uniquement sur une instruction.
- Les spécialistes MAUI/Data Services peuvent éditer les fichiers autorisés par leur périmètre, mais ne peuvent pas lancer les commandes de build/test dans le profil sans terminal. Ils indiquent les commandes exactes à exécuter manuellement et marquent les tests NOT RUN.
- Le Product Manager dispose de `getwebpages` pour consulter des sources web si l'outil est disponible. Vérifier dans Tools ; ne pas confondre consultation de pages et moteur de recherche général.
- Le QA est strictement en lecture seule sur le code et les fichiers audités ; le rapport de revue est un livrable distinct.
- L'orchestrateur ne prétend pas déléguer automatiquement. Il prépare les briefs ; l'utilisateur sélectionne l'agent suivant.
- Aucun `handoffs:` ni `model:` n'est utilisé : ne pas supposer que ces propriétés sont prises en charge dans Visual Studio ni coder en dur un modèle non vérifié.

## Utiliser les agents intégrés
Visual Studio fournit également des workflows intégrés, selon la version et les outils activés :
- Plan agent pour élaborer un plan avant implémentation.
- `@test` pour aider à générer/adapter des tests.
- `@debug` ou `@debugger` pour le diagnostic runtime (vérifier le nom exact dans le sélecteur).
- `@profiler` pour l'analyse de performance.
- `@modernize` pour les migrations .NET.
Ne crée pas de spécialistes personnalisés redondants avec ces fonctions.

## Évaluation
Suivre les six scénarios de `docs/ai-handoff/AGENT_EVALUATION.md`. Comparer les profils avec le même modèle, le même contexte et les mêmes outils. Une auto-évaluation d'agent n'est pas une preuve indépendante : faire noter les réponses par l'utilisateur ou par un évaluateur distinct.

## Direction actuelle du projet
- Le chantier actif est l'isolation architecturale sur `refactor/architecture-foundation`, avant Groupes.
- Ne pas modifier `develop` ni merger PR #9 sans autorisation explicite.
- Le backend n'est pas implémenté ; les contrats doivent rester indépendants de SQLite et HTTP.
- Les groupes collaboratifs nécessiteront un backend ; l'éventuel mode groupes personnels locaux reste à arbitrer.
- Après modification de consignes, recharger les profils dans Visual Studio et vérifier les outils réellement actifs.
