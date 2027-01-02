# UltimateManager — état courant et prochaines priorités

> Ce fichier est le tableau de bord opérationnel unique. Il doit rester court et être mis à jour lorsqu'un lot est livré. La vision produit est dans [PROJECT.md](PROJECT.md), les décisions et l'architecture dans [ARCHITECTURE.md](ARCHITECTURE.md). Les anciens audits détaillés ont été consolidés ici et dans ces deux références ; l'historique Git reste disponible.

## État de référence — 1er janvier 2027

- Branche active : `feature/pre-playstore-hardening`.
- CI du commit `8b99e837` : build Android Release **PASS**, harness SQLite/Dynamic Forms **PASS** (workflow `53134079208`).
- HEAD du lot de menus de page : `0c4b3b2c6bc112a9efe7bda351e1b25785fb815f`.
- CI précédente sur `f094a0d3c84153efcb94b1af6239c5c92e8792e2` : workflow `53113961658` — harness SQLite/Dynamic Forms **PASS**, build MAUI Android Release **PASS**.
- CI du nouveau HEAD : aucun workflow associé retourné au contrôle ; les changements de renommage/suppression de page restent **NOT RUN**.
- Les validations CI ne couvrent pas les interactions runtime Android, TalkBack, Voice Access ni les tests tactiles sur appareil.

## Charte graphique — décision validée

- Source canonique : [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md), référencée depuis AGENTS.md, PROJECT.md et ARCHITECTURE.md.
- Six accents de module, palette d'état indépendante, huit couleurs de séries de visualisation, dix couleurs de tags et surfaces neutres documentés.
- Tokens MAUI correspondants présents dans `Resources/Styles/Colors.xaml`. L'application complète sur tous les écrans, SVG et contrôles reste un chantier d'audit ; ne pas la déclarer terminée sans vérification.

## Fondations confirmées

- Identité métier des blocs, champs, listes et éléments par IDs stables ; libellés facultatifs, modifiables et dupliqués.
- Provenance inter-template `SourceFieldDefinitionId` (migration v12) et rôles sémantiques `SystemRole` (migration v13).
- Propagation de templates avec aperçu, contrôles d'identité et revalidation transactionnelle.
- Projets Domain, Application et Infrastructure ; coordinateur SQLite, migrations centralisées et transactions.
- Sauvegardes complètes exportables, mais restauration complète non disponible.
- Le harness automatisé SQLite/Dynamic Forms et le build Android Release sont verts sur le HEAD actuel `44824aaf` (workflow `53083750087`).

## P0 — état après correction et revue du code

| ID | État | Correction et limite |
|---|---|---|
| P0.1 — sauvegarde au simple Unfocused d'un nom | **Corrigé au niveau du code** | Les noms de blocs/champs dans le brouillon structurel sont sauvegardés par l'action explicite de validation du brouillon ; le renommage du TemplateEditor passe par une confirmation explicite. Aucun handler `Unfocused` ne persiste les noms. Le handler Unfocused restant concerne uniquement les options de Dropdown. |
| P0.2 — mutation structurelle depuis le mode contenu | **Garde-fous présents** | L'ajout/suppression de champ depuis la fiche exige un brouillon structurel actif ; le mode contenu normal ne peut pas appeler ces mutations. L'éditeur de structure utilise son propre brouillon et une sauvegarde explicite. |
| P0.3 — autosave et rollback | **Implémenté** | Autosave débouncé, flush avant sauvegarde/annulation, baseline par ID stable et restauration persistée pour Contact et AgendaHistory. Le harness couvre notamment le cycle autosave/rollback Contact ; le cycle UI complet AgendaHistory reste à valider sur appareil. |
| P0.4 — sortie du détail AgendaHistory sans garde dirty | **Corrigé au niveau du code** | Le retour système, la fermeture et les sorties Shell Pop/PopToRoot proposent Enregistrer / Abandonner / Rester. Les changements d'onglet Shell ne sont pas bloqués. |
| P0.5 — pièces jointes hors baseline | **Comportement explicite** | L'ajout d'une pièce jointe est une action autonome persistée immédiatement ; une confirmation l'annonce avant sélection et précise que l'annulation des champs ne supprimera pas le document. Ce n'est pas présenté comme annulable avec la session de contenu. |
| P0.6 — Historique Agenda vide malgré des rendez-vous visibles dans la fiche | **Implémenté non vérifié** | Après synchronisation, l'historique compare les liens aux rendez-vous renvoyés par le même `IMeetingRepository.GetForContactAsync(contactId)` que le bloc Agenda. Il répare les liens absents/inactifs à partir du GUID du rendez-vous, sans rapprochement par libellé, et crée uniquement la fiche d'enrichissement manquante. Validation runtime Android et CI du HEAD exact encore requises. |

