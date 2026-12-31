# Audit de performance — éditeur de fiche dynamique

**État :** diagnostic structurel en cours ; aucun gain runtime revendiqué.  
**Périmètre observé :** `Views/ClientEditPage.xaml`, `Views/ClientEditPage.xaml.cs`, `ViewModels/ClientEditViewModel.cs`, `ViewModels/ClientDynamicRecordViewModel.cs`.  
**Branche :** branche de travail autorisée au moment de l'audit ; ce document ne fige pas son nom.

## 1. Constat vérifié dans le XAML

La zone principale de l'éditeur utilise :
- un `ScrollView` vertical racine ;
- une `VerticalStackLayout` liée à `EditableDynamicBlocks` via `BindableLayout` ;
- dans chaque bloc, une autre `VerticalStackLayout` liée à `Fields` via `BindableLayout` ;
- des listes `Meetings` rendues par BindableLayout dans certains templates ;
- un `ScrollView` horizontal séparé pour les onglets de pages ;
- un `ScrollView` dans le panneau/palette secondaire.

Les collections de blocs et de champs sont donc matérialisées en vues MAUI, sans virtualisation. Le nombre de vues créées croît avec le nombre de blocs et de champs présents sur la page, et chaque champ peut lui-même contenir plusieurs contrôles, bindings et recognizers.

## 2. Référence officielle et interprétation

Microsoft indique que BindableLayout doit être réservé aux petites collections qui ne nécessitent ni défilement ni sélection. L'envelopper dans un ScrollView n'est pas recommandé car il n'y a pas de virtualisation et cela peut entraîner des problèmes de performances.

Référence .NET MAUI 10 :
https://learn.microsoft.com/dotnet/maui/user-interface/layouts/bindablelayout?view=net-maui-10.0

Microsoft recommande CollectionView pour les listes qui nécessitent défilement ou sélection ; CollectionView utilise la virtualisation des contrôles natifs :
https://learn.microsoft.com/dotnet/maui/user-interface/controls/collectionview/?view=net-maui-10.0

Attention : CollectionView ne doit pas être placé dans un ScrollView ou un conteneur qui lui donne une hauteur infinie, car cela peut neutraliser la virtualisation. Référence de performance .NET :
https://devblogs.microsoft.com/dotnet/dotnet-7-performance-improvements-in-dotnet-maui/

## 3. Hypothèse à vérifier

**Hypothèse forte, mais non encore mesurée :** le coût de création et de mesure de l'arbre visuel complet de la fiche contribue à la latence et aux ANR, particulièrement lorsque le drag modifie marges, placeholders, états visuels ou positions des éléments.

Ce constat est structurel et documenté ; il ne prouve pas à lui seul qu'il est la cause unique des crashs observés. Il faut encore mesurer les performances sur un même scénario et collecter Logcat/ANR.

## 4. Options évaluées

### Option A — conserver ScrollView + BindableLayout
- Avantage : stabilité actuelle des éléments, cibles de drag permanentes, faible risque de régression.
- Inconvénient : aucun recyclage/virtualisation ; le coût croît avec la taille de la fiche.
- Conclusion : acceptable temporairement pour des fiches petites, insuffisant comme stratégie de performance si les fiches professionnelles peuvent devenir volumineuses.

### Option B — remplacer le ScrollView racine par un CollectionView avec Header/Footer
- Avantage : virtualisation des blocs et défilement natif ; potentiellement moins de vues réalisées.
- Risques : recyclage des cellules pendant le drag, cibles hors écran non matérialisées, hauteur variable des blocs, champs imbriqués, header/footer, auto-scroll et gestion du hit-testing. Un CollectionView imbriqué dans le ScrollView actuel serait une mauvaise migration et pourrait neutraliser la virtualisation.
- Conclusion : option à prototyper isolément, pas à appliquer aveuglément. Il faut démontrer que les recognizers, le scroll et les destinations restent fiables pendant une réorganisation.

### Option C — liste virtuelle spécialisée avec modèle de disposition
- Avantage : contrôle plus fin de la virtualisation et du modèle lift/hover/place.
- Risques : coût d'implémentation et de maintenance nettement supérieur ; réécriture plus importante du moteur de présentation.
- Conclusion : à considérer uniquement si CollectionView ne permet pas de satisfaire les critères de drag et de virtualisation.

## 5. Règles d'architecture à préserver pendant un prototype

