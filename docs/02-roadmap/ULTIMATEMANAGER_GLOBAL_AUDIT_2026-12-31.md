# Audit global UltimateManager — 31 décembre 2026

**Branche auditée :** `feature/pre-playstore-hardening`  
**SHA du code observé pendant l'audit :** `05ab2a4`  
**Statut :** audit statique approfondi et corrections de fond engagées ; harness SQLite et build Android Release verts sur `05ab2a4` (run #52899932460) ; aucun test tactile Android déclaré.

## 1. Synthèse exécutive

La vision produit et les décisions d'architecture initiales sont plus cohérentes que plusieurs parties de leur implémentation. Le problème n'est pas que l'architecture ait été mal définie : c'est que des fonctionnalités ont parfois été développées dans des chemins parallèles, avec des règles locales qui contredisent les décisions transversales.

Les écarts les plus importants identifiés sont :
1. des règles de libellé et de transfert de valeurs contradictoires dans les documents et certains repositories ;
2. une provenance de champ insuffisamment modélisée pour transférer des valeurs entre plusieurs générations de templates ;
3. une propagation qui pouvait supprimer silencieusement les valeurs de champs retirés ou recopier un JSON dans un champ dont le type avait changé ;
4. deux chemins d'édition distincts pour les contacts et les rendez-vous ;
5. un éditeur dynamique construit avec beaucoup de vues non virtualisées et de recognizers ;
6. une couverture d'accessibilité et des validations runtime incomplètes ;
7. une documentation de statut qui conservait des résultats historiques comme s'ils décrivaient encore le code courant.

Des corrections ont été poussées sur cette branche. La validation automatisée est verte sur le SHA de code `05ab2a4` ; les tests tactiles Android et la revue UX restent à faire.

## 2. Vision produit et décisions à respecter

UltimateManager est une application professionnelle local-first, utilisable hors ligne, dont le modèle doit rester extensible.

- Les Contacts sont organisés en Groups, eux-mêmes associés à des Activities.
- Une fiche est composée de pages, blocs, champs et listes. Ces éléments ne sont pas interchangeables.
- La structure/template est séparée des valeurs métier de chaque fiche.
- Chaque contact possède sa structure privée ; les templates réutilisables sont des modèles indépendants que l'utilisateur peut publier et appliquer.
- L'éditeur doit proposer trois choix explicites : **Bloc**, **Champ**, **Liste**.
- Agenda est un type de Liste, pas un champ spécial. Le modèle de fiche d'un rendez-vous est distinct de la configuration de la liste Agenda.
- Consultation, édition du contenu et réorganisation de la structure sont des modes distincts.
- Les contrôles sont discrets ; les cadenas sont par bloc ; la réorganisation ne rend pas les champs éditables.
- Les libellés sont des métadonnées facultatives. L'identité repose exclusivement sur des IDs stables.

Les décisions historiques détaillées sont conservées dans `docs/01-architecture/DECISIONS.md`, la vision dans `docs/00-product/PRODUCT_VISION.md`, et les critères UX dans `docs/02-roadmap/UX_PRODUCT_OBJECTIVES.md`.

## 3. Audit architecture et persistance

### 3.1 Identité des champs et provenance inter-template

**Écart confirmé :** des chemins de sauvegarde/clonage ne transportaient pas la provenance du champ source ; une ancienne décision autorisait encore un matching par type + libellé. Cela contredisait la règle ID-only.

**Corrections engagées :**
- ajout de `FieldDefinitions.SourceFieldDefinitionId` par migration SQLite 12 ;
- transport de l'identité canonique dans les read models Application et les DTO de draft/template ;
- conservation de cette identité lors de la création d'une fiche, du clonage, de la publication d'un template privé et de la propagation ;
- prise en charge des champs autonomes, pas uniquement des champs appartenant à un bloc ;
- autorisation des libellés vides et dupliqués ; seuls les IDs/références invalides restent rejetés ;
- refus de tout rapprochement par libellé, type, ordre ou position.

**Limite legacy :** les anciennes fiches privées qui n'ont jamais persisté de provenance ne peuvent pas être rapprochées de façon sûre. Elles échouent volontairement en mode fermé. Il faudra un parcours explicite d'association/migration assistée si l'on veut les rendre compatibles ; aucune migration par libellé ne doit être inventée.

### 3.2 Conservation des données lors d'une propagation

La propagation doit être transactionnelle et préserver les valeurs :
- valeur transférée si l'identité canonique correspond et si le type est compatible ;
- propagation refusée si une valeur existante n'a aucune provenance ;
- propagation refusée si le nouveau modèle supprimerait un champ contenant une valeur ;
- propagation refusée si le type d'un champ renseigné change sans conversion explicite.

C'est volontairement plus strict qu'une suppression implicite. Il reste à concevoir le parcours UX d'aperçu, d'archivage ou de conversion qui permettra à l'utilisateur de résoudre ces cas sans perdre de données.

### 3.3 Clean Architecture

Les projets Domain, Application et Infrastructure existent et plusieurs ports/use cases sont réellement extraits. La Clean Architecture n'est toutefois pas achevée :
- Views, ViewModels, modèles de présentation et une partie des services restent dans le projet MAUI ;
- les projets Presentation et App distincts restent à faire ;
- Le Service Locator présent dans `AgendaHistoryPage` et `AgendaHistoryDetailPage` a été retiré : une factory `Func<ClientEditPage>` est désormais résolue à la composition racine et injectée dans les pages ; la validation de la route reste à faire sur appareil ;
- les chemins Contact et Agenda n'utilisent pas encore un moteur de session d'édition commun de bout en bout.

**Recommandation :** stabiliser les contrats et les parcours avant de déplacer massivement les fichiers. La séparation doit se faire par frontières métier et dépendances, pas par simple déplacement de dossiers.

### 3.4 SQLite et Workspace

Points positifs :
- coordinateur SQLite centralisé ;
- migrations versionnées dans un catalogue commun ;
- transactions utilisées pour les opérations de création et de propagation ;
- repositories qui vérifient le Workspace et l'appartenance des templates.

Écart à traiter :
- l'application n'active pas `PRAGMA foreign_keys=ON` et le schéma s'appuie surtout sur les validations applicatives. SQLite désactive les contraintes de clés étrangères par défaut. Il faut décider explicitement quelles relations doivent être garanties au niveau DB, inventorier les orphelins historiques et écrire les migrations/tests avant d'activer ces contraintes. Ne pas activer ce pragma aveuglément sur les bases existantes.

## 4. Audit UX/UI et parcours métier

### 4.1 Éditeur de structure

La séparation Bloc / Champ / Liste est présente. Les choix Agenda et Historique Agenda sont représentés comme des objets Liste ; les champs agenda ne sont pas proposés comme champs ordinaires dans le parcours inspecté.

À terminer :
- réduire le bruit visuel du panneau de personnalisation ;
- garder les trois actions de premier niveau compréhensibles, puis révéler les options spécifiques au type choisi ;
- unifier les commandes d'ajout, les états de verrouillage, les retours de déplacement et les alternatives accessibles ;
- tester les pages, blocs, champs et listes dans les trois modes Consultation / Édition / Réorganisation.

### 4.2 Agenda et rendez-vous

La liste Agenda et son modèle de fiche sont désormais distingués dans les contrats. Les champs système du rendez-vous sont résolus par IDs/rôles ; les groupes agenda transportent leur BlockDefinitionId et le cadenas de groupe s'appuie sur cet ID.

L'écart restant est l'existence de chemins d'édition séparés : `RecordEditingSession` pour le détail d'un rendez-vous et un autre cycle côté contact. Il faut partager la logique de baseline, dirty tracking, locks, annulation et fin de session sans rendre les règles spécifiques à l'agenda dépendantes du ViewModel Contact.

### 4.3 Inventaire statique des écrans principaux

| Écran | ScrollView | BindableLayout | CollectionView | Boutons | Gesture recognizers |
|---|---:|---:|---:|---:|---:|
| ClientEditPage | 6 | 8 | 0 | 35 | 53 |
| ClientDetailsPage | 2 | 8 | 0 | 19 | 15 |
| TemplateEditorPage | 2 | 5 | 0 | 25 | 19 |
| AgendaHistoryDetailPage | 1 | 2 | 0 | 12 | 5 |
| AgendaPage | — | — | 6 | — | — |

Ces chiffres sont un inventaire XAML, pas une mesure de performance. Ils justifient un prototype ciblé CollectionView, pas une réécriture immédiate.

Les DataTemplates des neuf écrans inspectés déclarent `x:DataType`. `MauiStrictXamlCompilation` n'est pas activé. `TemplateEditorPage`, `TemplatesPage` et `ListDisplayEditorPage` ne déclarent pas de `SemanticProperties.Description` dans leur XAML ; les contrôles icon-only doivent être audités avec TalkBack et Voice Access. La cible tactile 48×48 dp a été vérifiée sur l'action bar partagée, pas sur l'ensemble des icônes de l'application.

## 5. Bonnes pratiques officielles confrontées au code

- **BindableLayout / CollectionView :** Microsoft réserve BindableLayout aux petites collections ; CollectionView apporte la virtualisation. Le prototype doit vérifier le drag/drop, le scroll imbriqué, le focus et l'accessibilité avant généralisation.
- **Bindings compilés :** les DataTemplates principaux déclarent `x:DataType`, mais il faut activer la compilation stricte et traiter les warnings.
- **Drag-and-drop MAUI :** le geste commence par un appui long ; les cibles doivent indiquer les opérations permises. L'opération acceptée par défaut est Copy : les cibles invalides doivent explicitement refuser le drop. L'interface doit aussi offrir « Déplacer vers… ».
- **Accessibilité :** les actions icon-only doivent exposer un nom sémantique localisé et une zone tactile suffisante ; la validation doit être faite avec TalkBack/Voice Access, grandes polices et thèmes.
- **SQLite :** les transactions sont nécessaires pour garantir les changements atomiques ; les clés étrangères sont désactivées par défaut et doivent être activées de façon explicite après audit des données.

Références :
- https://learn.microsoft.com/dotnet/maui/user-interface/layouts/bindablelayout?view=net-maui-10.0
- https://learn.microsoft.com/dotnet/maui/user-interface/controls/collectionview/?view=net-maui-10.0
- https://learn.microsoft.com/dotnet/maui/fundamentals/data-binding/compiled-bindings?view=net-maui-10.0
- https://learn.microsoft.com/dotnet/maui/fundamentals/gestures/drag-and-drop?view=net-maui-10.0
- https://learn.microsoft.com/dotnet/maui/fundamentals/accessibility?view=net-maui-10.0
- https://www.sqlite.org/foreignkeys.html
- https://www.sqlite.org/lang_transaction.html
- https://developer.android.com/guide/topics/ui/accessibility/views/apps-views

## 6. Documentation et consignes agents

Les documents de gouvernance examinés présentaient des contradictions :
- `DECISIONS.md` autorisait encore le matching type + libellé ;
- `UX_PRODUCT_OBJECTIVES.md` exigeait encore un nom explicite pour les champs autonomes ;
- `IMPLEMENTATION_STATUS.md` décrivait la conservation par (type, libellé) et un garde-fou de propagation qui ne correspondait plus au code ;
- `EDITOR_PERFORMANCE_AUDIT.md` décrivait encore un refus inconditionnel dès qu'une valeur dynamique existait ;
- les agents Data et QA imposaient un libellé obligatoire ;
- `UX_AUDIT.md` confondait le draft de structure et l'autosave du contenu.

Ces contradictions ont été corrigées dans cette passe. Les documents d'archive et rapports historiques restent conservés comme historique ; ils ne sont pas des spécifications actives. Les fichiers racine `docs/ARCHITECTURE.md`, `docs/DECISIONS.md`, etc. sont des points d'entrée vers les documents canoniques, pas des copies concurrentes.

## 7. Priorités restantes

| Priorité | Travail | Critère de sortie |
|---|---|---|
| P0 | Harness SQLite | **PASS** sur `05ab2a4`, workflow #52899932460 |
| P0 | Build Android Release | **PASS** sur `05ab2a4`, workflow #52899932460 ; runtime tactile distinct à effectuer |
| P0 | Traiter les anciens clones sans provenance | Parcours explicite d'association/migration ou message/aperçu UX empêchant une perte de données |
| P1 | Unifier les sessions Contact / Rendez-vous | Même baseline, dirty tracking, locks, annulation et fin de session ; tests de cycle complet |
| P1 | Vérifier l'activation des pages agenda via la factory injectée | Route Shell et ouverture modale testées sur Android ; aucun `IServiceProvider` dans Views/ViewModels |
| P1 | Activer la compilation XAML stricte | Zéro warning de binding non traité ; DataTemplates compilés |
| P1 | Prototype CollectionView ciblé | Mesures avant/après et non-régression drag/drop sur appareil |
| P1 | Audit accessibilité complet | TalkBack/Voice Access, descriptions sémantiques, 48×48 dp, grandes polices |
| P1 | Décider et tester les contraintes SQLite | Inventaire d'orphelins, migration, PRAGMA par connexion, tests de rollback |
| P2 | Aligner fournisseur cartographique | Décision OSM/Google explicite, coûts, clés et comportement hors ligne |
| P2 | Terminer les interactions Contact | Téléphone, e-mail, adresses multiples, GPS, tags et import ; parcours de bout en bout testés |
| P2 | WhatsApp personnel MVP | Ouvrir le contact ou lancer l'appel WhatsApp si un numéro existe ; aucun message prérempli |
| P2 | Consolider Groups / Activities | Cycle complet des contacts, groupes, activités et rattachements, avec isolation Workspace |
| P2 | Finaliser sauvegarde/restauration | Backup/restore transactionnel, vérification des fichiers et conservation des valeurs historiques |
| P2 | Continuer l'extraction Clean Architecture | Déplacer les frontières métier sans refonte massive ni régression |

## 8. Règle de validation

Le harness SQLite et le build Android Release sont verts sur le SHA de code `05ab2a4`. La prochaine validation est une passe tactile Android couvrant création, consultation, édition, autosave, annulation, agenda, verrouillage, réorganisation, drag/drop, auto-scroll, navigation et reprise après erreur.

Un build vert ne valide pas les gestes tactiles. Un harness vert ne valide pas l'UX. Les deux preuves sont nécessaires, puis les tests runtime.


## 9. Ré-audit après corrections — 31 décembre 2026

**SHA de code inspecté :** `03616c5` (`feature/pre-playstore-hardening`).  
**Preuves CI sur ce SHA :** workflow #52902940903 : harness SQLite **PASS** et build Android Release **PASS**. Aucun test runtime n'est revendiqué.

### 9.1 Corrections effectivement présentes dans le code

- La validation de structure n'exige plus un nom non vide pour un bloc ; l'identité reste son ID. La validation de sauvegarde d'un modèle de bloc n'exige plus non plus un nom de bloc non vide.
- `MauiStrictXamlCompilation` est activé dans le projet MAUI. Il faut examiner les diagnostics du build courant et traiter les warnings XAML au lieu de les masquer.
- Les contrôles icon-only repérés dans les écrans principaux ont reçu des descriptions sémantiques ; les actions principales de contact, agenda, historique, édition et templates ont des cibles explicites de 48×48 dp.
- La provenance `SourceFieldDefinitionId` est conservée dans les DTO d'archive et le mapper de restauration.
- Les textes de confirmation de propagation « tous les contacts » et « contacts sélectionnés » décrivent l'identité source stable et la compatibilité du type ; ils indiquent que la propagation est refusée si les valeurs ne peuvent pas être transférées sans risque. Ils ne promettent plus un matching par libellé/type ni une suppression silencieuse.
- Les poignées de réorganisation et cadenas de bloc ont aussi des cibles 48×48 dp ; le menu contextuel des champs a été aligné sur cette taille.
- Les quatre pages principales `TemplatesPage`, `AgendaPage`, `ClientDetailsPage` et `ClientEditPage` sont injectées par constructeur. Un scan des 17 fichiers code-behind de `Views/` n'a trouvé aucun usage de `App.Services`, `GetRequiredService` ou `IServiceProvider`.
- Les références de projets observées respectent le sens attendu : Domain ne référence aucune couche ; Application référence Domain ; Infrastructure référence Application et Domain.

### 9.2 Documentation active réconciliée

- Les anciens points d'entrée racine `docs/DECISIONS.md`, `docs/DATABASE_DESIGN.md`, `docs/DOMAIN_MODEL.md` et `docs/PRODUCT_VISION.md` sont maintenant des renvois vers leurs documents canoniques, pour éviter de maintenir des spécifications concurrentes.
- `docs/01-architecture/DECISIONS.md` indique le catalogue de migrations jusqu'à la version 12.
- `IMPLEMENTATION_STATUS.md`, `UX_AUDIT.md` et `docs/ai-handoff/SESSION_STATE.md` distinguent l'état observé, les résultats CI exacts et les vérifications runtime restantes.
- Les rapports archivés et les anciens handoffs ne sont pas réécrits : ils restent des traces historiques, pas des spécifications actives.

### 9.3 Écarts encore ouverts — ne pas déclarer l'audit terminé

| Priorité | Écart | Travail requis / preuve de sortie |
|---|---|---|
| P0 | Build Android du SHA courant | **PASS** sur `03616c5` (workflow #52902940903), compilation XAML stricte activée ; examiner les diagnostics à chaque lot suivant. |
| P0 | Propagation de templates | Ajouter un aperçu non destructif avant confirmation (contacts concernés, champs conservés, cas bloquants) ; tester tous/selection, annulation et refus sans mutation. |
| P0 | Session Contact / Rendez-vous | Extraire un cycle de session commun pour baseline, dirty tracking, verrouillage, annulation et fin de session ; tests de bout en bout des deux parcours. |
| P1 | Accessibilité réelle | TalkBack, Voice Access, focus clavier, ordre de lecture, taille de police, contraste et hit targets sur Android réel. Les dimensions XAML ne suffisent pas. |
| P1 | Virtualisation | Prototype CollectionView mesuré à 50/100/250 champs ; prouver que drag/drop, auto-scroll, saisie, focus et verrous ne régressent pas avant migration. |
| P1 | Drag-and-drop | Valider chaque type de source/cible, opérations refusées, annulation, navigation, exception, auto-scroll et restauration sur appareil. |
| P1 | Clés étrangères SQLite | Inventorier contraintes et orphelins historiques, décider des relations à protéger, migrer les données et activer `PRAGMA foreign_keys=ON` par connexion seulement après tests. |
| P1 | Cycle d'édition du contenu | Vérifier autosave, état sauvegardé/échec, récupération, Annuler après autosave et navigation interrompue. |
| P2 | Carte | Trancher OSM vs Google ; la vision préfère OSM alors que l'implémentation actuelle dépend de Google Maps/Places. |
| P2 | Responsive | Tester téléphone, tablette, redimensionnement Windows, orientation, clavier et grands facteurs d'échelle. |
| P2 | Architecture | Continuer l'extraction des ViewModels/Presentation et des modèles persistés, sans refonte massive ; le projet MAUI héberge encore App + Presentation. |
| P2 | Restauration complète | La provenance de champ est incluse dans les DTO, mais la restauration complète demeure désactivée/non livrée ; ne pas présenter cette capacité comme disponible. |

### 9.4 Conclusion du ré-audit

Le code et la documentation sont plus cohérents après ces corrections, mais **l'objectif d'audit à 100 % n'est pas atteint**. Le résultat actuel est un audit statique approfondi, un harness vert sur le SHA `1748a5a`, et une compilation Android Release encore en validation. Les critères de performance, d'accessibilité, de drag/drop et de parcours utilisateur exigent des preuves runtime. Les points P0 ci-dessus doivent être terminés avant de déclarer le socle UX/architecture stabilisé.


### Vérification CI complémentaire

Le workflow #52902570244 sur `1748a5a` avait échoué uniquement à cause de doublons `WidthRequest`/`HeightRequest` sur les boutons de déplacement de colonnes. Ces attributs redondants ont été supprimés. Le workflow #52902940903 sur `03616c5` confirme ensuite le harness SQLite et le build Android Release verts.


## 10. Vérification consolidée après le lot de propagation — 31 décembre 2026

**SHA exact :** `24f9ce33d5690e267697ff15cdbc11d5dfbed0c2` (`feature/pre-playstore-hardening`).  
**Workflow GitHub Actions :** [#52906127886](https://github.com/Ataraxys/ultimatemanager/actions/runs/52906127886) — terminé avec succès sur ce SHA.

- Harness SQLite et formulaires dynamiques : **PASS**, 133 scénarios/assertions, zéro échec.
- Build Android Release : **PASS**, 0 avertissement et 0 erreur.
- Ces résultats valident compilation et scénarios automatisés ; ils ne valident pas les interactions tactiles, l'accessibilité réelle, la performance sur appareil ni la publication Play Store.

### 10.1 Propagation des modèles — aperçu désormais livré

L'aperçu non destructif est implémenté dans le repository Application/Infrastructure et branché dans les deux parcours UI (propagation à tous les contacts et sélection de contacts). Il affiche la structure cible, les contacts concernés/introuvables, les contacts ayant des valeurs, le nombre de valeurs conservables et les motifs de blocage. Les décisions sont calculées par identité source persistée et compatibilité de type. Une valeur non mappable, un champ renseigné retiré ou un changement de type sans conversion bloque la propagation. L'application réelle reste transactionnelle et revalide les invariants au moment de l'écriture : l'aperçu n'est pas une garantie contre un changement concurrent, il ne remplace donc pas les contrôles du repository.

Les anciennes fiches sans provenance sont toujours refusées en mode fermé. L'aperçu explique le blocage et évite une perte silencieuse ; un parcours d'association/migration assistée reste à concevoir si l'on souhaite les rendre propagables.

### 10.2 Statut global mis à jour

| Domaine | État observé au SHA 24f9ce3 | Suite nécessaire |
|---|---|---|
| Architecture | Domain/Application/Infrastructure et plusieurs ports/adaptateurs présents ; sens des dépendances contrôlé | Extraire progressivement Presentation/App et les derniers modèles/services MAUI |
| SQLite | Coordinateur, migrations centralisées, transactions et tests Workspace présents | Inventaire des orphelins et stratégie de clés étrangères avant activation |
| Templates/données | Provenance source, refus des pertes et conversions implicites, aperçu tous/sélection | Parcours assisté pour anciens clones sans provenance et tests UI runtime |
| Édition Contact/Agenda | IDs de blocs agenda, synchronisation de cellules et dirty state corrigés | Session commune baseline/dirty/locks/annulation/autosave à extraire et tester |
| UX éditeur | Bloc/Champ/Liste, aperçu propagation, contrôles sémantiques ciblés | Revue de simplicité, modes Consultation/Édition/Réorganisation et tests utilisateurs |
| Drag/drop | Correctifs structurels et garde-fous présents | Validation tactile de toutes les cibles, annulations, auto-scroll, navigation et alternative accessible |
| Performance | Risque de matérialisation BindableLayout documenté | Mesures sur appareil et prototype CollectionView à 50/100/250 champs avant décision |
| Accessibilité/responsive | Compilation XAML stricte, sémantique et tailles cibles principales renforcées | TalkBack/Voice Access, clavier, grandes polices, contraste, tablette/orientation |
| Backup/restore | Export ZIP et validation renforcés ; provenance incluse à l'export | Restauration complète toujours indisponible ; chiffrement au repos à décider |
| Play Store | Build Release vert et garde-fous MSBuild | Identifiant permanent, version, signature, clé Google restreinte, confidentialité, permissions, chiffrement et tests de publication |

### 10.3 Priorités de travail

1. **P0 — cycle d'édition unifié Contact/Rendez-vous** : concevoir une session commune indépendante des ViewModels, sans mélanger les règles métier spécifiques ; couvrir baseline, modifications multiples, sauvegarde, échec, annulation après autosave, verrouillage, navigation et rechargement.
2. **P0 — validation runtime Android** : dès que le lot UX correspondant est prêt, valider drag/drop, autosave, Agenda, navigation et reprise d'erreur sur appareil réel ; ne pas assimiler le build à ces tests.
3. **P1 — accessibilité et responsive** : tests TalkBack/Voice Access, focus, taille de police, contraste, orientation et tailles tactiles réelles.
4. **P1 — performance** : établir des mesures de référence, puis comparer un prototype virtualisé sans régression de drag/drop ni de saisie.
5. **P1 — intégrité SQLite** : inventaire des relations et orphelins, migrations et tests de rollback avant activation des clés étrangères.
6. **P1 — Play Store** : traiter séparément chaque prérequis de publication listé dans `PLAY_STORE_READINESS.md`; un build Release vert ne signifie pas que l'application est publiable.

**Conclusion :** le lot P0 de propagation est livré et validé automatiquement. L'audit global reste ouvert, principalement sur le cycle d'édition partagé, l'UX runtime, l'accessibilité, les performances, la restauration et les prérequis Play Store.