**Réserve importante :** « corrigé au niveau du code » signifie que les chemins et garde-fous ont été revus et que le build/harness passent. Cela ne remplace pas les essais runtime MAUI/Android, notamment navigation Shell, sélecteurs natifs, autosave en arrière-plan et interactions tactiles.

## Priorités suivantes

1. **P0 — Identité multicolore et éditeur** : les tokens fonctionnels et d'état, la palette déterministe de 10 couleurs de tags et les accents des écrans principaux Contacts/Agenda/fiche/éditeur sont présents. Les autres écrans, les contrastes WCAG 2.2 AA et l'attribution manuelle persistée des couleurs de tags ne sont pas terminés. Pour le déplacement, les quatre `DragGestureRecognizer` et les sept `DropGestureRecognizer` ont été retirés de `ClientEditPage.xaml` ; les menus explicites « Déplacer vers… » et les actions de collage sont conservés. **Le retrait complet du sous-système drag-and-drop n'est pas terminé** : code-behind, états, gestionnaires, auto-scroll et éléments/bindings visuels legacy subsistent et doivent être audités/supprimés sans casser copier/coller, déplacement explicite, Undo/Redo ni persistance. Le test de déplacement inter-page est présent mais doit être exécuté et renforcé. Le harness SQLite/Dynamic Forms et le build Android Release passent désormais sur le HEAD `44824aaf` (workflow `53083750087`). Les erreurs 327 du SHA précédent `26f6d3d` étaient liées à une suppression incomplète du code drag/drop ; le code-behind cohérent a été restauré avant de reprendre ce retrait proprement. Voir `PROJECT.md` et `ARCHITECTURE.md`.
2. **P1 — Cycle de vie page** : chargement du détail « latest request wins »; `OnDisappearing` annule les lectures de détail et d'historique, sans annuler autosave ni écriture engagée. Vérifier encore sur appareil les transitions Shell et les sélecteurs natifs.
3. **P1 — Tests de session** : tests latest-request-wins du ViewModel dynamique et du détail client ajoutés; test ajouté pour fermer une session propre sans écriture; étendre aux changements rapides de page, autosave/flush/rollback et navigation pendant une écriture.
4. **P2 — Persistance dynamique** : éviter la transaction de réparation lorsqu'aucune instance de bloc ne manque; indexer les définitions de champs par bloc; préserver isolation Workspace et réparation legacy.
5. **P2 — Mesurer et réduire les requêtes de sauvegarde** : les définitions et valeurs dynamiques sont maintenant chargées une fois par sauvegarde de fiche, au lieu de trois recherches par champ; confirmer par CI et garder le round-trip multi-types comme régression.
6. **P2 — Contrats de lecture** : remplacer la projection partielle de ContactRow par un read model dédié, après vérification de tous ses consommateurs.
7. **P2 — Synchronisation de listes** : compléter les tests d'idempotence/reprise et étudier l'atomicité fiche + valeurs + liaison sans élargir inutilement les transactions.
8. **P2 — Mesures Android** : mesurer ouverture de fiche, rendu de modèles volumineux, recherche, autosave et mémoire sur appareil réel.
9. Valider les cibles tactiles 48 dp, les libellés sémantiques et les parcours TalkBack/Voice Access.
10. Conserver les chantiers de restauration complète, contraintes SQLite et cartographie derrière les priorités de fiabilité; ne pas lancer de refonte sans preuve ou besoin produit.