- Ne pas modifier les entités métier, les contrats SQLite ou les valeurs de champs pour une optimisation purement visuelle.
- Garder les règles de déplacement dans le coordinateur / opérations de disposition : blocs au niveau page, champs autonomes au niveau page, champs internes dans leur bloc.
- Ne pas dépendre de l'existence permanente de toutes les vues comme identité métier ; utiliser des identifiants stables.
- Ne pas accepter un dépôt sur une cible invalide ou non matérialisée.
- Conserver une alternative accessible « Déplacer vers… » même si le drag est indisponible.
- Comparer les résultats sur des fiches synthétiques petites, moyennes et grandes.

## 6. Protocole de mesure à exécuter

Pour les mêmes fiches et le même appareil/émulateur :
1. démarrage de l'éditeur et ouverture d'une fiche ;
2. temps d'affichage complet et mémoire/allocations ;
3. nombre de blocs/champs et nombre de vues matérialisées ;
4. fréquence et durée des mesures/layout pendant drag ;
5. fluidité et latence lors du déplacement, y compris auto-scroll ;
6. nombre d'événements DragOver/DragLeave et opérations UI par seconde ;
7. trace Logcat/ANR en cas de blocage.

Scénarios minimum : 5 blocs / 20 champs, 15 blocs / 75 champs, 30 blocs / 150 champs. Ce sont des jeux de test, pas une affirmation sur les limites métier.

## 7. Modifications récentes liées au drag

- Suivi du pointeur centralisé sur le ScrollView racine.
- Auto-scroll conditionnel aux zones périphériques, timer ralenti et non chevauchant.
- Cibles de dépôt distinguées de la cible visuellement active.
- Mise en évidence du champ source ajoutée ; elle reste à vérifier visuellement sur Android.
- Build Android Release et harness de régression du commit `5ef48b4` réussis. Les modifications ultérieures de feedback de champ nécessitent une nouvelle CI.

## 8. Découverte supplémentaire : réorganisation native intégrée à CollectionView

La revue des API .NET MAUI 10 a révélé une capacité importante qui n'avait pas été prise en compte dans la première comparaison : `CollectionView` hérite de `ReorderableItemsView` et expose `CanReorderItems`, `CanMixGroups` et `ReorderCompleted`.

Références :
- API CollectionView et hiérarchie d'héritage : https://learn.microsoft.com/dotnet/api/microsoft.maui.controls.collectionview?view=net-maui-10.0
- API ReorderableItemsView : https://learn.microsoft.com/dotnet/api/microsoft.maui.controls.reorderableitemsview?view=net-maui-10.0
- Implémentation Android MAUI (source) : https://github.com/dotnet/maui/blob/main/src/Controls/src/Core/Handlers/Items/Android/MauiRecyclerView.cs
- Callback Android natif MAUI : https://github.com/dotnet/maui/blob/main/src/Controls/src/Core/Handlers/Items/Android/SimpleItemTouchHelperCallback.cs
- Adaptateur qui déplace les éléments de la source : https://github.com/dotnet/maui/blob/main/src/Controls/src/Core/Handlers/Items/Android/Adapters/ReorderableItemsViewAdapter.cs
- Exemple officiel MAUI : https://github.com/dotnet/maui/blob/main/src/Controls/samples/Controls.Sample/Pages/Controls/CollectionViewGalleries/ReorderingGalleries/UngroupedReorderingGallery.cs

### Ce que fait réellement l'implémentation Android

Le handler Android utilise RecyclerView et AndroidX `ItemTouchHelper`. Le geste de réorganisation démarre par un appui long ; le callback calcule les déplacements et l'adaptateur déplace l'élément dans la source `IList`, puis déclenche `ReorderCompleted`. Le mécanisme natif est donc susceptible de fournir un scroll automatique et une animation de déplacement plus fiables que notre boucle manuelle de DragOver + timer + ScrollToAsync.

### Compatibilité avec les règles UltimateManager

Cette piste est particulièrement intéressante pour la liste page-level : elle contient déjà les blocs et les champs autonomes représentés comme éléments de page. La réorganisation native d'une collection unique peut potentiellement remplacer une partie du drag custom des blocs et champs autonomes.

Mais il y a deux contraintes bloquantes à résoudre avant adoption :
1. `DisplayBlocks` est aujourd'hui une projection `IReadOnlyList` recréée par le ViewModel ; son résultat concret est une `List`. Le handler Android exige une source `IList` pour muter l'ordre. Il faut relier cette mutation à l'ordre de page persistant, sans prendre la liste d'affichage temporaire pour la source de vérité.
2. Les champs internes sont dans une collection imbriquée par bloc. Utiliser un CollectionView vertical dans chaque bloc risque de créer des scrolls imbriqués et une hauteur non bornée. Ne pas faire cela sans prototype isolé et preuve que le scroll racine reste correct.

