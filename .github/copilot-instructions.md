# UltimateManager — Instructions globales Copilot

Ces règles s'appliquent à toute intervention dans ce dépôt. En cas de contradiction, appliquer cet ordre : demande explicite actuelle de l'utilisateur, décisions établies dans `docs/01-architecture/DECISIONS.md`, état vérifié du code, cible dans `ARCHITECTURE_TARGET.md`, puis roadmap. Signaler toute contradiction documentaire au lieu de choisir silencieusement.

## 1. Objectif produit et réalité technique
- UltimateManager est une application professionnelle de gestion, extensible, local-first, utilisable hors ligne, avec une trajectoire vers plusieurs utilisateurs et Workspaces.
- Stack actuelle : .NET MAUI .NET 10, SQLite local, MVVM. Les projets Domain, Application et Infrastructure existent et sont utilisés, mais l'extraction est incomplète. Le projet MAUI reste encore l'hôte de composition et contient des Views, ViewModels et services historiques.
- Ne jamais présenter le backend, l'API, l'authentification multi-utilisateur, la synchronisation, les groupes ou les activités comme déjà implémentés sans preuve dans le code.
- Les documents de référence sont : `docs/01-architecture/ARCHITECTURE.md`, `ARCHITECTURE_TARGET.md`, `DECISIONS.md`, `DOMAIN_MODEL.md`, `docs/02-roadmap/ARCHITECTURE-ISOLATION-PLAN.md`, `IMPLEMENTATION_STATUS.md` et `ROADMAP.md`.

## 2. Architecture et dépendances
- Domain contient les entités, agrégats, Value Objects et invariants métier purs. Aucune dépendance MAUI, SQLite, HTTP, fichier ou fournisseur technique.
- Application porte les cas d'utilisation, contrats/ports et DTOs neutres. Aucun type SQLite, `SQLiteConnection`, `DbContext`, `HttpClient` ou modèle de View dans ses contrats.
- Infrastructure implémente les ports via des adaptateurs distincts (SQLite local, API distante future, fichiers, etc.) et contient les modèles de persistance/mappings.
- Presentation/MAUI orchestre l'affichage et appelle Application ; aucun accès direct SQLite depuis Views/ViewModels, aucun choix de fournisseur dans les ViewModels.
- L'hôte MAUI est le composition root et sélectionne les adaptateurs via DI. Ne pas ajouter de service locator `App.Services`.
- Ne pas créer de couche, projet, abstraction, repository générique, coordinator ou factory sans responsabilité et bénéfice démontrés.
- Même logique métier et mêmes contrats neutres pour les adaptateurs locaux/distants ; ne pas créer deux implémentations métier divergentes.

## 3. Local-first et futur backend
- Les Contacts doivent pouvoir fonctionner en local SQLite sans compte ni backend.
- Un futur Workspace partagé sera servi par une API authentifiée ; le mobile ne se connectera jamais directement à la base SQL serveur.
- Les contrats Application restent indépendants du transport et du fournisseur. Les adaptateurs SQLite et HTTP sont remplaçables et choisis par la composition/portée du Workspace, pas par l'UI.
- Prévoir des identifiants stables et une liaison explicite entre identités locales et distantes. Ne jamais supposer qu'un Guid SQLite local est une identité serveur.
- Les groupes collaboratifs nécessiteront un backend comme autorité pour les groupes, membres, rôles et permissions. La décision « groupes personnels locaux en plus des groupes partagés » reste ouverte : ne pas implémenter ni documenter cette variante comme validée avant arbitrage.
- Ne pas implémenter maintenant backend, synchronisation, outbox ou conflits sans mission et règles métier explicites. Le design doit seulement éviter de les rendre impossibles.
- Le serveur sera seul autoritaire pour permissions et mutations des ressources partagées ; un cache local ne constitue jamais une frontière de sécurité.

## 4. Modules métier
- Les Contacts et DynamicForms restent indépendants des Groupes/Activités.
- Modèle conceptuel cible : `Activity -> Groups -> GroupContactMembers` (association dédiée entre groupe et identité de contact). Un Contact ne porte pas de collection de GroupIds ; DynamicForms ne connaît pas les appartenances.
- Le module Groupes/Activités sera isolé dans chaque couche. Son schéma et ses règles détaillées restent non implémentés et soumis aux décisions produit.
- Les structures dynamiques (templates, blocs, champs, records, valeurs) doivent être séparées proprement. Ne pas confondre définition/template, instance et valeurs.
- Pour les champs dynamiques, le réglage « obligatoire/facultatif » a été retiré de l'UX et de la validation. Conserver les données/propriétés historiques nécessaires à la compatibilité tant qu'une migration versionnée n'est pas validée.

## 5. Règles produit et UX
- « Modifier » édite le contenu d'une fiche ; le bouton crayon « ✎ » édite sa structure/template. Ne pas fusionner ces parcours.
- La structure affichée d'une fiche doit provenir du template associé au record du contact ; ne pas injecter des blocs statiques parallèles.
- Préserver les données, le brouillon, Enregistrer/Annuler, les identifiants stables et les valeurs lors des changements de structure.
- Cartographie : vérifier le fournisseur réellement enregistré dans DI et le code avant de le nommer. Le code actuel utilise Google ; OpenStreetMap est une préférence cible documentée, pas une preuve que le fournisseur est déjà basculé. Ne changer de fournisseur que dans une mission explicite.
- Respecter les décisions produit documentées ; si une règle manque, poser une question ciblée plutôt que l'inventer.