## Règle de mise à jour

À chaque livraison, mettre à jour uniquement :
- l'état réellement observé et le SHA du code ;
- les critères terminés avec preuves exactes ;
- les risques restants et le prochain lot prioritaire.

Ne pas recopier ici l'historique complet des commits, les anciens plans de mission ou les rapports d'agents. Ces éléments appartiennent à l'historique Git, pas au contexte permanent des agents.


## Couleurs — règle d’usage

- Six accents de module restent stables : Contact bleu, Groupe violet, Activité corail, Agenda turquoise, Documents ambre, Statistiques rose. Ils identifient les zones produit, pas chaque composant de l’écran.
- Les surfaces, cartes, fonds et textes restent majoritairement neutres ; un accent de module sert aux repères, titres, icônes de navigation et états sélectionnés, avec sa teinte douce pour les fonds légers.
- Les couleurs d’état (succès, avertissement, information, danger, neutre) sont réservées au sens de l’état et ne changent jamais selon le module.
- Les tags gardent leur palette indépendante de 10 couleurs.
- Une palette catégorielle de 8 couleurs est ajoutée pour distinguer des séries dans les graphiques et visualisations. Elle ne doit pas servir à recolorer les modules, statuts ou boutons d’action.
- Éviter les cartes entièrement colorées et les accents simultanés concurrents ; privilégier un seul accent dominant par composant.

## Gestion des pages depuis la consultation

- Ajout des actions `Déplacer cette page…` et `Dupliquer cette page` dans le menu contextuel de page.
- Le déplacement réordonne les pages par ID stable, sans recréer les identifiants ni déplacer les données hors de leur page.
- Correction complémentaire : la suppression d'un bloc retire aussi sa référence de toutes les pages du layout (pas seulement de la collection des blocs) ; les blocs contenant des champs système/protégés sont refusés au niveau du ViewModel transactionnel.
- La duplication crée un nouvel ID de page, de nouveaux IDs de blocs et de champs, et copie les valeurs/options des champs métier compatibles.
- Les blocs contenant des champs système/protégés sont exclus intégralement de la duplication pour éviter une copie partielle ou une erreur transactionnelle.
- Les éléments Agenda, historique et listes métier système ne sont pas dupliqués ; leurs données restent intactes sur la page source.
- Le renommage et la suppression étaient déjà disponibles ; la suppression conserve les éléments en les transférant vers une page voisine et interdit la suppression de la dernière page.
- Ajout de deux tests de régression du helper de duplication : nouvel ID + ordre normalisé + non-mutation de la source, et rejet des références invalides/dupliquées.
- Les opérations de duplication, déplacement et suppression de pages sont couvertes par le harness et le build Android Release est vert sur le commit `ea1b69b5`. La validation runtime Android (gestes, rendu et navigation réelle) reste à faire manuellement avant diffusion.


- Correction du menu de consultation : la suppression d'un champ autonome passe maintenant par son use case dédié (GUID seul), au lieu d'appeler la suppression d'un champ de bloc avec un identifiant de bloc vide. Le champ est retiré de la collection et du layout de page dans la transaction.