### Prototype recommandé

1. Tester d'abord un CollectionView racine, dans le Grid de page, à la place du ScrollView vertical + BindableLayout de blocs.
2. Conserver temporairement les champs internes en BindableLayout ; la virtualisation des blocs limite déjà le nombre de formulaires complets construits à l'écran.
3. Alimenter le CollectionView avec une source stable et modifiable ; au ReorderCompleted, réconcilier l'ordre de présentation avec les items de page via les opérations Application existantes, puis recharger la projection.
4. Vérifier comment MAUI traite le long press sur un enfant (poignée, Entry, bouton) et si le geste peut être restreint à la poignée sans casser l'édition.
5. Mesurer le scroll automatique et la fluidité sur Android ; supprimer l'auto-scroll manuel uniquement si le mécanisme natif couvre bien les besoins.
6. Prototyper séparément le déplacement des champs internes. Ne pas imbriquer deux CollectionView verticaux par défaut.

**Décision à ce stade :** le prototype natif CollectionView devient la piste prioritaire à comparer au drag custom, mais pas encore la solution adoptée. Il faut préserver les règles de déplacement et vérifier les interactions réelles avant de remplacer le moteur actuel.

## 9. Détail du prototype natif : source de vérité et limites

L'exemple officiel Android MAUI confirme que le callback natif utilise `IItemTouchHelperAdapter.OnItemMove(fromPosition, toPosition)`. L'adaptateur MAUI récupère la source comme `IList`, retire puis réinsère l'élément, notifie le déplacement et déclenche `ReorderCompleted`. Le handler Android s'appuie sur AndroidX RecyclerView `ItemTouchHelper` et active le démarrage du déplacement par appui long.

Dans UltimateManager :
- `Blocks` et `StandaloneFields` sont des ObservableCollection métier/présentation distinctes ;
- `DisplayBlocks` fabrique une nouvelle `List<DynamicRecordBlockItem>` en projetant les éléments de la page sélectionnée ;
- l'ordre faisant autorité est `DynamicFormTemplatePage.Items`, modifié par `DynamicFormPageLayoutOperations` via `MovePageItemOnSelectedPageAsync` ;
- le déplacement d'un champ interne passe par `MoveFieldToIndexAsync`.

Le prototype doit donc conserver une copie observable de l'ordre page-level pour l'UI, puis traduire le déplacement natif en opération métier avant de recharger la projection. Il ne faut pas persister directement l'ordre de la List d'affichage.

**Autre risque UX :** le handler Android démarre le reorder sur appui long sur l'item ou ses enfants. Cela peut entrer en concurrence avec les champs éditables et les boutons de la fiche. Il faudra tester le comportement réel et éventuellement conserver une poignée dédiée avec un mécanisme de drag natif personnalisé si le long press global perturbe les interactions.

Critères d'acceptation du prototype :
- réorganiser un bloc parmi les blocs sans changer les IDs ni les données ;
- réorganiser un champ autonome au niveau page ;
- interdire le déplacement d'un champ interne hors de son bloc ;
- déplacer une liste agenda uniquement au niveau page, par sa clé ObjectKey stable ; ne jamais l'imbriquer dans un bloc ;
- persister une seule opération métier cohérente et maintenir Undo/Redo pour les templates en brouillon ;
- annuler proprement une réorganisation invalide ;
- auto-scroll fluide vers le haut et le bas ;
- ne pas lancer de drag lors d'une interaction normale avec Entry, bouton, switch ou menu ;
- vérifier le comportement Android avant de retirer le drag custom.

## 10. Instrumentation et validation — 29 décembre 2026

Les mesures de diagnostic ont été ajoutées sans modifier le comportement du chargement :

- `ClientEditPage` journalise les étapes de navigation et de chargement du contact.
- `ClientEditViewModel` sépare le chargement du catalogue, la résolution du record, la sélection du template, le chargement du record dynamique et l'observation des champs.
- `ClientDynamicRecordViewModel` sépare la matérialisation des blocs/champs, le rafraîchissement de l'agenda et le chargement des listes.
- Chaque liste journalise séparément la synchronisation, la lecture des liens et la récupération des fiches/options, avec le nombre d'éléments.
- Les diagnostics sont transmis via un `Action<string>` facultatif ; les ViewModels ne dépendent pas du framework de logging.

Une correction supplémentaire a déplacé la notification `DisplayBlocks` dans `LoadDraftAsync` après la matérialisation complète des collections. Le chargement normal avait déjà reçu la même correction. L'objectif est d'éviter une reconstruction de l'interface sur un état transitoire incomplet.