## 6. Qualité, données et sécurité
- Toute opération Workspace-scoped doit vérifier le Workspace côté service/serveur, pas seulement dans l'interface.
- Opérations multi-écritures atomiques : transaction appropriée, contrôles d'intégrité et gestion des erreurs.
- Pas de colonne SQL par champ personnalisé ni de fiche complète dans un JSON unique. Distinguer valeurs (`ValueJson`) et configuration (champ de configuration réellement utilisé ; ne pas prétendre que `ConfigJson` existe si le code utilise encore `OptionsJson`).
- Toute migration doit être versionnée, additive/rétrocompatible autant que possible, testée sur copie représentative, idempotente et accompagnée d'une stratégie de sauvegarde/reprise/rollback.
- Ne jamais utiliser la vraie base ou les données réelles de l'utilisateur pour tester. Ne jamais masquer une erreur par un catch générique.
- Vérifier appelants, DI, schéma, formats de sauvegarde, données historiques, annulation, répétition, concurrence et régression selon le risque.

## 7. Travail des agents et Git
- Travailler uniquement sur le périmètre et la branche explicitement autorisés par la mission. Pour le chantier actuel d'isolation : `refactor/architecture-foundation`.
- Ne jamais modifier `develop`, merger la PR #9 ou changer de branche pour ce chantier sans autorisation explicite.
- Les agents peuvent modifier les fichiers de code et de documentation autorisés dans leur workspace. Ils ne doivent pas exécuter d'opérations Git (checkout, branch, commit, push, merge, rebase, reset, cherry-pick, force-push) ni modifier les PR sans autorisation explicite.
- Ne pas modifier simultanément les mêmes fichiers avec plusieurs agents. Un agent responsable par périmètre ; coordonner les contrats avant de répartir UI et données.
- Lire `docs/ai-handoff/AGENT_PROTOCOL.md` et `SESSION_STATE.md` avant une mission non triviale. Traiter les anciennes missions datées comme historiques, jamais comme autorisations actuelles.

## 8. Vérification et restitution obligatoire
- Ne jamais annoncer une mission terminée sur la seule base d'une compilation. Vérifier les critères fonctionnels et les tests pertinents.
- Distinguer PASS, FAIL, BLOCKED et NOT RUN. Un test non exécuté n'est jamais PASS ; un harness ne prouve pas à lui seul le comportement réel sur appareil.
- Si l'environnement ne permet pas de lancer les commandes, fournir les commandes exactes et marquer NOT RUN.
- À la fin de chaque mission, fournir dans la réponse finale un rapport copiable : statut, objectif/périmètre, faits vérifiés, fichiers créés/modifiés/supprimés, décisions, tests et résultats/preuves, build, risques/blocages, travail non réalisé, branche et SHA si vérifiables, prochaines étapes.
- Enregistrer aussi une copie du rapport dans `docs/ai-handoff/inbox/` avec un nom unique daté si la mission l'autorise et que le workspace permet de modifier ce fichier. Ne jamais inventer un SHA ou prétendre qu'un rapport a été publié/commité.
- Toute décision architecturale durable doit être reportée dans `docs/01-architecture/DECISIONS.md` et les documents impactés.


## 9. Exécution autonome de bout en bout (prioritaire pour les missions d'implémentation)
- L'agent principal `.github/agents/ultimatemanager-orchestrator.agent.md` est un agent d'exécution, pas un simple routeur. Pour une demande « exécute le plan complet », il doit modifier le code, lancer les validations disponibles, corriger les échecs et enchaîner les phases autorisées sans demander « continue » entre chaque phase.
- Ne jamais répondre uniquement par un plan lorsqu'une implémentation est explicitement demandée. Le plan est préparé en interne puis exécuté.
- Ne pas déléguer par défaut et ne pas attendre un agent spécialiste. L'orchestrateur reste responsable du résultat et exécute lui-même si aucune délégation effective n'est disponible.
- Priorité au code, aux tests et aux builds. La documentation et les rapports viennent après le travail technique ; aucune tranche ne doit être uniquement documentaire tant qu'un travail technique autorisé reste faisable.
- Après chaque tranche : lancer les tests ciblés, corriger les erreurs sans supprimer/affaiblir les assertions, relancer, puis poursuivre.
- Un test NOT RUN n'est jamais PASS. Si terminal/SDK indisponible, poursuivre le travail sûr et identifier exactement les validations impossibles.
- Le plan d'isolation complet couvre A à E. Ne pas s'arrêter à la fin de A si B à E sont réalisables dans la même mission.
- Les Groupes ne sont pas inclus dans une autorisation implicite : après A à E, préparer le cadrage et demander uniquement les décisions produit réellement ouvertes avant toute implémentation.
- Les agents ne font pas d'opérations Git (commit/push/merge/changement de branche) sans autorisation explicite. Ne jamais modifier `develop` ni merger PR #9.
