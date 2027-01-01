# AGENTS.md — UltimateManager

Ce fichier est le **contrat de travail commun** du dépôt pour Codex, ChatGPT, Copilot et tout agent qui sait lire AGENTS.md. Il reste volontairement compact. Ne duplique pas ces règles dans des fichiers spécialisés.

## 1. Sources de vérité

- **Règles agents :** ce fichier.
- **Vision produit et UX :** [docs/PROJECT.md](docs/PROJECT.md).
- **Architecture et décisions techniques :** [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
- **État livré, preuves et prochain lot :** [docs/STATUS.md](docs/STATUS.md).
- **Charte graphique et tokens de couleur :** [docs/DESIGN_SYSTEM.md](docs/DESIGN_SYSTEM.md) — source de vérité obligatoire pour toute UI, icône, palette, graphique et nouvel écran.
- **Configuration Google Maps :** [docs/GOOGLE_MAPS_API_KEY_SETUP.md](docs/GOOGLE_MAPS_API_KEY_SETUP.md), uniquement pour ce périmètre.

Lire ce fichier et STATUS au début de chaque session. Lire dans PROJECT/ARCHITECTURE uniquement les sections utiles au changement. Le code et les tests du HEAD courant déterminent l'état réel ; si la documentation est en retard, signaler puis corriger la source canonique dans le même lot.

Ordre de priorité : dernière consigne explicite du propriétaire > invariants de données/sécurité > décisions établies dans ARCHITECTURE/PROJECT > conventions de code. Ne jamais résoudre silencieusement une contradiction. Distinguer une décision établie, une cible non implémentée, une hypothèse et un fait vérifié.

## 2. Mission produit

UltimateManager est une application professionnelle .NET MAUI .NET 10, local-first et utilisable hors ligne, qui permet de gérer des contacts et des données métier personnalisables. La puissance de configuration doit rester simple à comprendre. Priorités : fiabilité des données, simplicité UX, rapidité perçue, accessibilité et évolution progressive. Ne pas gonfler le produit ni retarder les fondations par du refactoring théorique.

## 3. Invariants non négociables

### Identité et données
- L'identité de tout bloc, champ, liste, objet, élément et relation métier repose sur un ID stable/immuable (Guid/ID), jamais sur un libellé, nom, ordre, index, position ou texte affiché.
- Les libellés sont des métadonnées facultatives : vides, composés d'espaces, modifiables ou dupliqués. Ils ne bloquent jamais création, déplacement, sauvegarde, rechargement, copie ou application de template.
- Les valeurs sont reliées par ID de définition. Les transferts inter-template utilisent SourceFieldDefinitionId canonique. Ne jamais faire de matching par label/type/position. Si la provenance est ambiguë ou absente, échouer sans mutation ni perte.
- Les champs système utilisent des rôles/IDs sémantiques stables, jamais leur libellé.
- Toute donnée appartenant à un Workspace est filtrée et validée côté application/service/repository ; ne jamais faire confiance au WorkspaceId venant de l'UI.
- Préserver les données historiques. Toute évolution de schéma est migratoire, versionnée, testée sur des bases existantes et réversible lorsque possible. Toute opération multi-écritures métier est atomique.

### Produit et interaction
- Distinguer strictement édition des valeurs et édition de structure/template. Le mode contenu ne change pas la structure.
- Annuler restaure réellement l'état de référence et ne ferme pas l'écran, sauf demande explicite.
- Un seul contrat de source de vérité, dirty tracking, sauvegarde, erreur et rollback par session. Pas d'autosave et de sauvegarde explicite concurrents.
- L'éditeur propose explicitement **Bloc / Champ / Liste**. Agenda est un type de Liste sélectionné par l'utilisateur, jamais un champ ajouté automatiquement.
- Réutiliser les mêmes objets, menus et comportements dans les parcours équivalents.
- Cohérence graphique obligatoire : les onglets, zones de destination, sélecteurs de position, cartes et états interactifs équivalents réutilisent les mêmes composants/styles/tokens dans tous les écrans. Ne jamais laisser diverger dimensions, marges, rayons, couleurs, libellés ou états entre consultation et édition ; appliquer [docs/DESIGN_SYSTEM.md](docs/DESIGN_SYSTEM.md), section 10.
- Actions discrètes, interface sobre, cibles tactiles de 48 dp et parcours accessibles. Le déplacement structurel s'effectue uniquement par sélection de l'élément puis de sa destination ; aucun drag-and-drop natif ou simulé n'est utilisé.
- UltimateManager possède une identité graphique unique, joyeuse, multicolore et accessible ; aucune galerie de thèmes de marque sélectionnables. Chaque grande fonctionnalité utilise une couleur stable, les tags utilisent une palette indépendante de 10 couleurs réutilisables, et les couleurs d'état système restent séparées. Voir PROJECT.md pour la direction cible et les règles de contraste.
- Les rendez-vous utilisent un format horaire 24 h (HH:mm).

### Architecture
- Respecter les frontières réellement présentes : Domain indépendant de MAUI/SQLite ; Application porte cas d'usage et ports ; Infrastructure implémente persistance/intégrations ; MAUI compose DI, navigation et présentation.
- MVVM et injection par constructeur. Pas de service locator, pas d'accès SQLite depuis Views/ViewModels, code-behind limité à présentation/navigation.
- Ne pas introduire couche, interface, dépendance, framework ou abstraction sans responsabilité indépendante et bénéfice démontré.
- Ne pas réécrire un sous-système fonctionnel pour appliquer une architecture idéale. Préserver les comportements hors périmètre.

## 4. Méthode de travail obligatoire

**Règle de continuité et d'exécution :** chaque demande du propriétaire « continue » signifie poursuivre directement l'implémentation sur le dépôt et la branche de travail active. Réaliser à chaque passage le plus grand lot cohérent et vérifiable possible ; ne pas se limiter à des recommandations, plans ou audits lorsque le code peut être modifié. Avant et après chaque lot, vérifier les frontières d'architecture, les contrats, les appelants, les invariants de données, l'accessibilité et les régressions. Exécuter les validations disponibles, corriger les échecs causés par le lot, mettre à jour les sources documentaires canoniques et fournir un rapport distinguant clairement réalisé, testé et non vérifié. Ne demander une décision que si un blocage réel ou un choix produit irréversible l'exige.

1. Lire AGENTS.md et STATUS.md ; examiner les décisions pertinentes et les retours récents du propriétaire sur le même parcours.
2. Inspecter le HEAD, la branche, le diff, les appelants, les tests et les chemins complets avant toute modification.
3. Tracer le flux concerné de bout en bout : UI/binding → ViewModel → cas d'usage/service → repository/persistance → retour UI/navigation. Examiner les autres écrans qui réutilisent le contrat.
4. Identifier la cause racine. Séparer faits confirmés, risques déduits et éléments non vérifiés. Pour les sujets non triviaux, comparer les options et consulter d'abord les documentations officielles à jour.
5. Définir les transitions et critères d'acceptation observables : initial, changement, sauvegarde, succès, échec, annulation, navigation, rechargement et Workspace.
6. Corriger le problème complètement dans le périmètre : tous les appelants, bindings, ressources, tests et chemins concernés. Corriger les régressions révélées au lieu de seulement les documenter.
7. Relire le diff complet, rechercher les chemins concurrents/legacy et vérifier l'identité visuelle unique, les variantes d'apparence prises en charge, les erreurs, états vides/chargement, focus, accessibilité et conservation des données.
8. Exécuter les tests et builds pertinents. Vérifier la CI sur le SHA exact du code final. Récupérer les logs d'échec avant de diagnostiquer.
9. Mettre à jour uniquement la documentation canonique si une règle durable, une décision ou l'état courant change.

## 5. Tests et preuves

- Tests automatisés/harness, build, test émulateur et test sur appareil sont des preuves différentes.
- Ne jamais déclarer PASS un test non exécuté. Employer PASS / FAIL / BLOCKED / NOT RUN.
- Une compilation verte ne valide ni le comportement, ni les gestes, ni l'accessibilité, ni les performances runtime.
- Pour toute évolution de fiche/session : couvrir ouverture sans changement, dirty tracking, plusieurs blocs déverrouillés, sauvegarde, annulation, erreur/retry, navigation, réouverture et persistance.
- Pour les données : couvrir migrations depuis une base existante, rollback, Workspace croisé, valeurs absentes/ambiguës, IDs, labels vides/dupliqués, export et restauration si concernés.
- Ne demander aucun test manuel au propriétaire tant que les validations automatisées disponibles ne sont pas vertes. Ne jamais prétendre avoir testé sur appareil si ce n'est pas le cas.

## 6. Git et collaboration

- Branche de travail : `feature/pre-playstore-hardening`. Tous les audits, modifications et commits quotidiens sont réalisés sur cette branche. `develop` est uniquement la branche d'intégration : ne jamais y développer directement. Après validations automatisées réussies et revue du lot, proposer/intégrer les changements via une pull request vers `develop`. Ne pas créer de branche supplémentaire sans autorisation explicite.
- Garder un seul flux de travail cohérent. Éviter les commits intermédiaires qui déclenchent des CI concurrentes ; regrouper les changements logiques, valider, puis committer/pousser selon les autorisations disponibles.
- Un seul agent est propriétaire des écritures sur un même fichier à un instant donné. Les agents parallèles peuvent rechercher ou auditer ; répartir les modifications sur des fichiers disjoints et faire une revue d'intégration.
- Ne pas modifier/supprimer les données, secrets, clés, configurations de signature ou fichiers locaux. Ne jamais committer de secret.
- Pas de chantier Play Store ni de génération/signature d'APK par l'agent, sauf demande explicite. Le propriétaire gère l'APK signé dans Visual Studio.

## 7. Documentation — gouvernance stricte, sans prolifération

Les références permanentes sont README.md, AGENTS.md et les quatre documents canoniques : docs/PROJECT.md, docs/ARCHITECTURE.md, docs/STATUS.md et docs/GOOGLE_MAPS_API_KEY_SETUP.md. Aucun autre document Markdown de suivi ne doit être créé sans décision explicite du propriétaire.

### Choisir la bonne source
- Vision produit, exigences fonctionnelles et règles UX durables → PROJECT.md.
- Architecture réellement présente, frontières, contrats, décisions techniques durables et migrations → ARCHITECTURE.md.
- État livré, preuves exactes, validations, risques ouverts et prochaine priorité → STATUS.md.
- Configuration Google Maps uniquement → GOOGLE_MAPS_API_KEY_SETUP.md.
- Règles de collaboration, méthode et gouvernance documentaire → AGENTS.md.
- README reste une porte d'entrée courte : présentation, prérequis et liens vers les sources canoniques; ne pas en faire un journal de développement.

### Procédure obligatoire à chaque lot
1. Avant de modifier la documentation, relire la section concernée et vérifier le code/test au HEAD courant. Ne pas recopier une conclusion issue d'un ancien audit sans la revalider.
2. Identifier si l'information est durable (PROJECT/ARCHITECTURE) ou temporaire/opérationnelle (STATUS). Une règle ne doit avoir qu'une seule source canonique; les autres documents peuvent uniquement y renvoyer.
3. Mettre à jour le document existant le plus proche, dans sa section existante. Ne pas créer de fichier, dossier, journal, rapport de revue ou plan daté pour une tâche ponctuelle.
4. Dans STATUS, conserver uniquement le dernier état utile : SHA exact du code validé, workflow et résultats, validations non exécutées, risques actifs et prochain lot. Remplacer les anciens états devenus obsolètes au lieu d'empiler des comptes rendus.
5. Dans ARCHITECTURE, distinguer explicitement « présent et vérifié », « cible décidée » et « proposition ». Ajouter une décision seulement si elle change durablement un contrat, une frontière ou un invariant; documenter le pourquoi, les conséquences et les alternatives écartées.
6. Dans PROJECT, conserver des exigences observables et durables; ne pas y mettre l'état d'implémentation, les commits ou les détails de code.
7. Supprimer les documents devenus redondants, obsolètes ou hors gouvernance après avoir transféré les seules informations encore valides vers la source canonique. Vérifier et corriger leurs liens entrants avant suppression.
8. Relire les liens Markdown, les dates, les SHA et les statuts. Ne jamais présenter une recommandation, une compilation ou un commit comme une validation fonctionnelle.
9. Mettre à jour la documentation dans le même lot logique que le code, puis vérifier le diff final. Ne pas ajouter de compte rendu détaillé de session : le rapport final est dans la conversation.

Ne pas dupliquer une règle dans plusieurs fichiers. Les définitions d'agents ne contiennent que leur rôle spécialisé et renvoient à AGENTS.md. Conserver les détails historiques dans Git, pas dans les instructions chargées à chaque tâche.

## 8. Rapport final obligatoire

Répondre en français, avec un rapport copiable et concis :
- **Statut** : terminé / partiel / bloqué.
- **Cause racine et résultat** : ce qui était faux et ce qui a été corrigé.
- **Fichiers** : changements et raison.
- **Décisions** : uniquement les choix importants.
- **Preuves** : commandes, SHA, CI, tests PASS/FAIL/BLOCKED/NOT RUN.
- **Risques restants** : ce qui n'est pas validé.
- **Suite** : prochaine action utile.

Ne donne pas de pourcentage d'avancement sans critères de calcul explicites. Distingue toujours code implémenté, buildé, testé automatiquement et validé sur appareil.


## UX obligatoire — menus contextuels et identité visuelle

- L'identité visuelle des modules est globale et doit être appliquée à tous les écrans, y compris toutes les pages Agenda : Contact (bleu), Group (violet), Activity (corail), Agenda (turquoise), Documents (ocre), Statistics (rose). Utiliser les ressources sémantiques de Colors.xaml, jamais des couleurs littérales dans les vues.
- Les couleurs de feedback (Success, Warning, Danger, Information) et la palette indépendante des tags ne sont pas des couleurs de module et ne doivent pas être remplacées.
- Les actions de structure sont accessibles directement depuis des menus contextuels « … » en consultation. Ne pas imposer un mode global « édition de structure ». La modification du contenu reste indépendante et conserve son contrat brouillon/enregistrement/annulation.
- Déplacer doit permettre une destination dans la page courante ou dans une autre page, avec position avant/après/fin, selon les compatibilités du type. Ne jamais identifier un élément par son libellé.
- Contacts et Agenda partagent les mêmes composants et règles de menus, copie, déplacement et confirmation. Protéger les éléments système et préserver l'historique métier.
- Ne pas déclarer ce parcours livré tant que les actions sont réellement branchées, les tests passent et le build Android est validé.
## Règle UX — menu principal unique de structure

L'ajout et la suppression de structure font partie du même système contextuel que déplacer/copier. Depuis la consultation, le menu principal « … » de la page donne accès à Ajouter une page, Ajouter un bloc, Ajouter un champ autonome, et aux actions de page. Le menu « … » d'un bloc donne Ajouter un champ dans ce bloc, déplacer, copier, enregistrer comme modèle et supprimer si autorisé. Le menu « … » d'un champ ou objet donne les actions valides, dont supprimer si autorisé. Aucun bouton d'ajout ou de suppression structurelle ne doit dépendre d'un mode global Edit/StructureEditing. La modification des valeurs reste distincte.