Validation CI du commit `e69028bb1c104a8f2575ff0db07b8a53113dd660` :
- harness SQLite / Dynamic Forms : **140 assertions PASS, 0 échec** ;
- compilation Android Release : **succès** ;
- contrôles de configuration et sécurité Android Release : **succès**.

La CI ne publie pas d'APK en artifact sur ce workflow : la compilation réussie ne signifie donc pas qu'un APK installable est disponible au téléchargement.

**Limite actuelle :** ces mesures identifient les phases coûteuses du chargement des données, mais ne mesurent pas encore le temps de création/mesure de l'arbre visuel, les allocations UI, le nombre de vues matérialisées, la fluidité du drag ou les ANR. Aucun gain de performance runtime n'est revendiqué à ce stade.

**Étape suivante :** comparer sur Android le rendu actuel à un prototype isolé `CollectionView` page-level, avec les jeux de données 5/20, 15/75 et 30/150 blocs/champs. La source de vérité doit rester `DynamicFormTemplatePage.Items` et les règles de déplacement existantes. Le prototype ne sera adopté que si l'édition des champs, la poignée de drag, le scroll, l'auto-scroll, Undo/Redo et les dépôts invalides restent conformes.

## 11. Audit et durcissement du glisser-déposer — 29 décembre 2026

### Défauts confirmés dans l'implémentation précédente

- Les gestionnaires de déplacement des onglets de page existaient, mais les onglets n'étaient pas réellement raccordés aux gestes de drag/drop.
- Les objets de liste ('agenda-widget', 'agenda') étaient présents dans l'ordre des éléments de page, mais ne disposaient ni d'une poignée dédiée ni d'opérations de réorganisation.
- Le secours Android lisait un GUID à une position fixe du payload sans vérifier s'il s'agissait d'un bloc, d'un champ ou d'une page.
- Une nouvelle session pouvait écraser une session active ; certains gestionnaires de dépôt ne vérifiaient pas systématiquement que la source du payload correspondait à la session active.
- Des identifiants vides pouvaient être considérés comme des cibles ; une session de champ pouvait démarrer sans bloc parent.
- Un dépôt à la position exacte déjà occupée pouvait produire une modification de structure inutile, donc une entrée Undo et une sauvegarde superflues.
- Les indications visuelles décrivaient un dépôt sur le haut/bas des cartes alors que le mécanisme utilise des zones d'insertion dédiées.

### Corrections apportées

- Les onglets de page disposent maintenant d'une poignée visible et de cibles de dépôt ; le déplacement conserve la page sélectionnée et l'ordre est persisté.
- Les blocs, champs autonomes et listes sont réorganisables au niveau page : avant/après un autre élément, vers une autre page et en fin de page.
- Les listes sont identifiées par leur clé ObjectKey stable ; aucun GUID artificiel n'est inventé. Elles ne peuvent pas être déplacées à l'intérieur d'un bloc.
- Les champs internes restent limités à leur bloc parent ; un champ interne ne peut pas être déposé sur une page, un bloc différent ou une liste.
- Le coordinateur n'autorise qu'une seule session à la fois, valide le type et l'identité de la source, impose un parent aux champs internes et rejette les identifiants/cibles invalides.
- Le payload texte de secours Android vérifie le type avant d'interpréter un identifiant. Lorsqu'une propriété personnalisée et le payload texte sont tous deux présents, leurs valeurs doivent correspondre.
- Les dépôts qui ne changent pas réellement l'ordre sont des no-op : ils ne sauvegardent pas et ne créent pas d'entrée Undo.
- Les zones d'insertion et la fin de page déclenchent un défilement automatique progressif au bord vertical de la fiche ; les onglets défilent horizontalement lorsque le pointeur approche de leurs bords. Le défilement s'arrête à la sortie de la zone, à la fin de la session ou à la limite du contenu.
- Les sessions se terminent aussi lors d'une annulation ou d'un dépôt invalide ; les surbrillances et états d'édition sont nettoyés.
- Les contrôles et libellés de mode structure ont été clarifiés pour décrire les vraies zones de dépôt.

### Tests automatisés

Le harness comporte maintenant **151 assertions PASS, 0 échec**, dont 15 tests de glisser-déposer couvrant notamment :

- règles de cibles bloc/champ/liste ;
- fin de bloc et fin de page ;
- réorganisation des pages et des éléments page-level ;
- déplacement de listes avec conservation de leur clé ;
- payload Android et rejet des types/identifiants invalides ;
- sessions concurrentes et remise à zéro ;
- no-op pour les dépôts à la position courante ;
- calcul du défilement automatique progressif.

