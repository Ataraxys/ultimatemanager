# Audit global UltimateManager — 31 décembre 2026

**Branche auditée :** `feature/pre-playstore-hardening`  
**Baseline historique :** `05ab2a4` (sections initiales).  
**Ré-audit courant :** code SHA `24ef4d641835bac0ffd2109fb901379a3133f523`, décrit en section 11.  
**Validation de ce code SHA :** workflow #52920975927 — harness 158 PASS / 0 FAIL ; Android Release PASS, 0 warning, 0 error. Aucun test runtime Android déclaré. Les commits ultérieurs sur cette branche mettent à jour la documentation uniquement.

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


---

## 11. Ré-audit complet du HEAD courant — 31 décembre 2026

**Branche :** feature/pre-playstore-hardening  
**HEAD inspecté :** 24ef4d641835bac0ffd2109fb901379a3133f523  
**Workflow :** [#52920975927](https://github.com/Ataraxys/ultimatemanager/actions/runs/52920975927)  
**Harness :** 158 PASS, 0 FAIL. **Build Android Release :** PASS, 0 warning, 0 error.  
**Runtime Android :** NOT RUN. Cette section est une revue statique du code, des XAML, des ViewModels, des services, de SQLite, des sauvegardes, des tests et des documents actifs. Les gestes, performances, TalkBack et zones tactiles ne sont pas déclarés validés sans appareil.

Les sections précédentes restent l'historique des constats à leurs SHA. Cette section décrit le HEAD courant et prévaut pour son état actuel.

### 11.1 Acquis confirmés à préserver

- Identité métier par IDs stables ; libellés facultatifs, modifiables et dupliqués.
- Provenance inter-template SourceFieldDefinitionId (migration v12) et rôles sémantiques SystemRole (migration v13).
- Aperçu de propagation pour tous/contacts sélectionnés, contrôles non destructifs et revalidation transactionnelle.
- Projets Domain, Application et Infrastructure ; tests de frontières.
- Coordinateur SQLite à connexion sérialisée et transactions explicites.
- SaveContactDetails / SqliteContactDetailsRepository assurent une écriture atomique du contact et de ses valeurs dynamiques.
- Compilation XAML stricte, Nullable et SourceGen activés ; build actuel sans warning.
- Manifeste Android avec allowBackup=false et usesCleartextTraffic=false ; chemins et tailles des documents contrôlés.
- EditActionBar est déjà partagé ; AgendaHistoryDetailPage réutilise ClientEditPage pour l'édition de structure.
- Trois thèmes (nature, neon, atlantic) et ressources de couleurs dynamiques déjà en place.

### 11.2 P0 — intégrité des brouillons et promesse Annuler/Enregistrer

**P0.1 — Le focus perdu valide la structure.** Dans ClientEditPage.xaml.cs, OnBlockNameUnfocused et OnFieldNameUnfocused appellent SaveStructureAsync. Cette méthode appelle SaveTemplateChangesAsync, qui persiste la structure et quitte l'état draft. Ensuite CancelStructureEditingAsync appelle CancelStructureDraftAsync, qui ne fait rien si le draft a déjà été validé. Renommer un bloc/champ puis toucher ailleurs peut donc enregistrer avant l'action explicite. Le bouton Annuler peut quitter sans restaurer la structure initiale.  
**Correction :** Unfocused ne modifie que le brouillon en mémoire ; seule l'action explicite Enregistrer/Appliquer persiste. Annuler restaure tout le snapshot structurel. Tester renommage, focus, Annuler, navigation, rechargement et erreur.

**P0.2 — Le mode contenu permet des mutations structurelles hors brouillon.** ClientDetailsViewModel.AddFieldToBlockAsync/DeleteFieldFromBlockAsync appellent ClientDynamicRecordViewModel.AddFieldAsync/DeleteFieldAsync. Hors draft, ces méthodes écrivent immédiatement la structure et lancent une sauvegarde. RecordEditingSession capture les valeurs, pas la structure ; CancelEditingAsync ne peut donc pas annuler ces mutations.  
**Correction :** le mode contenu ne modifie que les valeurs. Conserver le même menu et les mêmes types, mais faire passer Ajouter/Supprimer par le brouillon du mode structure et son Apply/Cancel.

**P0.3 — L'autosave approuvé n'est pas implémenté.** UX_AUDIT.md décrit un autosave débouncé, un état de sauvegarde et une annulation restaurant la baseline. Dans le code courant, ScheduleAutoSave marque surtout les changements en attente et FlushAutoSaveAsync retourne Task.CompletedTask dans les ViewModels examinés. Les parcours reposent encore sur une validation explicite.  
**Correction :** un seul pipeline d'autosave débouncé pour les valeurs ; états En attente / Enregistrement / Enregistré / Échec ; Annuler restaure et persiste la baseline si des valeurs ont déjà été autosauvegardées ; aucun bouton de sauvegarde concurrent. La structure conserve son cycle séparé Apply/Cancel. Garder les transactions structure et valeurs séparées et atomiques, sans transaction globale artificielle.

**P0.4 — Le détail AgendaHistory peut être quitté sans garde dirty.** AgendaHistoryDetailPage.OnCloseClicked navigue directement ; aucun garde OnDisappearing équivalent à ClientDetailsPage n'a été trouvé. Le retour Shell/système peut abandonner des valeurs sans proposer Enregistrer / Abandonner / Rester.  
**Correction :** protéger fermeture, retour Shell et retour système ; attendre toute sauvegarde en cours.

**P0.5 — Les pièces jointes AgendaHistory ont un cycle de commit différent.** AttachDocumentAsync copie le fichier, écrit immédiatement la valeur du champ et lance la sauvegarde. Le document n'appartient pas à la baseline capturée par la session.  
**Correction :** intégrer la pièce jointe au brouillon/rollback ou l'annoncer comme action autonome immédiatement enregistrée, avec état de succès/échec et règle de remplacement explicite.

### 11.3 P1 — cohérence UX/UI

- **Verrouillage Contact :** ClientDetailsViewModel.ToggleBlockLockAsync appelle SetUnlocked séparément pour le bloc et les champs ; AgendaHistory et ClientEdit utilisent SetGroupUnlocked. Aligner le parcours Contact sur la transition atomique pilotée par BlockDefinitionId.
- **Heure 24 h :** MeetingEditorPage utilise TimePicker sans Format="HH:mm" ; le format dépend donc de la culture de l'appareil. Imposer HH:mm et tester saisie, affichage, sauvegarde et rechargement.
- **Zones tactiles :** les styles globaux Button, CheckBox et DatePicker ont un minimum de 44 ; QuietButton ne fixe pas de minimum. AgendaPage a des tuiles de jour de 43 dp de large ; AgendaHistoryDetailPage a des cadenas de 40 × 40. Porter toutes les cibles réelles à 48 × 48 dp.
- **Consultation :** ClientDetailsPage affiche l'identité dans un Entry IsReadOnly ; utiliser un Label en consultation et réserver Entry au mode édition.
- **Libellé accessible :** le crayon AgendaHistory annonce « Modifier le rendez-vous » alors qu'il ouvre l'éditeur de structure ; le renommer en « Modifier la structure de la fiche du rendez-vous ».
- **Accessibilité :** des descriptions sémantiques existent, mais leur couverture XAML, l'ordre de lecture et les parcours TalkBack/Voice Access ne sont pas prouvés.
- **Contraste/typo :** les trois thèmes existent, mais aucun rapport de contraste ou test grande police n'a été produit. Vérifier 4,5:1 pour le texte courant, 3:1 pour les éléments non textuels et un corps de texte d'au moins 12 sp.
- **Identité visuelle :** l'icône utilise le vert #176B57, le splash encore le violet #512BD4 ; aligner l'écran de démarrage sur la marque.
- **Navigation :** AppShell expose Contacts, Agenda et Outils. Groupes/Activités ne doivent pas être ajoutés comme destinations vides ; leur absence reste un écart produit de roadmap.

### 11.4 P1 — architecture et maintenabilité

**Moteur commun : partiellement réalisé.** EditActionBar et RecordEditingSession sont partagés ; ClientEditPage est réutilisé pour la structure d'AgendaHistory. Mais la coordination du contenu reste répartie entre ClientDetailsViewModel, ClientEditViewModel et le code-behind AgendaHistoryDetailPage : baseline, dirty tracking, locks, autosave, rollback, navigation et erreurs ne sont pas orchestrés par un même service.

**Cible :** un service de session de contenu indépendant de MAUI portant baseline, dirty, IDs déverrouillés, autosave et rollback ; des adaptateurs Contact et AgendaHistory traduisent leurs valeurs sans dupliquer le cycle. Garder les règles spécifiques à chaque domaine. MeetingEditorPage édite l'entité Meeting standard : partager composants et conventions de formulaire, sans le forcer dans le moteur de fiche dynamique.

Autres constats :
- Domain/Application/Infrastructure sont de vraies frontières, mais Views/ViewModels et plusieurs services restent dans le projet MAUI ; Clean Architecture partielle.
- ClientEditPage.xaml.cs fait environ 3 393 lignes ; ClientEditViewModel environ 1 389 ; ClientDynamicRecordViewModel environ 1 443. Extraire progressivement le contrôleur d'interactions structurelles (drag/drop, auto-scroll, cibles/payloads) et les orchestrateurs de session, sans refonte cosmétique.
- GoogleMapProvider dans Services/MauiLocationPicker.cs référence LocationPickerPage et Shell.Current : un service de localisation ne doit pas piloter la navigation MAUI. Déplacer la navigation dans Presentation et garder recherche/géocodage derrière des ports.
- MeetingEditorViewModel charge tous les contacts à chaque ouverture et lance LoadContactAddressesForSelectionAsync en fire-and-forget. Ajouter annulation/versionnement, gestion explicite des erreurs et sélection recherchable si le volume augmente.

### 11.5 P1 — performance et persistance

Inventaire des contrôles XAML réels (les propriétés attachées ne sont pas comptées comme des contrôles) :

| Écran | ScrollView | BindableLayout | CollectionView | Boutons | Gesture recognizers |
|---|---:|---:|---:|---:|---:|
| ClientEditPage | 4 | 8 | 0 | 35 | 17 |
| ClientDetailsPage | 2 | 8 | 0 | 22 | 5 |
| TemplateEditorPage | 2 | 5 | 0 | 25 | 9 |
| AgendaHistoryDetailPage | 1 | 2 | 0 | 4 | 2 |
| AgendaPage | 0 | 0 | 2 | 5 | 2 |
| ClientsPage | 0 | 1 | 1 | 4 | 1 |

Les zones dynamiques Contact et Template restent des BindableLayout dans des zones défilantes. Le risque de matérialisation complète est réel pour les grandes fiches, mais aucun ralentissement précis n'est revendiqué sans mesure. Prototyper CollectionView sur 5/20, 15/75 et 30/150 blocs/champs ; ne l'adopter que si drag/drop, saisie, focus, scroll, auto-scroll, Undo/Redo et accessibilité restent conformes.

**Sauvegardes automatiques coûteuses :** AutomaticBackupService sérialise les demandes, mais chaque appel exécute CompleteBackupService.CreateAsync, qui reconstruit le ZIP complet du Workspace et de ses pièces jointes. Plusieurs mutations structurelles appellent ce chemin ; ClientEditPage.OnSaveClicked demande aussi une archive après les sous-opérations qui peuvent déjà en avoir créé une. Coalescer les demandes par opération utilisateur, créer un seul snapshot après un lot cohérent et sortir le travail d'archive du chemin de saisie UI.

**SQLite :**
- Aucun PRAGMA foreign_keys=ON ni contrainte FK SQL/attribut n'a été trouvé dans le code actif examiné. SQLite désactive les FK par défaut. Inventorier les orphelins, définir les relations, migrer et activer le pragma par connexion après validation.
- WAL n'est pas configuré. Ce n'est pas automatiquement un défaut : le coordinateur sérialise déjà les opérations. Mesurer la contention avant de changer le journal.
- Export ZIP complet présent, mais PickAndRestoreAsync reste indisponible : ne pas présenter l'export comme une stratégie complète de reprise.
- allowBackup=false et usesCleartextTraffic=false sont de bons garde-fous. Vérifier les transferts appareil-à-appareil Android 12+ séparément.
- Aucune couche de chiffrement applicatif SQLite/archives n'a été identifiée dans les dépendances examinées ; évaluer le besoin selon le modèle de menace et prévoir la gestion de clés avant toute implémentation.

### 11.6 Carte et fournisseur

La décision produit préfère OpenStreetMap derrière une abstraction ; MauiProgram enregistre GoogleMapProvider/GooglePlaceSearchProvider. Ne pas basculer aveuglément vers le Nominatim public : sa politique interdit l'autocomplétion côté client et limite l'usage à une requête par seconde. Les tuiles publiques OSM n'autorisent pas le préchargement massif ni les cartes hors ligne. Séparer rendu cartographique, recherche d'adresses, géocodage inverse et navigation de la page ; choisir un fournisseur qui offre l'autocomplétion attendue, des conditions compatibles et un coût maîtrisé.

### 11.7 Recommandations graphiques consolidées

- **Répertoire :** titre + recherche immédiatement visible + filtres en chips + compteur ; cartes compactes avec nom, tags, infos utiles et actions contextuelles ; une seule action Ajouter évidente.
- **Consultation Contact :** nom en texte, tags, sections/blocs lisibles ; valeurs comme contenu, pas comme contrôles désactivés ; cadenas discret par bloc ; téléphone/e-mail/carte/document uniquement si pertinents.
- **Édition contenu :** même rendu que consultation ; seuls les champs déverrouillés deviennent éditables ; barre basse commune et état de sauvegarde clair ; aucune commande de structure.
- **Édition structure :** barre supérieure identifiant le mode ; onglets de pages avec petit + ; cartes de blocs/champs et poignée distincte ; panneau bas Bloc / Champ / Liste ; propriétés contextuelles ; aperçu fidèle ; Undo/Redo ; Annuler/Appliquer.
- **Drag :** lift → hover → place ; carte flottante, insertion fine animée, voisins qui s'écartent, une seule cible valide, auto-scroll progressif, alternative « Déplacer vers… ».
- **Agenda :** mois + Aujourd'hui, bande de dates avec cibles 48 dp, cartes montrant heure/objet/contact/statut.
- **Détail rendez-vous :** métadonnées obligatoires regroupées une seule fois ; Summary distinct ; blocs personnalisés ensuite ; pièces jointes et URL en actions explicites.
- **Éditeur rendez-vous standard :** objet, date, début/fin HH:mm, contact recherchable, lieu/adresse, notes et rappel ; barre Enregistrer/Annuler stable.
- **Tokens :** conserver Surface, TextPrimary, TextSecondary, Border, Accent et états sémantiques ; DynamicResource ; corps 14–16 sp, labels secondaires au moins 12 sp, espacement 4/8/12/16/24 dp et cibles 48 dp.

### 11.8 Ordre de correction

| Priorité | Lot | Critère de sortie |
|---|---|---|
| P0 | Retirer les commits sur Unfocused | Renommage, focus, Annuler et rechargement prouvent le rollback intégral |
| P0 | Séparer contenu et structure Contact | Ajouter/Supprimer passent par le brouillon structure ; Annuler restaure tout |
| P0 | Autosave commun du contenu | Un seul pipeline débouncé, statuts exacts, rollback persistant, tests Contact + AgendaHistory |
| P0 | Sortie AgendaHistory et pièces jointes | Retour système protégé ; règle de commit des documents cohérente |
| P1 | Session commune et cadenas groupés | Même baseline/dirty/locks/rollback ; SetGroupUnlocked pour les blocs |
| P1 | 24 h et accessibilité | HH:mm ; cibles 48 dp ; TalkBack/Voice Access |
| P1 | Sauvegarde coalescée | Une archive par opération cohérente |
| P1 | Carte | Navigation sortie du service ; recherche et géocodage séparés ; décision OSM/Google |
| P1 | SQLite | Audit orphelins, migrations FK, pragma activé et tests de rollback/workspace |
| P1 | Virtualisation mesurée | Prototype validé sur appareil sans régression |
| P2 | Maintenabilité/responsive | Découpage par responsabilités ; téléphone/tablette/grande largeur testés |
| P2 | Restauration/chiffrement | Restore transactionnel, pièces jointes, décision de chiffrement/clé |
| P2 | Groups/Activities | Modèle et parcours complets ; aucune destination vide |

### 11.9 Sources officielles consultées

- .NET MAUI performance : https://learn.microsoft.com/dotnet/maui/deployment/performance
- .NET MAUI CollectionView : https://learn.microsoft.com/dotnet/maui/user-interface/controls/collectionview
- .NET MAUI compiled bindings : https://learn.microsoft.com/dotnet/maui/fundamentals/data-binding/compiled-bindings
- .NET MAUI accessibility : https://learn.microsoft.com/dotnet/maui/fundamentals/accessibility
- Android accessibility (48 dp, contrast, text scale, alternatives to gestures) : https://developer.android.com/design/ui/mobile/guides/foundations/accessibility
- Android responsive/adaptive layouts : https://developer.android.com/develop/ui/views/layout/responsive-adaptive-design-with-views
- SQLite foreign keys : https://www.sqlite.org/foreignkeys.html
- SQLite transactions : https://www.sqlite.org/lang_transaction.html
- Android Auto Backup : https://developer.android.com/identity/data/autobackup
- Nominatim usage policy : https://operations.osmfoundation.org/policies/nominatim/
- OSM tile usage policy : https://operations.osmfoundation.org/policies/tiles/

### 11.10 Définition du 100 %

L'audit statique est réconcilié avec le HEAD ci-dessus, mais l'objectif 100 % n'est pas atteint. Il le sera lorsque tous les P0 sont corrigés et testés, les P1 sont corrigés ou explicitement reportés, les recommandations ont des critères d'acceptation, et les parcours tactiles/accessibilité/performance ont été validés sur Android. Le build et le harness verts ne remplacent pas ces preuves.

Aucun chantier Play Store ni génération d'APK par l'agent n'est inclus ; la génération/signature locale reste dans Visual Studio.
