# Roadmap — UltimateManager

> Audit global du 31/12/2026 : voir [ULTIMATEMANAGER_GLOBAL_AUDIT_2026-12-31.md](ULTIMATEMANAGER_GLOBAL_AUDIT_2026-12-31.md). Les priorités de stabilisation, les écarts UX/architecture et les validations restantes y sont centralisés.

## Statut

Roadmap cible fondée sur l’audit architectural. Les éléments ci-dessous ne sont pas tous implémentés.

## Priorités

### 1. Sécurisation SQLite, migrations et sauvegardes

Mission associée : [Mission 1 — Sécurisation SQLite](../03-missions/01-sqlite-security/PLAN.md).

- centraliser la connexion ;
- garantir une initialisation unique ;
- sérialiser les écritures et définir la propriété des transactions ;
- versionner les migrations ;
- définir une politique de conservation avant toute suppression ;
- restaurer SQLite et les pièces jointes par une stratégie temporaire et réversible ;
- distinguer les tests passants, échouants et bloqués ;
- rendre l’infrastructure de tests exécutable sans dépendre de l’interface MAUI.

### 2. Isolation des données par Workspace

Mission associée : [Mission 2 — Isolation Workspace](../03-missions/02-workspace-isolation/README.md).

- vérifier toutes les lectures et écritures, y compris relations et suppressions ;
- renforcer les tests d'isolation entre Workspaces ;
- adapter imports et exports ;
- préparer le contexte d'exécution qui portera l'identité et les permissions.

### 3. Stabilisation de l’édition des contacts et templates

Mission associée : [Mission 3 — Formulaires dynamiques](../03-missions/03-dynamic-forms/README.md).

- séparer contenu et structure ;
- conserver les valeurs lors d’un changement de structure ;
- garantir Enregistrer/Annuler ;
- réserver la gestion des templates au parcours approprié.

### 4. Séparation progressive des couches

- conserver les composants SQLite Contacts déjà isolés (initialisation, repository, suppression et sauvegarde) comme étape transitoire dans l'hôte MAUI ;
- extraire d'abord les modèles métier Contact et Meeting vers Domain, sans attribut SQLite ni propriétés d'affichage ;
- créer les modèles de lignes SQLite dédiés dans Infrastructure en préservant strictement tables, colonnes, clés et valeurs historiques ;
- introduire les ports spécialisés `IClientRepository` et `IMeetingRepository` dans Application, sans types SQLite dans leurs signatures ;
- migrer les adaptateurs SQLite vers Infrastructure et vérifier leur mapping par tests sur des bases historiques ;
- conserver des façades de compatibilité pour ne pas déplacer simultanément les ViewModels et la persistance ;
- introduire ensuite les cas d'utilisation Application et migrer les ViewModels ;
- extraire Presentation et clarifier la composition MAUI ;
- mettre en place des tests unitaires et d'intégration par adaptateur.

**Garde-fou :** ne pas déplacer un repository dans Infrastructure tant que ses modèles dépendent du projet MAUI. Ne pas renommer `Clients` en `Contacts` dans cette migration de couches.

### 5. Évolution du moteur d’objets dynamiques

- introduire des types d'objets déclarés et validés ;
- versionner les structures et templates ;
- séparer configuration, définition et valeurs ;
- conserver les agrégats spécialisés hors du moteur dynamique.

### 6. Relations entre objets

- définir les relations métier typées ;
- tester les règles Workspace et les droits sur les deux extrémités ;
- éviter les références polymorphes non validées et les suppressions en cascade implicites.

### 7. Identité et accès collaboratif

- distinguer Contact externe et Utilisateur authentifié ;
- introduire les adhésions à un Workspace ;
- définir les rôles et permissions au niveau Workspace ;
- préparer invitations, révocation et audit ;
- ne jamais déduire un droit d'accès de la seule présence d'un Contact dans les données.

### 8. Groupes — noyau métier

Conception : [Groupes et collaboration](../01-architecture/GROUP_COLLABORATION_DESIGN.md).

- groupes rattachés à un Workspace ;
- adhésions typées (utilisateur interne ou contact externe) ;
- rôles, statuts, invitations et règles d'accès ;
- journal d'activité métier ;
- tests d'isolation et d'autorisation avant les fonctionnalités collaboratives.

### 9. Modules collaboratifs

- **Tasks** : tâches de groupe, affectations, échéances, statuts, commentaires et historique ;
- **Discussions** : conversations, participants, messages persistés, pagination et marqueurs de lecture ;
- **Documents** : fichiers partagés et liens vers groupes/tâches/conversations ;
- **Calendar/Events** : événements et participants ;
- **Activity** : projection des événements, sans remplacer les données sources.

Ces modules restent indépendants et communiquent par des contrats Application et des relations métier explicites. Le chat persistant est livré avant le temps réel ; le transport temps réel et les notifications viennent ensuite.

### 10. API et synchronisation multi-utilisateur

- API authentifiée, permissions vérifiées côté serveur ;
- outbox/change log idempotent ;
- versions, suppressions logiques et reprise après interruption ;
- stratégies de conflits distinctes pour messages, tâches, adhésions et documents ;
- partage multi-utilisateur uniquement après définition de ces garanties.

## Règle de progression

Aucune étape de collaboration ou de synchronisation ne doit contourner les garanties de conservation, d’isolation, d’autorisation et de migration. La conception des groupes est anticipée maintenant, mais leur implémentation commence seulement lorsque le socle d'identité, de Workspace et de persistance est fiable.

## Objectifs UX validés

L'audit UX validé est suivi dans [Objectifs produit — Audit UX validé](UX_PRODUCT_OBJECTIVES.md). Ces objectifs sont prioritaires pour les parcours utilisateur et doivent être exécutés selon leurs critères d'acceptation. Un objectif ne peut être déclaré terminé sans preuves de tests sur le commit concerné. La gouvernance des audits validés décrite dans ce document s'applique à toute la roadmap.


## Recommandations officielles UX et ingénierie — plan d'exécution

Le détail et les références sont maintenus dans [Recommandations officielles UX et ingénierie](OFFICIAL_UX_ENGINEERING_RECOMMENDATIONS.md). L'ordre ci-dessous est une feuille de route, pas une affirmation d'implémentation.

1. **Stabilisation des interactions de l'éditeur (P0)** : interaction moderne « lift → hover → place », carte entière flottante, placeholder/gap animé, validation stricte des cibles, auto-scroll contrôlé, retour animé en cas d'annulation et alternative accessible « Déplacer vers… ».
2. **Fiabilité des données et feedback (P0)** : autosave confirmé, reprise après échec, conservation des brouillons, aperçu de propagation des templates et tests de non-régression.
3. **Simplification de l'éditeur (P0)** : ajout Bloc / Champ / Liste, Agenda comme liste, propriétés contextuelles, aperçu fidèle et historique Annuler/Rétablir complet.
4. **Adaptation responsive et accessibilité (P1)** : classes de largeur, liste/détail sur grands écrans si utile, navigation clavier, sémantique TalkBack, contraste et tailles tactiles.
5. **Performance mesurée (P1)** : virtualisation des longues collections, bindings compilés, mesures de démarrage, recherche, fiche, autosave, mémoire et fluidité sur appareil réel.
6. **Productivité avancée (P2)** : doublons, actions en masse, recherche globale, timeline et accueil personnalisable.

Les lots P2 ne sont pas des prérequis à la première livraison Android. Chaque lot nécessite des critères d'acceptation et des preuves de test sur le commit concerné.