La compilation Android Release a réussi sur le commit précédent 55955e1713e6525e427b6171ef826bc06293897e, avec les contrôles de configuration et sécurité Release au vert. La validation CI du présent commit doit confirmer l'ensemble des derniers ajustements.

### Validation manuelle encore nécessaire sur Android

La compilation ne prouve pas à elle seule que les gestes sont parfaits sur appareil. Il reste à vérifier :

1. déplacer un onglet vers un autre, puis confirmer l'ordre après fermeture/réouverture ;
2. déplacer un bloc, un champ autonome et une liste entre les autres éléments page-level ;
3. déplacer une liste vers une autre page et en fin de page ;
4. déplacer un champ interne avant/après un autre champ du même bloc, puis en fin de bloc ;
5. vérifier qu'un champ interne ne sort jamais de son bloc ;
6. annuler un drag, déposer hors cible et déposer sur une cible invalide : aucun état visuel ne doit rester bloqué ;
7. déplacer un élément dans une fiche longue en vérifiant l'auto-scroll vertical et horizontal ;
8. vérifier que les interactions normales avec Entry, boutons, menus et onglets ne déclenchent pas un drag involontaire ;
9. vérifier Undo/Redo et la conservation des valeurs après chaque famille de déplacement.

**Limite à conserver explicitement :** aucune validation tactile sur appareil n'a encore été effectuée dans cette passe. Le glisser-déposer est mieux couvert et compilé, mais il ne doit pas être qualifié de « parfait » avant ces essais. Le risque de virtualisation et de coût du ScrollView + BindableLayout reste également distinct : le prototype CollectionView n'a pas été adopté et aucun gain de performance runtime n'est revendiqué.


## 12. Audit du cycle d'édition des rendez-vous et des verrous — 31 décembre 2026

### État vérifié au début de cette passe

- Branche de travail : `feature/pre-playstore-hardening`.
- HEAD observé : `1fc49e62aa725af13ca347723ddfeb681eca3a61` (`fix: make optional appointment URL field id nullable`).
- Workflow GitHub Actions #3592 associé à ce HEAD : harness SQLite / Dynamic Forms **FAIL** ; build MAUI Android Release **SUCCESS**. Les contrôles Release du job Android sont passés.
- La cause du FAIL du harness n'est pas disponible dans les éléments de diagnostic récupérés. Elle doit être extraite des logs du job avant toute attribution de cause.
- Le build Android vert ne compense pas l'échec du harness et ne valide pas les parcours runtime.

### Constats de revue de code — rendez-vous / historique agenda

- `RecordEditingSession` centralise une baseline de valeurs par identifiant de champ, les champs déverrouillés et le calcul de dirty.
- La projection `AgendaHistoryBlockItem` observée ne transporte pas de `BlockDefinitionId` stable ; elle expose notamment le nom, les champs et l'état `IsUnlocked`.
- Le gestionnaire de cadenas de bloc propage l'état aux champs et appelle le suivi de déverrouillage par collection d'IDs de champs ; le suivi de groupe par ID de bloc n'est donc pas raccordé à ce parcours.
- La capture des valeurs de session commence par les valeurs des cellules dynamiques, puis réinjecte certaines propriétés historiques de l'item (Report, Comments, Url) à partir de `_item`. Cette double représentation constitue un risque de source de vérité concurrente.
- En particulier, si une cellule Comments est modifiée avant que `_item.Comments` soit synchronisé, une nouvelle capture peut relire l'ancienne propriété et masquer le changement dans le calcul dirty. C'est un **risque déduit du flux de code**, pas un défaut runtime reproduit à ce stade.
- Certains chemins de lecture de l'historique agenda recherchent encore des champs par libellé. Cette compatibilité historique doit être isolée ; les parcours actifs doivent résoudre les champs système par IDs/rôles stables.

### Exigences de correction et critères d'acceptation