- Les suppressions de blocs et de champs autonomes utilisent désormais les helpers purs partagés de `DynamicFormPageLayoutOperations`, qui retirent les références sur toutes les pages et renormalisent les ordres. Un troisième test de régression couvre la suppression des références sans toucher aux éléments voisins.
- Ajout d'un quatrième test : le déplacement de page conserve les IDs et le contenu des pages, normalise les ordres et traite un déplacement hors limites comme un no-op.
- Le transfert du contenu lors de la suppression d'une page est maintenant centralisé dans `DynamicFormPageLayoutOperations` et utilisé par le ViewModel réel. Un cinquième test vérifie l'ordre cible puis contenu transféré, la conservation des GUID, la renormalisation et la protection de la dernière page.
- Audit des copies : les méthodes vérifient maintenant que la source appartient bien au brouillon chargé (bloc/champ) et honorent l'annulation avant de commencer, ainsi qu'entre chaque champ lors de la copie d'un bloc. Les valeurs sont recopiées par sérialisation vers de nouvelles instances et de nouveaux GUID, sans réutiliser les objets source.
- Le ViewModel de consultation utilise maintenant `CreateDuplicatedPage` pour créer la page copiée (au lieu de reconstruire le record manuellement), afin que le helper couvert par les tests soit aussi utilisé par le parcours applicatif.
- Prévalidation ajoutée au parcours réel de duplication : les éléments de type liste ou tout type inconnu provoquent l'annulation complète de la transaction avec un message explicite, plutôt qu'une page copiée partiellement.
- La duplication ne saute plus silencieusement les blocs/champs introuvables ou protégés : elle lève une erreur explicite dans la transaction afin d'éviter une copie partielle. Les seules listes actuellement exposées dans le layout sont les composants Agenda et historique ; elles restent volontairement non duplicables tant qu'un contrat de clonage métier n'existe pas.
- Les menus contextuels de bloc et de champ utilisent maintenant un intitulé d'erreur neutre (« Action impossible »), car leurs actions incluent ajout, copie, déplacement et suppression ; le message n'annonce plus à tort un ajout/suppression quand une autre action échoue.
- Le bouton de menu de bloc est masqué pour les conteneurs de champs autonomes, dont le gestionnaire de bloc refuse volontairement l'action. Le menu de chaque champ autonome reste disponible.
- Le menu de bloc est également masqué pour les blocs système, le widget Agenda et l'historique Agenda ; leurs actions structurelles sont protégées et ne doivent pas être proposées dans l'interface.
- Les menus de champs sont également masqués pour les champs protégés, les champs de rendez-vous système et les champs Agenda legacy ; cela aligne la visibilité UI avec les refus du gestionnaire.
- Défense en profondeur : les handlers C# des menus de blocs/champs répètent désormais les contrôles de protection (Agenda, historique, champs protégés, rendez-vous), même si un événement est déclenché sans passer par la visibilité XAML.
- Harmonisation du déplacement de page : la consultation utilise maintenant les mêmes choix explicites « Avant : … » / « À la fin » que l'édition. Correction d'un décalage d'index qui pouvait déplacer une page à la mauvaise position dans le parcours consultation.
- Le parcours édition utilise désormais exactement les mêmes libellés de destination sans numérotation variable et le même calcul de position que la consultation. Les deux écrans ne divergent plus dans le choix d'une page cible.
- Audit des menus édition : les blocs système ne proposent plus des actions d'ajout/copie impossibles (seul le déplacement reste proposé) ; les widgets Agenda/historique et conteneurs protégés sont bloqués. Les champs Agenda/protégés n'affichent plus d'actions impossibles ; les boutons correspondants sont masqués dans le XAML et les handlers répètent les gardes.
- Nettoyage des branches devenues inaccessibles dans le menu des champs édition : après le refus immédiat des champs protégés, les listes d'actions ne contiennent plus de conditions redondantes.
- Les sélecteurs de destination de déplacement sont maintenant mutualisés dans `Views/MoveMenuSelection.cs`. Consultation et édition passent par la même séquence de sélection de conteneur puis de position, avec les mêmes libellés, index explicites pour distinguer les destinations aux noms identiques et annulation sans mutation.
- Correction complémentaire : les ViewModels ne préfixent plus eux-mêmes les choix avec des numéros. Le composant partagé est l'unique propriétaire de la numérotation, ce qui évite les doublons `1. 1. …` et garantit une présentation identique dans les deux modes.
- Ajout du test `MOVE_03_COMPATIBLE_DESTINATIONS_EXCLUDE_SELF_AND_NO_OPS` : il vérifie qu'un champ ne reçoit que des destinations de bloc compatibles, que le champ source n'est jamais proposé comme repère et qu'un déplacement sans effet reste un no-op.
- Ajout du test `MOVE_04_BLOCKS_STAY_AT_PAGE_LEVEL_AND_PRESERVE_IDENTITY` : il vérifie qu'un bloc ne peut rester qu'au niveau page, qu'un déplacement inter-page conserve son GUID et ses champs enfants, et qu'un repère absent est refusé.
- Le scénario `MOVE_03` utilise désormais effectivement le dernier champ du bloc pour vérifier le no-op d'un déplacement vers la fin ; la première version du test utilisait par erreur un champ intermédiaire et signalait donc un faux échec.
- Ajout du test `MOVE_05_CROSS_BLOCK_FIELD_MOVE_PRESERVES_IDENTITY_AND_ORDER` : il couvre le déplacement d'un champ vers un autre bloc, l'absence de perte/duplication, la conservation de l'ordre des champs restants et le refus d'un repère périmé.
- La génération des groupes et positions de déplacement est mutualisée dans `StructureMoveOperations.BuildMoveOptions`, dans la couche Application indépendante de MAUI. Les deux ViewModels ne font plus que convertir ces options en modèles de présentation.
- Les positions produisant exactement le même ordre final sont désormais dédupliquées dans le générateur commun. Quand « Après le dernier élément » équivaut à « À la fin », seul « À la fin » est proposé. Le test MOVE_06 vérifie qu'aucun groupe n'expose deux options ayant le même ordre résultant.
- Les destinations de blocs portent maintenant aussi leur rang dans la page (`Bloc 1`, `Bloc 2`, …), afin de distinguer deux blocs ayant le même libellé.
- Ajout du test `MOVE_07_DUPLICATE_BLOCK_NAMES_AND_LIST_MOVES` : il couvre les blocs homonymes dans une même page, la génération d'options valides pour les éléments de liste et la conservation de leur clé stable lors d'un déplacement inter-page.
- Ajout du test `MOVE_08_STANDALONE_FIELD_MOVE_PRESERVES_IDENTITY` : les champs autonomes restent au niveau page, ne reçoivent aucune destination de bloc et conservent leur GUID exactement une fois après déplacement inter-page.
- Ajout du test `MOVE_06_SHARED_OPTIONS_KEEP_DUPLICATE_LABELS_DISTINCT_BY_ID` : les libellés identiques restent des choix distincts grâce aux GUID des repères, et chaque option exposée doit produire un déplacement effectif.
- CI validée sur `e8fd03be96330b80a312782a6f8ebf1565bd0527` : build Android Release et harness SQLite/Dynamic Forms réussis. Le correctif de libellé des erreurs attend sa propre CI.