1. Chaque projection de bloc UI doit transporter le véritable ID stable de sa définition. Le nom, l'icône, le libellé et l'ordre restent de simples métadonnées de présentation.
2. Le verrouillage/déverrouillage d'un groupe doit être piloté par `BlockDefinitionId`, puis propager l'état aux champs de ce bloc. Les champs indépendants conservent leur verrouillage individuel. Aucun rapprochement par nom/libellé n'est autorisé.
3. Une session d'édition possède une baseline unique, capturée avant le premier changement. Déverrouiller plusieurs blocs ne doit ni remplacer cette baseline ni créer plusieurs cycles concurrents.
4. Le dirty tracking doit comparer les valeurs éditables courantes par FieldId, sans réinjecter une propriété historique potentiellement obsolète. Toute synchronisation vers les propriétés de compatibilité doit se faire dans un ordre explicite et testé.
5. Pour Report, Comments et Url, documenter une source de vérité unique par champ et un adaptateur de compatibilité explicite si une propriété historique doit rester synchronisée. Les valeurs dynamiques persistées ne doivent pas être écrasées par une copie stale.
6. La sauvegarde doit lire la même source de vérité que le dirty tracking ; après succès, synchroniser les projections historiques, rafraîchir la baseline et remettre dirty à false. En cas d'échec, conserver les modifications et l'état dirty.
7. Annuler restaure la baseline de la session sans fermer l'écran. Naviguer, changer de page ou rouvrir le rendez-vous ne doit perdre aucune valeur ni déclencher une sauvegarde concurrente.
8. Les champs système agenda (client, date, horaires, titre, statut, localisation, notes, commentaires, documents et URL) sont résolus par IDs persistés/rôles explicites. Le libellé ne sert jamais de clé ; tout fallback legacy doit être limité à une migration ou à une lecture de compatibilité identifiée.
9. L'Agenda reste un type de Liste sélectionnable dans l'éditeur de structure. Il ne devient pas un champ spécial injecté dans les pages ni un bloc métier ordinaire. Sa clé ObjectKey reste son identité d'élément de liste.
10. L'UX conserve des commandes compactes et contextuelles ; le menu d'ajout permet de choisir explicitement Bloc, Champ ou Liste, avec Agenda parmi les types de Liste.

### Tests obligatoires avant de rouvrir les tests manuels

- Modifier Comments dans la cellule dynamique et vérifier dirty immédiatement, avant toute sauvegarde.
- Répéter pour Report et Url, y compris valeur vide, valeur modifiée puis restaurée à l'original.
- Déverrouiller deux blocs, modifier des champs dans chacun, vérifier une baseline commune, une sauvegarde cohérente et une annulation complète.
- Vérifier le verrouillage par BlockDefinitionId avec des blocs aux noms identiques, renommés ou sans libellé.
- Vérifier les champs système avec libellés vides/dupliqués et IDs distincts.
- Injecter une erreur de sauvegarde : dirty reste vrai, les valeurs restent visibles et une nouvelle tentative est possible.
- Fermer/réouvrir le rendez-vous après sauvegarde et après annulation ; comparer les valeurs persistées, pas seulement les propriétés UI.
- Ajouter les tests de régression au harness et conserver une revue des bindings XAML.

### Décision de validation

Aucun test tactile utilisateur ne doit être demandé tant que le harness du HEAD courant n'est pas vert. La validation Android Release doit également être verte sur le SHA exact du lot. Après ces deux validations, seulement, ouvrir une passe runtime ciblée sur les cadenas, dirty, sauvegarde, annulation et réouverture. Aucune validation runtime n'est revendiquée dans cet audit.


### Complément après récupération des logs CI #3592 — 31 décembre 2026

Les logs du job `SQLite and dynamic forms regression harness` ont finalement été récupérés. Le FAIL n'est pas lié au nouveau cycle agenda décrit ci-dessus : deux scénarios de propagation de templates échouent.

- `61_SYSTEM_TEMPLATE_AND_BULK_PROPAGATION` échoue dans `SqliteContactTemplateDistributionRepository.ApplyReusableAsync`, ligne 131.
- `64_TEMPLATE_APPLIES_ONLY_TO_SELECTED_CLIENTS` échoue dans le même garde-fou, ligne 131.
- Message observé : propagation suspendue parce que l'ancien modèle privé du contact ne contient pas de correspondance d'identité entre ses champs et le modèle réutilisable ; les valeurs existantes sont conservées et aucune migration par libellé n'est autorisée.
- Le reste des assertions visibles dans le log passe ; le résultat final est `failed=2`.

**Interprétation prudente :** le garde-fou empêche une migration destructive ou ambiguë, ce qui est cohérent avec l'invariant d'identité par ID. Les logs seuls ne permettent pas de conclure si les deux fixtures de test sont devenues obsolètes, si une étape de préparation/mapping manque, ou si un cas de compatibilité légitime n'est pas couvert. Ne pas supprimer le garde-fou et ne pas réintroduire de migration par libellé pour faire passer les tests.

**Prochaine analyse obligatoire :** examiner les données/fixtures créées par les tests 61 et 64, les IDs privés et réutilisables, ainsi que le chemin de préparation/migration avant `ApplyReusableAsync`. Décider si les tests doivent construire une correspondance d'identité valide, si une migration explicite et déterministe par provenance existe, ou si le code bloque à tort un scénario compatible. Ajouter un test négatif garantissant la conservation des valeurs quand aucune correspondance sûre n'existe. Rejouer le harness complet après correction.


### Précision sur les fixtures des deux échecs — revue du code de test

La lecture des lignes de test confirme que les deux scénarios créent des valeurs dynamiques dans des modèles privés avant d'appeler la propagation :

- Le scénario 61 crée deux contacts avec `CreateClientWithDraftAsync` et une valeur Email, puis crée un troisième record avec une valeur Email avant `ApplyTemplateToAllClientsAsync`.
- Le scénario 64 crée trois contacts avec `CreateClientWithDraftAsync` et une valeur dans leur ancien champ Note, puis applique le nouveau modèle uniquement aux premier et troisième contacts.
- Dans `SqliteContactTemplateDistributionRepository.ApplyReusableAsync`, le code rejette actuellement tout record dont `oldValues.Count > 0`, avec le message d'absence de correspondance d'identité. Le rejet est donc inconditionnel dès qu'une valeur dynamique existe ; le code consulté ne tente pas de résoudre un mapping source explicite dans ce bloc.

La cause immédiate est confirmée : les tests attendent une propagation de modèles privés contenant des valeurs, alors que le garde-fou courant refuse toute propagation de ce type en l'absence de mapping d'identité utilisable. La cause de conception reste à trancher : vérifier si un mapping stable source→clone est déjà persisté ailleurs ou s'il manque un contrat de provenance. La correction ne doit ni supprimer le garde-fou ni rapprocher les champs par libellé/type. Si aucun mapping fiable n'existe, les scénarios doivent expliciter le comportement produit attendu et couvrir séparément la conservation/refus ; ne pas réécrire les attentes uniquement pour rendre la CI verte sans validation du propriétaire.


## 12. Re-audit global — 31 décembre 2026

### État actuel de l'éditeur

L'inventaire statique des écrans principaux confirme que les collections dynamiques de blocs et champs sont encore rendues sans virtualisation dans les écrans Contact :
- `ClientEditPage` : 6 ScrollViews, 8 BindableLayouts, aucun CollectionView ;
- `ClientDetailsPage` : 2 ScrollViews, 8 BindableLayouts, aucun CollectionView ;
- `TemplateEditorPage` : 2 ScrollViews, 5 BindableLayouts, aucun CollectionView ;
- `AgendaHistoryDetailPage` : 1 ScrollView, 2 BindableLayouts, aucun CollectionView ;
- `AgendaPage` utilise 6 CollectionViews pour ses listes principales.

Les DataTemplates des neuf écrans inspectés déclarent tous `x:DataType`. Le projet n'active toutefois pas `MauiStrictXamlCompilation`. Il faut activer ce contrôle dans un lot dédié et corriger les warnings avant de le rendre bloquant.

### Recommandation technique

La documentation Microsoft réserve BindableLayout aux petites collections qui ne nécessitent ni défilement ni sélection ; elle recommande CollectionView lorsque la virtualisation est nécessaire. Le prototype CollectionView reste donc justifié, mais il doit prouver avant adoption :
- déplacement intra-bloc et inter-page conforme aux règles métier ;
- zones de dépôt, auto-scroll, annulation et restauration ;
- aucune perte de focus, de saisie ou d'état de verrouillage ;
- comportement stable avec 50, 100 et 250 champs ;
- navigation clavier/lecteur d'écran et grandes polices.

Ne pas migrer toutes les vues d'un coup et ne pas annoncer un gain sans mesures sur appareil réel.

### Drag-and-drop et accessibilité

La documentation .NET MAUI décrit le geste comme un appui long suivi du déplacement. Les zones de dépôt doivent expliciter les opérations autorisées ; l'opération acceptée par défaut est Copy, donc les destinations interdites doivent explicitement refuser le drop. Les tests Android doivent couvrir la fin, l'annulation, la navigation et les exceptions.

Les contrôles icon-only du Template Editor, de la bibliothèque de templates et de l'éditeur de liste n'ont pas encore de descriptions sémantiques explicites dans leur XAML. Une revue TalkBack/Voice Access est requise.

### Dette supprimée pendant cette passe

La fonction locale `ResolveConfiguredBlock` inutilisée dans `AgendaListPresetService` a été supprimée afin de ne pas conserver de code mort ni de warning CS8321.