## Cohérence visuelle des destinations et sélections

- Les onglets de page de `ClientDetailsPage` utilisent maintenant le même gabarit et les mêmes converters d'état que `ClientEditPage` (fond, texte sélectionné, bordure, rayon et padding).
- Les flux de déplacement dans consultation et édition utilisent maintenant le même enchaînement, les mêmes intitulés et les mêmes règles : choix de destination seulement si plusieurs destinations existent, puis choix de nouvelle position.
- La charte `docs/DESIGN_SYSTEM.md` section 10 fixe le contrat commun pour toutes les zones de destination, sélecteurs, états disponibles/actifs/incompatibles et menus.
- `AGENTS.md` rend cette cohérence obligatoire pour toute modification d'interface.
- L'harmonisation des onglets et du flux de déplacement est implémentée ; l'audit visuel complet des autres zones de destination et composants interactifs reste à poursuivre.


## Duplication des blocs et champs — implémentation en validation

- Le menu contextuel des blocs propose maintenant `Dupliquer le bloc`.
- Le menu contextuel des champs propose maintenant `Dupliquer le champ`.
- Chaque copie reçoit un nouvel ID GUID pour le bloc et chacun de ses champs ; les valeurs sérialisées et options sont copiées pour les champs métier compatibles.
- La duplication des champs autonomes est également disponible depuis leur menu contextuel ; elle conserve options et valeur, avec un nouvel ID GUID et insertion juste après le champ source sur la page courante.
- Les éléments Agenda/AgendaHistory et les structures protégées sont explicitement exclus de la duplication pour éviter de cloner des intégrations ou historiques système.
- La copie est exécutée dans le brouillon de structure et persistée via `ApplyStructureActionAsync`, avec rollback et Undo atomique.
- À confirmer par CI (build Android et harness) avant de déclarer ce lot validé ou de demander des tests manuels.

## UX — état courant et prochain lot

- [x] Décision : palette sémantique globale par module, couleurs d’état et palette des tags indépendantes.
- [x] Décision : actions structurelles via menus contextuels « … » en consultation, sans mode global de structure.
- [x] Décision : déplacement explicite, sans drag-and-drop.
- [x] Agenda : menu contextuel avec ouverture/modification, copie au même créneau et suppression avec confirmation.
- [x] ClientDetailsPage : menu contextuel ajouté sur chaque bloc non autonome ; l’action « Ajouter un champ… » propose un type et un libellé facultatif.
- [x] ClientDetailsViewModel : nouveau use case `AddFieldFromMenuAsync` charge un brouillon structurel frais, résout le bloc par son GUID, applique l’ajout via `ApplyStructureActionAsync`, puis recharge la consultation depuis la persistance.
- [x] ClientDetailsPage : menu `…` sur les champs non système, avec suppression et confirmation explicite.
- [x] ClientDetailsViewModel : `DeleteFieldFromMenuAsync` résout bloc/champ par GUID dans un brouillon frais, refuse les éléments Agenda protégés, applique la suppression transactionnelle et recharge la fiche.
- [x] ClientDetailsPage : menu de page enrichi avec « Ajouter un champ autonome… » et choix du type/libellé.
- [x] ClientDetailsViewModel : `AddStandaloneFieldFromMenuAsync` crée le champ autonome dans un brouillon structurel, applique l’opération et recharge la fiche.
- [x] ClientDetailsViewModel : `AddPageFromMenuAsync` crée une page dans la structure privée du contact via `ApplyStructureActionAsync`, sélectionne la nouvelle page après rechargement.
- [x] CI workflow `53113961658` sur SHA `f094a0d3c84153efcb94b1af6239c5c92e8792e2` : build Android Release **PASS**, harness SQLite/Dynamic Forms **PASS**.
- [x] ClientDetailsPage : menu de page avec ajout, renommage et suppression ; la suppression conserve les éléments en les transférant sur une page voisine et interdit la suppression de la dernière page.
- [x] ClientDetailsPage : menus de blocs/champs avec déplacement explicite et suppression de champ protégée.
- [ ] ClientDetailsPage : copie de blocs/champs et suppression de blocs avec protections système.
- [ ] ClientDetailsPage : menus de champs et d’objets, avec suppressions protégées et opérations atomiques.
- [ ] ClientEditPage : retirer les routes et l’état global `IsStructureEditing` après migration de toutes les actions vers les use cases transactionnels ; ne pas le supprimer avant.
- [x] Déplacement explicite depuis les menus de consultation : blocs entre pages et champs entre blocs, avec destinations et positions avant/après/fin filtrées par `StructureMoveOperations`; mutations transactionnelles et identité GUID conservée.
- [ ] Déplacement : ajouter les tests dédiés aux menus de consultation et couvrir les champs autonomes, objets Agenda et cas de persistance en échec.
- [ ] Tests : ajout/suppression/copie/déplacement, erreurs de persistance, éléments protégés, Workspace et réouverture.
- [ ] Validation runtime tactile, accessibilité et appareil réel : **NOT RUN**.

Le menu de bloc et l’ajout de champ sont implémentés dans l’écran de consultation ; cela ne signifie pas que le système de menus Contacts est complet. Les anciens contrôles d’ajout de champ intégrés au bloc restent masqués et doivent être retirés lors du nettoyage UI.