### Références officielles

- BindableLayout : https://learn.microsoft.com/dotnet/maui/user-interface/layouts/bindablelayout?view=net-maui-10.0
- CollectionView : https://learn.microsoft.com/dotnet/maui/user-interface/controls/collectionview/?view=net-maui-10.0
- Drag and drop : https://learn.microsoft.com/dotnet/maui/fundamentals/gestures/drag-and-drop?view=net-maui-10.0
- Compiled bindings : https://learn.microsoft.com/dotnet/maui/fundamentals/data-binding/compiled-bindings?view=net-maui-10.0
- Accessibility : https://learn.microsoft.com/dotnet/maui/fundamentals/accessibility?view=net-maui-10.0


## Validation et corrections complémentaires — 31 décembre 2026

**HEAD validé :** `e9ad26cd522953f20aaa57fa86b39f2ef9bf4461` sur `feature/pre-playstore-hardening`.

Le workflow GitHub Actions #52917281512 est terminé avec les deux jobs verts sur ce SHA :
- `SQLite and dynamic forms regression harness` : **SUCCESS**.
- `MAUI Android Release build` : **SUCCESS**.

Corrections livrées depuis le relevé précédent :
1. Le verrouillage des blocs dans `ClientEditViewModel` passe par `RecordEditingSession.SetGroupUnlocked` avec le `BlockDefinitionId` stable et les IDs de champs du bloc. Le verrouillage et le déverrouillage du groupe sont suivis ensemble.
2. Les choix de destination de page dans `TemplateEditorPage` et `ClientEditPage` sont indexés ; deux pages portant le même titre ne sont donc plus confondues par une résolution sur le libellé.
3. Le collage d'un champ dans un bloc cible utilise l'élément de destination sélectionné dans la liste indexée, et non le nom du bloc comme clé.
4. Le test `EDIT_01_SHARED_SESSION_SNAPSHOT_LOCKS_ROLLBACK` vérifie maintenant le contrat de verrouillage groupé sans demander une seconde transition sur un groupe déjà reverrouillé.

Le premier passage du harness sur le commit précédent avait révélé une assertion obsolète dans ce scénario. Elle a été corrigée, puis le harness complet a été rejoué avec succès sur le SHA ci-dessus. Il ne s'agit pas d'une suppression de contrôle de production.

**Limites restantes :** les deux jobs verts prouvent le harness automatisé et la compilation Android Release, pas les gestes tactiles, TalkBack, l'auto-scroll, la saisie réelle ni le cycle d'édition sur appareil. Aucun APK installable n'est produit par ce workflow. La validation runtime Android reste donc **NOT RUN**.


---

## Ré-audit performance — HEAD courant, 31 décembre 2026

**Workflow #52920975927 :** harness 158 PASS / 0 FAIL ; build Android Release PASS / 0 warning / 0 error. Aucun profilage runtime sur téléphone dans cette passe.

| Écran | ScrollView | BindableLayout | CollectionView |
|---|---:|---:|---:|
| ClientEditPage | 4 | 8 | 0 |
| ClientDetailsPage | 2 | 8 | 0 |
| TemplateEditorPage | 2 | 5 | 0 |
| AgendaHistoryDetailPage | 1 | 2 | 0 |
| AgendaPage | 0 | 0 | 2 |
| ClientsPage | 0 | 1 | 1 |

Les zones dynamiques Contact/Template restent en BindableLayout dans des zones défilantes. Le risque de matérialisation complète existe pour les grandes fiches ; cela justifie un prototype mesuré, pas un remplacement aveugle.

AutomaticBackupService sérialise les demandes, mais chaque appel reconstruit le ZIP complet du Workspace et de ses pièces jointes. Plusieurs mutations structurelles appellent ce chemin ; le bouton de sauvegarde ClientEditPage demande aussi une archive après les sous-opérations qui peuvent déjà en avoir créé une. Recommandation : coalescer les demandes par opération utilisateur et produire un seul snapshot après un lot cohérent.

Protocole de mesure sur appareil réel :
- démarrage à froid et première interaction ;
- répertoire, recherche, filtres ;
- ouverture d'une fiche à 5/20, 15/75 et 30/150 blocs/champs ;
- saisie dans les types de champs ;
- scroll, drag/drop, auto-scroll, Undo/Redo et changement de page ;
- sauvegarde/annulation et création d'archive ;
- mémoire, allocations, frame jank et ANR.

Comparer avant/après dans les mêmes conditions. Ne pas déclarer de gain sans mesure reproductible.
