# Préparation Google Play — critères de sortie

Ce document suit les conditions de publication de la première version Android. Un élément « bloquant » ne doit pas être considéré comme validé sur la seule base d'une compilation.

## Bloquants avant publication

- [ ] **Identifiant Android définitif** : remplacer `com.companyname.ultimatemanager` dans `UltimateManager.csproj` par l'identifiant de package choisi définitivement. Il ne doit plus changer après la première publication.
- [x] **Garde-fou de livraison** : le build reste libre en développement, mais `-p:PlayStoreRelease=true` refuse une livraison si l’identifiant est encore celui du modèle ou si le keystore, l’alias et les mots de passe de signature ne sont pas fournis. Le workflow affiche aussi les propriétés Android résolues sans produire d’artefact.
- [ ] **Version de publication** : choisir la version destinée à la première livraison puis incrémenter `ApplicationVersion` pour chaque livraison. Le garde-fou refuse désormais les codes non positifs et une version commerciale vide.
- [x] **Target SDK** : `AndroidTargetSdkVersion=36` est fixé explicitement dans `UltimateManager.csproj`, vérifié comme propriété MSBuild résolue par la CI et utilisé lors du build Android Release. `SupportedOSPlatformVersion` définit le minimum pris en charge, pas le Target SDK.
- [ ] **Signature** : configurer le keystore de publication dans les secrets CI, vérifier l'empreinte et tester une mise à jour signée d'une installation précédente. Ne jamais committer le keystore ni ses mots de passe.
- [ ] **Clé Google Maps** : restreindre la clé par application Android, certificat de signature, API et quotas. Vérifier les clés de debug et release séparément. Une clé intégrée à l'application est extractible. Voir [la procédure de configuration et de contrôle](GOOGLE_MAPS_API_KEY_SETUP.md) ; une compilation sans clé ne valide pas les cartes.
- [ ] **Sauvegarde / restauration** : l'export ZIP complet existe, mais `PickAndRestoreAsync` n'est pas implémenté. Ne pas annoncer une restauration disponible. Implémenter et tester une restauration transactionnelle avec staging, validation de toutes les sections et pièces jointes, sauvegarde pré-restauration, rollback et isolation Workspace.
- [ ] **Protection des données au repos** : SQLite et l'archive ZIP ne sont pas chiffrés par les implémentations actuellement identifiées. Définir une stratégie de chiffrement et de gestion de clés Android avant de stocker des données professionnelles réelles. Ne pas ajouter SQLCipher sans plan de migration des bases existantes et test de récupération.
- [ ] **Déclaration de confidentialité / Data safety** : inventorier les données collectées, stockées, partagées et les SDK tiers. Faire correspondre la fiche Google Play à la réalité de l'application et à la politique de confidentialité publiée.
- [ ] **Permissions** : justifier chaque permission Android, vérifier les demandes runtime et tester refus, révocation et absence de permission.

## Corrections déjà appliquées sur la branche de préparation

- [x] Désactivation de la sauvegarde Android automatique du répertoire privé (`android:allowBackup="false"`).
- [x] Suppression du partage externe automatique de la sauvegarde lors d'une modification ordinaire. Le partage doit rester une action explicite.
- [x] Mise à jour des documents d'architecture pour refléter le catalogue de migrations versionné et l'état réel du fournisseur cartographique.

## Vérifications techniques à obtenir

- [x] Build Android Release du HEAD contrôlé par GitHub Actions (compilation uniquement, sans génération ni publication d'artefact de distribution).
- [x] Validation des archives ZIP bornée (nombre d’entrées, taille décompressée cumulée/individuelle, taux de compression et chemins/sections autorisés) pour limiter les archives malveillantes ou accidentellement démesurées.
- [x] Harness SQLite / formulaires dynamiques sur le HEAD contrôlé : 117 scénarios déclarés, `RESULT failed=0` (117 PASS).
- [ ] Test d'installation propre sur appareil Android réel.
- [ ] Test de mise à jour depuis la version précédente, avec conservation des données.
- [ ] Test des migrations depuis une base issue d'une version antérieure représentative.
- [ ] Test tactile des parcours principaux : création/modification de contact, formulaire dynamique, drag-and-drop, agenda, sélection d'adresse, import contacts.
- [ ] Test export, partage explicite et restauration de sauvegarde (ce dernier reste bloqué tant que le parcours n'est pas implémenté).
- [x] Classification automatisée des erreurs Google Places/Geocoding, rejet local d'une clé absente et délai HTTP partagé de 20 secondes.\n- [ ] Vérification sur appareil du comportement hors ligne, des quotas, des restrictions de clé et des messages UX.
- [ ] Vérification des notifications, de leur permission et du comportement après redémarrage.
- [ ] Vérification de l'absence de secrets dans l'APK/AAB, les logs CI et le dépôt.

## Risques connus à traiter

- La propriété statique `App.Services` a été supprimée de `App.xaml.cs` après vérification des consommateurs applicatifs sur la branche. Les pages et factories contrôlées utilisent l'injection constructeur ; le test runtime des routes Shell reste à effectuer sur appareil.
- Les classes `ClientEditPage.xaml.cs`, `ClientDynamicRecordViewModel` et `ClientEditViewModel` restent volumineuses. Le découpage doit être progressif et protégé par des tests de non-régression.
- `GooglePlaceSearchProvider` distingue maintenant les erreurs HTTP Google, les refus d'accès, les quotas, les indisponibilités et l'absence de résultats. La clé absente est rejetée avant l'appel réseau et le client HTTP partagé est borné à 20 secondes. Restent à valider sur appareil les messages UX, les restrictions de clé par package/certificat et les scénarios hors ligne.
- Les migrations sont centralisées dans `SqliteMigrationCatalog` et `SqliteMigrationRunner`; la couverture du catalogue ne remplace pas un essai sur des bases utilisateur réelles.
- Le run GitHub Actions `50748451330` associé au HEAD `c9a4637f96a62df25c12566cb0ce024faab41633` a terminé avec succès pour les deux jobs (Android Release et harness SQLite). Les étapes et conclusions des jobs ont été consultées ; le build comportait alors trois avertissements CS8622 sur les handlers Shell, corrigés dans une tranche ultérieure.

## Résultats de l'audit composition MAUI / démarrage (21 décembre 2026)

### Constats confirmés

- Le point de composition est centralisé dans `MauiProgram.CreateMauiApp`, ce qui est une bonne base. Les repositories SQLite et le coordinateur sont enregistrés en singleton ; les pages et ViewModels principaux sont enregistrés en transient.
- À la date de cet audit initial, plusieurs pages utilisaient encore `App.Services`. Cette dette a depuis été résolue : la propriété statique et son affectation ont été supprimées, les pages et factories contrôlées utilisent l'injection constructeur, et le harness interdit désormais toute réintroduction de `App.Services` dans les sources C# de production.
- `SqliteLocalWorkspaceContext` lance `InitializeAsync` dans son constructeur et mémorise la Task. Les appels à `EnsureInitializedAsync` attendent bien cette tâche, mais le démarrage asynchrone implicite rend le moment de l'initialisation moins explicite et impose de vérifier que tous les consommateurs attendent l'initialisation avant d'utiliser `WorkspaceId`.
- `SQLiteDatabaseCoordinator` centralise une connexion, un verrou asynchrone et l'initialisation lazy. Cette responsabilité est cohérente et ne justifie pas une réécriture sans preuve de défaut.
- `GooglePlaceSearchProvider` convertit les réponses HTTP non réussies en résultats vides ou `null`. Cela masque les erreurs de configuration, quota et réseau. L'évolution doit préserver les contrats existants et permettre à l'interface d'afficher un état d'erreur compréhensible.

### Ordre de refactoring recommandé

1. Cartographier les routes Shell, les constructeurs et les créations manuelles de pages modales.
2. Introduire des factories/navigation services typés pour les pages modales qui reçoivent des paramètres ou callbacks.
3. Migrer une page à la fois vers l'injection constructeur, avec tests de navigation et de création de page ; vérifier explicitement l'activation DI des routes Shell sur la cible MAUI.
4. Rendre l'initialisation Workspace explicitement orchestrée et tester démarrage à froid, échec de migration et annulation.
5. Faire évoluer les contrats de recherche de lieux pour distinguer résultat vide et erreur, puis adapter l'UX.

### Première tranche de refactoring appliquée

- `AgendaPage` reçoit désormais `MeetingEditorPageFactory` par constructeur et ne consulte plus `App.Services`.
- La factory crée un ViewModel de rendez-vous neuf, charge le rendez-vous/contact demandé, applique la date initiale pour une création depuis l'agenda et transmet le callback d'actualisation.
- Le comportement de création depuis le jour sélectionné et de modification d'un rendez-vous est conservé dans le code ; la validation runtime reste à faire.
- La factory est enregistrée dans `MauiProgram`. `ClientDetailsPage` et `ClientEditPage` reçoivent maintenant leurs dépendances par constructeur ; leurs résolutions directes via `App.Services` ont été retirées.
- `ClientDetailsPage` réutilise la factory pour ouvrir l'éditeur de rendez-vous avec l'ID du client et le callback de rafraîchissement de ses rendez-vous.
- `ClientEditPage` reçoit le service client, le service de sauvegarde automatique et les factories de rendez-vous et de sélection de clients. Le client exclu lors de la propagation depuis une fiche est transmis explicitement à la factory ; la page modale continue de recevoir les mêmes services applicatifs.
- `TemplatesPage` utilise désormais `TemplateClientSelectionPageFactory` au lieu de résoudre trois services avec `App.Services` et de construire directement la page modale.
- `TemplateClientSelectionPageFactory` centralise la construction de la page modale, son modèle réutilisable et l'éventuel client à exclure. Elle est enregistrée en singleton dans `MauiProgram` ; les services injectés sont eux-mêmes enregistrés dans le conteneur.
- Les routes Shell restent déclarées par type (`Routing.RegisterRoute`). L'activation des constructeurs injectés doit être confirmée par compilation et test de navigation sur appareil ; aucune validation runtime n'est revendiquée à ce stade.
- Les quatre pages migrées ne contiennent plus de référence à `App.Services`. La propriété statique ne peut toutefois pas encore être supprimée sans rechercher et migrer les autres usages dans l'ensemble du projet.

## Résultats de l'audit persistance / sécurité (21 décembre 2026)

### Constats confirmés

- Le coordinateur SQLite sérialise les accès à une connexion unique et les migrations sont exécutées dans une transaction avec historique versionné. C'est une base saine, mais cela ne remplace pas les essais de migration sur des bases réelles.
- Les lignes Dynamic Forms déclarent plusieurs index utiles (WorkspaceId, TemplateId, EntityRecordId, FieldDefinitionId, etc.). En revanche, les row models inspectés ne déclarent pas de clés étrangères SQLite ni de contraintes uniques métier pour les relations record/template/champ. Les repositories doivent donc continuer à faire les contrôles applicatifs ; un audit d'intégrité des données existantes reste nécessaire.
- Les repositories de brouillons et de distribution de modèles effectuent leurs écritures dans des transactions. La distribution filtre les contacts et les records par Workspace et vérifie que le modèle source appartient au Workspace demandé. Les records orphelins ou dont le contact externe n'appartient pas à cet espace sont ignorés.
- La distribution de modèles remplace les définitions privées des fiches et migre les valeurs en s'appuyant sur le couple (type de champ, libellé normalisé). Les doublons historiques ambigus sont volontairement ignorés. Ce comportement doit être couvert par des tests de conservation des données sur des cas réels avant publication ; une transaction ne garantit pas à elle seule l'absence de perte fonctionnelle.
- L'export complet capture les sections dans une lecture SQLite sérialisée et filtre les données par Workspace. Les valeurs sont également filtrées sur les IDs de records et de champs exportés. Il faut encore vérifier explicitement les relations croisées record/template/field dans un audit d'intégrité, notamment pour les bases anciennes ou altérées.
- La sauvegarde complète inclut les pièces jointes dans l'archive, mais l'archive ZIP n'est pas chiffrée. L'export JSON historique des clients existe également dans le stockage privé. Aucun mécanisme de restauration complète n'est disponible.
- Le manifeste Android contient `allowBackup="false"` et les permissions déclarées incluent réseau, contacts, notifications, vibration, réveil et redémarrage. La justification produit et le parcours runtime de chacune restent à vérifier sur appareil.

### Points à ne pas modifier sans plan de migration

- Ne pas introduire de clés étrangères ou de contraintes uniques par simple modification des row models : il faut d'abord inventorier les doublons et orphelins existants, définir la réparation, puis tester une migration réversible sur des copies de bases historiques.
- Ne pas chiffrer SQLite ou les archives en place sans définir la gestion des clés, la récupération après réinstallation, l'export utilisateur et la migration des données existantes.
- Ne pas implémenter une restauration ZIP directement dans la base active. Le futur parcours doit valider intégralement le manifeste, les versions, les chemins d'attachements, les tailles et les relations avant bascule atomique, avec sauvegarde préalable et rollback.

### État CI au contrôle du 22 décembre 2026

- HEAD validé : `dc767ab6f45bc45a6e4e9571b5a012a63e5d54ed` sur `feature/pre-playstore-hardening`.
- Run GitHub Actions de référence : `51126609625`, conclusion globale `success`.
- Job Android Release : `success`. La propriété résolue `AndroidTargetSdkVersion` vaut `36` et la compilation MAUI Android Release a réussi.
- Job SQLite / formulaires dynamiques : `success`, `RESULT failed=0`, avec 117 scénarios PASS.
- Le workflow vérifie aussi que le préflight Play Store refuse le package placeholder, un Target SDK 35 et une configuration de signature incomplète.
- Cette CI ne constitue pas une publication Play Store : elle n'utilise pas le package définitif, la vraie clé Google Maps ni le keystore de release, et ne valide pas les parcours sur appareil.

## Règle de décision

La publication est autorisée uniquement lorsque tous les bloquants sont résolus ou qu'une décision explicite et documentée accepte le risque. Une sauvegarde exportable sans restauration testée ne constitue pas un plan de reprise après incident.

### Correction du cycle de vie Shell et du changement de thème (21 décembre 2026)

- Le gestionnaire ThemeChanged dans App.xaml.cs recréait un nouvel AppShell et remplaçait Window.Page à chaque changement de thème. Cette opération pouvait réinitialiser la navigation et perdre le contexte de la page courante alors que ThemeService met déjà à jour les ressources de l'application en place.
- Le Shell est désormais créé une seule fois au démarrage et conservé en lecture seule. Le thème sauvegardé est appliqué avant sa création ; les changements ultérieurs de palette ne remplacent plus la racine de navigation.
- La correction est volontairement limitée au cycle de vie UI. La propriété statique App.Services est conservée pour compatibilité tant que l'inventaire exhaustif de ses usages n'a pas été vérifié sur cette branche. Sa suppression reste un chantier distinct.
- Validation attendue : build Android Release et harness SQLite sur le commit qui contient cette correction. Aucun test runtime de changement de thème/navigation n'est revendiqué sans exécution sur appareil.


### Durcissement ciblé Shell après validation CI (21 décembre 2026)

- Les paramètres `sender` des trois handlers Shell ont été rendus nullable conformément aux annotations de `EventHandler`, pour supprimer les avertissements CS8622 observés dans le build.
- La navigation vers `ToolsPage` utilise désormais `GoToAsync` sur l'instance Shell courante au lieu de passer par `Shell.Current`, ce qui évite une dépendance statique inutile dans le handler.
- Les routes continuent d'être enregistrées par type avec des noms dérivés de `nameof`; les pages enregistrées transient dans `MauiProgram` restent activées par le mécanisme de routage MAUI. La compilation CI ne prouve pas à elle seule leur activation runtime : un test de navigation sur appareil reste requis.
- État historique de cette tranche : le service locator était encore exposé à ce moment-là. Il a été retiré dans la tranche ultérieure documentée ci-dessous ; le harness actuel protège cette décision.
- Aucun APK/AAB ni artefact de publication n'a été généré ou demandé dans cette tranche.


### Retrait du service locator statique App.Services (21 décembre 2026)

- L'inventaire des fichiers applicatifs consultés sur le contenu exact de `feature/pre-playstore-hardening` ne révèle plus aucun consommateur de `App.Services`. Les anciennes occurrences visibles dans l'index de recherche GitHub correspondent à une révision antérieure et ne sont pas présentes dans les fichiers de la branche vérifiés.
- Les pages et points d'entrée contrôlés utilisent l'injection constructeur ou des factories typées : `AppShell`, `ClientsPage`, `AgendaPage`, `ClientDetailsPage`, `ClientEditPage`, `ToolsPage`, `ContactImportPage`, `TemplatesPage`, `TemplateEditorPage`, `TemplateClientSelectionPage`, `MeetingEditorPage`, ainsi que les ViewModels applicatifs associés.
- La propriété statique `App.Services` et son affectation au démarrage peuvent donc être retirées. Les résolutions de dépendances nécessaires au démarrage restent faites via le fournisseur injecté dans le constructeur de `App`.
- Cette vérification est fondée sur l'inspection des sources applicatives et des pages de la branche ; la recherche GitHub globale ne permet pas de cibler une branche et n'a pas été utilisée comme preuve d'absence.
- Aucun changement n'est apporté aux routes Shell ni à leur activation dans cette tranche. Le test runtime des routes avec constructeurs injectés reste à effectuer sur l'émulateur.


### Conservation des données de tags dans l'export complet (21 décembre 2026)

- Le snapshot d'export complet transporte désormais les contacts via le DTO de sauvegarde lossless `ContactBackupSnapshot` plutôt que de les convertir en entités métier puis de reconstruire les chaînes JSON.
- Le champ `TagsJson` est copié à l'identique dans `clients.json`. Cela évite de normaliser ou de remplacer silencieusement par une liste vide un ancien contenu JSON malformé.
- Le scénario d'export complet vérifie cette conservation sur un payload historique malformé, tout en conservant les assertions d'isolation Workspace.

### Import des contacts et contrôle CI (21 décembre 2026)

- La détection des doublons de l'import téléphone compare d'abord les numéros normalisés non vides, puis retombe sur l'adresse e-mail normalisée. Un numéro vide ou composé uniquement de caractères non numériques ne peut plus créer de faux doublon.
- L'écran d'import ne demande plus l'accès aux contacts à son ouverture. La lecture du carnet d'adresses et la demande de permission commencent après activation explicite de « Charger mes contacts ».
- `Info.plist` contient `NSContactsUsageDescription` pour expliquer l'accès aux contacts sur iOS.
- HEAD contrôlé : `23ce9315867932c9de39a490e16c4142c114d423` (`feature/pre-playstore-hardening`). Le run GitHub Actions `50767697890` a terminé avec succès : build Android Release et harness SQLite / formulaires dynamiques.
- Cette validation CI ne remplace pas le test sur appareil du refus et de la révocation de permission, ni la vérification tactile du parcours complet d'import.

### Garde-fous de navigation et cycle de support MAUI (21 décembre 2026)

- Le harness d'architecture vérifie désormais que chaque route déclarée par `Routing.RegisterRoute` dans `AppShell` correspond à une page enregistrée dans le conteneur DI (`AddTransient` ou `AddSingleton`). Ce contrôle statique réduit le risque d'ajouter une route Shell qui ne peut pas être activée par injection constructeur ; il ne remplace pas un test de navigation runtime.
- Le harness vérifie également l'absence de référence à `App.Services` dans les sources C# de production. Le service locator ne doit pas être réintroduit.
- La factory `MeetingEditorPageFactory` conserve une résolution DI au point de composition UI pour obtenir un ViewModel neuf par éditeur ; ce service locator localisé est intentionnel et distinct de l'ancien accès statique global.
- La politique Microsoft consultée le 21 décembre 2026 indique que .NET MAUI 10 est encore supporté jusqu'au 11 mai 2027, tandis que .NET MAUI 11 est supporté jusqu'au 9 mai 2028. MAUI 10 doit rester sur son dernier niveau de maintenance pour bénéficier du support. Une montée vers MAUI 11 ne doit pas être automatique : cette version exige Android API 24 au minimum, contre le minimum 23 actuellement déclaré dans le projet. Évaluer et tester ce changement séparément avant de modifier le framework cible.
- Références officielles : [cycle de support .NET MAUI](https://dotnet.microsoft.com/fr-fr/platform/support/policy/maui) (mise à jour du 7 décembre 2026) et [cycle de support .NET](https://dotnet.microsoft.com/fr-fr/platform/support/policy) (mise à jour du 8 décembre 2026).


### État consolidé après garde-fous Shell / DI (21 décembre 2026)

- HEAD de branche au contrôle : `2f24234c11d43ff85977f750d1a7a3e59218ce81` (`feature/pre-playstore-hardening`).
- Run GitHub Actions `50771812851` (2148), sur le commit `3edb92fc4872be777e6facf8ea5f63c4d824e3b9` : succès.
- Run GitHub Actions `50771845092` (2149), sur le HEAD `2f24234c11d43ff85977f750d1a7a3e59218ce81` : succès. Le job Android Release et le job SQLite / formulaires dynamiques sont tous deux terminés avec la conclusion `success`.
- Le log du harness confirme 98 scénarios déclarés : 96 `PASS`, 2 `NOT_TESTED` (injection d'échec de fermeture et de libération, faute de seam de test), et `RESULT failed=0`. Ne pas assimiler les deux scénarios `NOT_TESTED` à des tests exécutés.
- Le contrôle statique couvre les routes Shell enregistrées par `Routing.RegisterRoute` et leurs pages DI, ainsi que l'absence de `App.Services` dans les sources de production. Il ne valide pas l'activation réelle d'une route ni le cycle de vie sur Android.
- Le run 2149 ne génère ni APK/AAB ni artefact de publication. Les essais d'installation, de navigation, de changement de thème et de gestes restent à effectuer sur l'émulateur ou un appareil réel.


## Audit global de sortie — 22 décembre 2026

Cet audit remplace toute estimation globale non rattachée à des critères vérifiables. Une compilation verte ne vaut ni validation fonctionnelle ni autorisation de publication.

### Architecture — état réel

- Les projets Domain, Application et Infrastructure existent et leurs références suivent la direction attendue : Domain indépendant, Application dépendant de Domain, Infrastructure implémentant les abstractions.
- L'extraction est partielle : le projet MAUI contient encore une part importante des modèles de compatibilité, services, ViewModels et code-behind.
- Fichiers à traiter progressivement, sans réécriture globale : `ClientDynamicRecordViewModel.cs` (1 868 lignes), `ClientEditViewModel.cs` (1 190 lignes), `ClientEditPage.xaml.cs` (2 176 lignes).
- Les ViewModels restent dans le harness de régression via des inclusions directes et des doublures MAUI. À terme, les tests des opérations métier extraites doivent être portés par des projets de tests dédiés, sans recopier la composition UI.
- Le harness vérifie statiquement des frontières et des scénarios ; il ne valide pas l'activation réelle de toutes les pages, les interactions tactiles ou les cycles de vie Android.
- La cible produit documentée préfère OpenStreetMap, alors que la composition DI actuelle enregistre Google Maps et Google Places. Une décision produit et économique explicite est requise avant la version publiée.

### Bloquants Play Store — aucun ne doit être coché sur simple compilation

1. **Identité et version** : choisir l'identifiant Android définitif ; remplacer le placeholder actuel `com.companyname.ultimatemanager`. Définir la version commerciale et une règle d'incrémentation du code de version.
2. **Target SDK** : inspecter la valeur réellement produite dans le manifeste Release et fixer explicitement la cible minimale Google Play applicable. Pour les nouvelles applications et mises à jour mobiles classiques au 22 décembre 2026, Google Play exige Android 16 / API 36 ou supérieur depuis le 31 août 2026. La version minimale Android prise en charge reste une décision distincte.
3. **Signature** : configurer la signature release sans secret dans Git ; protéger le keystore et ses mots de passe ; vérifier l'empreinte et une mise à jour signée d'une installation précédente.
4. **Restauration** : le parcours `PickAndRestoreAsync` n'est pas implémenté. Concevoir une restauration transactionnelle avec staging, validation du format et des chemins, contrôle des relations et pièces jointes, sauvegarde préalable, bascule atomique et rollback.
5. **Protection des données** : SQLite et l'archive ZIP de sauvegarde ne sont pas chiffrés. Définir la gestion des clés, la récupération après réinstallation, l'export utilisateur et une migration des bases existantes avant d'introduire un chiffrement.
6. **Confidentialité et Data safety** : inventorier les données personnelles et professionnelles, les traitements locaux, les partages, les SDK et les éventuelles transmissions réseau ; publier une politique cohérente et remplir les déclarations Play Console.
7. **Permissions** : justifier chaque permission Android et tester demande, refus, révocation, fonctionnement sans permission et notifications après redémarrage.
8. **Validation sur appareils** : installation propre, mise à jour avec conservation des données, migrations représentatives, parcours métier, mode hors ligne, erreurs réseau, cartes, import de contacts, agenda, sauvegarde et restauration.

Référence Target API : [Google Play — exigences de niveau d'API cible](https://support.google.com/googleplay/android-developer/answer/11926878).

### Ordre d'exécution retenu

- **Lot 1 — fiabiliser le cycle de vie des fiches et brouillons** : ResetDraft, annulation de structure, Undo/Redo, valeurs et état UI ; tests de non-régression.
- **Lot 2 — sauvegarde et restauration** : contrat de restauration, validation, staging, rollback et isolation Workspace. C'est un bloqueur de confiance pour des données professionnelles.
- **Lot 3 — protection des données** : stratégie de chiffrement et de récupération, puis migration testée. Pas de changement de format improvisé.
- **Lot 4 — architecture** : extraire les opérations métier des ViewModels et du code-behind en conservant les parcours et contrats existants ; tests ciblés au fur et à mesure.
- **Lot 5 — configuration de livraison** : identifiant choisi, versions, Target SDK 36+, signature et contrôles de secrets.
- **Lot 6 — validation release** : CI sur le HEAD final, essais de mise à jour et de migration sur appareil, contrôle des permissions, confidentialité, fiche Play Store et déploiement progressif.

### État de validation du 22 décembre 2026

- Le HEAD de référence avant les derniers changements de cycle de vie était `d0a9f40cadc73b4620b44fb12086aa9faa30d453`. Son run GitHub Actions #2229 a réussi pour le harness et le build Android Release.
- Les commits suivants `8e1cc151b9e28de4c89a86deacd72fb9b3d74e91` et `8e466dab33992e7f5265b9a99be26c9a27c50474` ajoutent respectivement le nettoyage du brouillon et les assertions de régression correspondantes. Au moment de cette mise à jour, aucun run Actions n'est encore retourné pour ces nouveaux SHA.
- Aucun test local ni essai sur appareil n'est revendiqué pour ces derniers changements.
- La publication Play Store n'est pas autorisée à ce stade : plusieurs bloqueurs ci-dessus sont ouverts.


## Grille de progression stable — version 1 (22 décembre 2026)

La grille est figée pour les prochains rapports. Un point n'est acquis que lorsque son critère est implémenté et vérifié au niveau indiqué. Les critères non exécutés ou seulement inspectés valent zéro. Les sous-points partiels ne sont accordés que si la capacité est réellement présente et vérifiée.

| Axe | Poids | Critères pondérés |
|---|---:|---|
| Architecture / refactoring | 30 | A1 couches Domain/Application et sens des dépendances testés (6) ; A2 cas d’usage applicatifs et ports de persistance réellement utilisés (6) ; A3 ClientEditViewModel réduit à l’orchestration (6) ; A4 ClientDynamicRecordViewModel réduit à l’orchestration (6) ; A5 code-behind limité à la présentation (6). |
| Qualité / tests | 25 | Q1 harness de régression vert en CI (5) ; Q2 mutations de structure, déplacement et Undo/Redo couvertes (5) ; Q3 contrat ZIP et pièces jointes vérifiés avant publication du backup (5) ; Q4 tests métier séparés des doublures MAUI/ViewModels (5) ; Q5 tests runtime Android des parcours critiques (5). |
| Navigation / DI | 10 | N1 routes Shell et pages enregistrées vérifiées statiquement (4) ; N2 graphe DI et constructeurs vérifiés par tests dédiés (3) ; N3 activation réelle des routes et navigation testées sur runtime (3). |
| Sécurité / configuration / Play Store | 25 | S1 identifiant et version définitifs (3) ; S2 manifeste Release ciblant API 36+ (4) ; S3 signature release et gestion des secrets vérifiées (4) ; S4 restauration transactionnelle et testée (4) ; S5 chiffrement et cycle de vie des clés (3) ; S6 permissions, confidentialité et Data safety validées (3) ; S7 installation/mise à jour/migrations validées sur appareil et dossier Play complet (4). |
| Documentation / maintenabilité | 10 | D1 architecture, risques et lots de sortie documentés (3) ; D2 procédure reproductible de validation développeur/CI (2) ; D3 procédure de release et rollback (3) ; D4 décisions structurantes externes (cartographie, coûts SDK, données) documentées (2). |

### Baseline vérifiée

- Architecture : A1 = 6/6 ; A2 = 3/6 (plusieurs cas d’usage/ports existent et sont utilisés, extraction encore partielle) ; A3, A4, A5 = 0. **9/30**.
- Qualité/tests : Q1 = 5/5 ; Q2 = 3/5 (déplacement et Undo/Redo sont couverts, mais les duplications de structure ne disposent pas encore d’une couverture exhaustive) ; Q3 = 5/5 (contrôle ZIP et références de pièces jointes validés par le run #2234) ; Q4 et Q5 = 0 (tests métier séparés et tests runtime Android absents). **13/25**.
- Navigation/DI : N1 = 4/4 sur les garde-fous statiques documentés ; N2 et N3 = 0 faute de preuve d'activation runtime. **4/10**.
- Sécurité/configuration/Play Store : S1 = 0/3 ; S2 = 4/4 (Target SDK 36 explicite, propriété résolue et build Android Release vert en CI) ; S3 à S7 = 0. **4/25**.
- Documentation/maintenabilité : D1 = 3/3 ; D2 = 1/2 (workflow CI présent, procédure locale reproductible incomplète) ; D3 et D4 = 0. **4/10**.

**Score global de référence : 34/100**, calculé par somme des points acquis sur 100, et non par moyenne d'impressions. Ce score ne signifie pas « prêt à publier ». Il sera modifié uniquement lorsqu'une preuve nouvelle satisfait un critère, ou lorsqu'un changement explicite de périmètre justifie une version suivante de la grille.

### Journal d'implémentation — 22 décembre 2026, lot sauvegarde

- Ajout d'une validation d'intégrité de l'archive ZIP générée avant le remplacement atomique de la dernière sauvegarde valide : manifeste version 2, cohérence du Workspace, présence et parsing JSON des sections requises, noms d'entrées non traversants, références de pièces jointes présentes.
- Les valeurs historiques non JSON restent tolérées si elles ne représentent pas un objet de pièce jointe. Les valeurs de type document continuent d'être validées pendant l'export.
- Tests ciblés ajoutés pour archive valide, section absente, Workspace incohérent, pièce jointe absente et chemin de pièce jointe avec traversal.
- Cette validation ne réalise pas la restauration et ne prouve pas la sûreté d'une archive importée arbitraire.
- Le run #2234 sur le commit qui introduit le validateur a confirmé le harness et le build Android Release. Aucun APK/AAB n'a été généré.


### Extraction du mapping de l'éditeur de contacts — 22 décembre 2026

- Le mapping des champs principaux de l'éditeur vers le modèle persistant `Client` a été extrait de `ClientEditViewModel` vers `ClientEditClientMapper`.
- Le ViewModel conserve la collecte de l'état UI et délègue désormais la normalisation et la construction du modèle persistant à un composant indépendant.
- Les règles existantes sont conservées : identité et champs texte nettoyés, e-mail vide converti en null, tags normalisés et dédupliqués via `ClientTagInputOperations`, coordonnées et horodatages conservés.
- Le scénario 105 vérifie les valeurs normalisées et la conservation des données.
- Commit `72a69e321c3ff9902302e9c2fc6af8956b4d0de2` poussé sur `feature/pre-playstore-hardening`. La CI n'a pas encore publié de run correspondant au moment de ce relevé ; aucune validation de compilation n'est revendiquée pour ce lot.
- Cette extraction améliore la séparation des responsabilités, mais ne suffit pas à valider A3 : le ViewModel reste volumineux et conserve la coordination de l'autosave, des templates et des opérations de structure.


### Extraction du déclenchement différé de l'autosauvegarde — 22 décembre 2026

- Le mécanisme de temporisation/remplacement des sauvegardes des champs principaux de `ClientEditViewModel` est extrait dans `DebouncedAsyncOperation`.
- Chaque exécution possède désormais son propre `CancellationTokenSource`, annulé lorsqu'une nouvelle modification arrive et libéré par l'exécution qui le possède ; le ViewModel ne détruit plus directement le token source d'une tâche encore en cours. Le remplacement tolère également la fin concurrente de l'ancienne tâche, qui peut avoir libéré son token avant l'appel à l'annulation.
- Le verrou de sérialisation des mises à jour client et la validation des coordonnées restent dans le ViewModel : la primitive ne connaît ni SQLite, ni l'UI, ni les modèles métier.
- Le test 106 vérifie que seule la dernière opération planifiée s'exécute et qu'une annulation explicite empêche l'exécution.
- Ce lot ne modifie pas le mécanisme d'autosauvegarde des champs dynamiques. La compilation et le test doivent être confirmés par la CI déclenchée par le push ; aucune validation locale n'est revendiquée.


### Coordination de l'autosauvegarde des champs dynamiques — 22 décembre 2026

- Le chemin d'autosauvegarde des champs dynamiques utilise maintenant le même composant DebouncedAsyncOperation que les champs principaux. Le délai reste de 750 ms et les nouvelles modifications remplacent toujours la sauvegarde différée précédente.
- CancelAsync annule une opération en attente et attend la fin d'une sauvegarde déjà commencée. FlushAutoSaveAsync attend maintenant cette fin avant de lancer sa sauvegarde explicite, ce qui évite le chevauchement entre une sauvegarde différée et le flush.
- Le ViewModel ne possède plus ni ne détruit directement le CancellationTokenSource du chemin dynamique. La logique de sauvegarde, les trois tentatives et les messages d'état restent dans le ViewModel pour préserver les contrats UI existants.
- Le scénario 107 vérifie qu'une annulation asynchrone attend une opération déjà démarrée même après son remplacement, ainsi que l'opération différée plus récente.
- La CI doit confirmer compilation et tests sur le commit publié ; aucun test local ni test runtime Android n'est revendiqué.



### Extraction du clonage de blocs réutilisables — 22 décembre 2026

- La construction d'un bloc de brouillon depuis un modèle réutilisable est extraite de `ClientDynamicRecordViewModel` vers `DynamicRecordBlockTemplateOperations`.
- L'opération crée une identité neuve pour le bloc et chacun de ses champs, rattache les champs au nouveau bloc et au template cible, conserve libellés, types et options, puis normalise l'ordre des champs.
- Le ViewModel conserve l'orchestration de l'ajout et la création des objets de présentation ; la copie des définitions est désormais une opération isolée.
- Le scénario 108 vérifie les identités régénérées, le rattachement, l'ordre, les types, les options et l'absence de mutation du modèle source.
- CI #2248, sur le HEAD `ab54a8ab65107c6db18c10b37968d75210d819ad`, terminée avec succès : harness SQLite / formulaires dynamiques et build Android Release.
- Cette extraction ne suffit pas à valider A4 : le ViewModel conserve encore le chargement, l'historique Undo/Redo, la sauvegarde et la coordination de nombreuses opérations de structure.
- Aucun test runtime Android, APK/AAB ou essai de publication n'est revendiqué.



## Tableau de bord opérationnel — 22 décembre 2026

### Règle de mesure

- Les anciens pourcentages 52,8 % et 53,6 % sont retirés : ils reposaient sur une méthode différente et ne sont pas comparables à la grille version 1 ci-dessus.
- Le score de référence est maintenant **34/100** (A 9/30, Q 13/25, N 4/10, S 4/25, D 4/10). Le critère S2 est acquis grâce à la cible API 36 explicite et au run CI #51125659126 vert sur le build Android Release ; les autres critères Play Store restent ouverts. Il ne bouge que lorsqu'un critère pondéré est entièrement démontré selon la grille ; une extraction isolée ou un build vert ne valide pas à lui seul un axe.
- Les validations de code sont rapportées séparément des critères de préparation Play Store. Une CI verte ne signifie pas que l'application est publiable.
- Chaque contrôle indique le SHA exact, le run CI et les limites de la preuve. Pas de score calculé à partir d'une impression ou du nombre de commits.

### État concret des chantiers

| Chantier | État au 22/12 | Ce qui est acquis | Ce qui reste |
|---|---|---|---|
| Architecture Domain/Application | Partiellement acquis | A1 validé par les tests de frontières ; cas d'usage et ports déjà utilisés | Finir de déplacer les responsabilités métier qui restent dans le projet MAUI |
| ClientEditViewModel | En cours | Mapping Client extrait ; primitive d'autosauvegarde partagée | Extraire les opérations de formulaire/template restantes et réduire le ViewModel à l'orchestration |
| ClientDynamicRecordViewModel | En cours | Primitive d'autosauvegarde partagée ; clonage de bloc et mapping de template de brouillon extraits | Extraire chargement, capture/restauration de structure, opérations CRUD/déplacement et coordination Undo/Redo ; ajouter des tests ciblés |
| ClientEditPage.xaml.cs | À faire | Dépendances et factories ont été migrées progressivement | Réduire le code-behind à la présentation et aux interactions de page |
| Harness / CI | Validé sur commits précédents ; nouveau lot en contrôle | CI #2248 verte sur `ab54a8a` ; build Android Release et harness verts | CI #2253 à confirmer sur le lot de mapping de template et le test 109 corrigé |
| Sauvegarde ZIP | Export contrôlé | Validation du manifeste, sections et références de pièces jointes | La restauration complète n'existe toujours pas |
| Restauration | Bloquant | Aucun parcours complet validé | Implémenter staging, validation, backup préalable, bascule atomique, rollback et isolation Workspace |
| Chiffrement | Bloquant | Risque documenté : SQLite et ZIP non chiffrés | Décider et implémenter stratégie de clés, récupération et migration des bases existantes |
| Configuration Google Play | Partiellement acquise | Target SDK 36 explicite, contrôle de propriété résolue et build Android Release CI vert | Identifiant définitif, signature et secrets CI ; vérifier ensuite le manifeste du package final et les restrictions de clé Maps |
| Confidentialité / permissions | Bloquant | Inventaire initial des permissions et SDK dans l'audit | Justification permission par permission, tests refus/révocation, politique et Data safety |
| Validation Android réelle | À faire | Compilation Android Release en CI | Installation propre, mise à jour, migrations, navigation, gestes, import, agenda, cartes, offline et sauvegarde/restauration |
| Release / rollback | À faire | Workflow de compilation existant | Procédure de signature, publication progressive, surveillance et retour arrière |

### Prochaine séquence de travail

1. Obtenir une CI verte sur le HEAD contenant le mapper de template et le scénario 109 ; corriger toute régression avant nouveau refactoring.
2. Continuer le découpage de `ClientDynamicRecordViewModel` par opérations autonomes avec tests, sans déplacer à l'aveugle l'état observable ou l'historique Undo/Redo.
3. Auditer puis implémenter la restauration transactionnelle complète : c'est un bloqueur produit majeur, pas un simple sujet documentaire.
4. Définir la stratégie de protection des données avant de toucher au format SQLite ou aux archives.
5. Terminer configuration de release, permissions, confidentialité et tests sur appareil.

### Contrôle CI du mapper de brouillon

- Le premier essai du nouveau test 109 a échoué car il utilisait un initialiseur inexistant pour `DynamicFormTemplatePage`. Le contrat réel est le constructeur `(Guid, string, int, IReadOnlyList<DynamicFormTemplatePageItem>)`.
- Le test a été corrigé pour utiliser ce constructeur. Le run #2253 sur le commit `27b8eb8adf6561c38f57174f2c521128fa65fceb` est en attente de confirmation ; aucune validation n'est revendiquée avant son résultat.

### Renforcement transversal — validation des archives, Google API et préflight Android

- Le validateur de sauvegarde rejette désormais les pièces jointes ZIP non référencées par une valeur. Une archive ne peut donc plus embarquer silencieusement des fichiers supplémentaires qui seraient ignorés par le modèle de données.
- La classification des erreurs Google Places/Geocoding reconnaît les statuts v1 `RESOURCE_EXHAUSTED`, `UNAUTHENTICATED`, `UNAVAILABLE` et `INTERNAL`, en plus des anciens statuts. Les erreurs de quota, d'accès et d'indisponibilité sont séparées explicitement.
- La garde de release Android exige maintenant API 36 minimum, un code de version valide et une clé Google Maps fournie par configuration protégée. Le workflow contrôle aussi le Target SDK résolu avant compilation.
- Un scénario supplémentaire couvre les pièces jointes orphelines ; les tests de classification couvrent les nouveaux statuts Google.
- Ces garde-fous ne remplacent ni le choix du package ID permanent, ni la configuration des secrets et du keystore, ni la validation de la clé Google avec restrictions de certificat/package. Aucun essai de publication ni test sur appareil n'est revendiqué.

### Séparation des modèles de présentation des formulaires dynamiques

- Les classes observables `DynamicRecordBlockItem` et `DynamicRecordFieldItem` ont été sorties du fichier du ViewModel dans `ViewModels/DynamicRecordItems.cs`.
- Elles restent dans le même namespace et conservent leurs contrats publics et notifications observables ; aucune modification de comportement ni de format de données n'est recherchée dans ce déplacement.
- Le harness référence explicitement le nouveau fichier afin que le build de test compile exactement les classes utilisées par l'application.
- Cette extraction réduit la responsabilité et la taille du fichier `ClientDynamicRecordViewModel` ; elle constitue une étape de découpage, pas la validation complète du critère A4.

### Cible Android explicite

- Le premier contrôle du Target SDK a révélé que `AndroidTargetSdkVersion` n'était pas défini dans le projet et que MSBuild le résolvait donc comme vide, même si le build Android pouvait compiler.
- La cible Android est maintenant fixée explicitement à API 36 dans le projet MAUI. Le workflow vérifie la propriété résolue avant de lancer le build ; le garde-fou de release applique la même borne.
- Le passage à API 36 reste une cible de compilation/configuration : la compatibilité runtime et les parcours sur appareils doivent encore être vérifiés.

### Extraction de la préparation des sessions d'édition dynamiques

- Le ViewModel ne construit plus lui-même le snapshot initial et la liste des champs éditables : `DynamicRecordEditingSessionOperations` produit une session immuable à partir des identifiants et valeurs sérialisées.
- L'édition complète et l'édition d'un seul champ conservent le même comportement observable. La session conserve également les champs Agenda dans le snapshot initial, tandis que la capture des valeurs persistables continue de les exclure.
- Les identifiants vides ou dupliqués et une sélection qui ne fait pas partie de la fiche sont maintenant rejetés explicitement.
- Le scénario 116 couvre édition complète, édition ciblée, snapshot complet, sélection étrangère et doublons. Cette extraction fait sortir une règle de coordination pure du ViewModel, sans déplacer l'état observable.

### Fiabilité réseau et tests négatifs du préflight release

- Le client HTTP partagé de l'application a maintenant un délai maximal de 20 secondes ; les requêtes Places/Geocoding n'attendent plus le délai HttpClient par défaut de 100 secondes en cas de réseau bloqué.
- Les statuts Google `INVALID_ARGUMENT` et `DEADLINE_EXCEEDED` sont classés respectivement comme erreur de configuration/requête et indisponibilité du service.
- Le harness vérifie qu'une clé Google absente est rejetée avant le moindre appel réseau.
- La CI teste maintenant trois refus distincts du préflight de publication : identifiant package placeholder, Target API inférieur à 36 et matériel de signature absent. Ces tests vérifient les messages d'échec attendus, pas seulement un code de sortie non nul.

### Renforcement des relations du backup

- Les fiches de type Client doivent maintenant référencer un contact présent dans le même export.
- Les rendez-vous qui portent un contactId non nul doivent référencer un GUID valide et un contact présent ; les identifiants invalides ne sont plus ignorés silencieusement.
- Les sections des instances de blocs et des valeurs sont désormais lues par identifiant unique, ce qui rejette les doublons et les identifiants manquants avant tout remplacement de sauvegarde.
- Le harness couvre une fiche Client orpheline et fournit des identifiants explicites pour les valeurs.

### Efficacité des validations CI

- Le workflow utilise maintenant un groupe de concurrence par workflow et référence Git. Lorsqu'un nouveau commit arrive sur la même branche, les runs plus anciens sont annulés au lieu de multiplier inutilement les installations du workload Android et les compilations Release.
- Les validations du dernier HEAD restent prioritaires ; aucun artefact de distribution n'est généré.

### Mise à jour de la grille — cible Android API 36

- Le critère S2 (4 points) est acquis : `AndroidTargetSdkVersion=36` est explicite dans `UltimateManager.csproj`, la CI vérifie la propriété résolue et le build Android Release du run #51125659126 a réussi.
- Le score stable passe donc de 30/100 à **34/100**. Aucun point n'est attribué pour l'identifiant permanent, la signature effective, la restauration, le chiffrement, les déclarations Play Console ou les essais sur appareil.

### Résultat de la tranche de durcissement du 22 décembre 2026

- La validation d'archives de sauvegarde contrôle désormais les relations entre espaces, contacts, modèles, blocs, fiches, valeurs et pièces jointes. Les pièces jointes orphelines sont rejetées.
- Les règles de préparation des sessions d'édition dynamiques ont été extraites du ViewModel et sont couvertes par un scénario déterministe ; les modèles observables de blocs/champs ont également été isolés dans leur propre fichier.
- Le fournisseur Google Places/Geocoding distingue les erreurs de service et la configuration manquante. Les appels HTTP partagés ont un délai maximal de 20 secondes.
- Le projet MAUI fixe explicitement Android API 36 et la CI valide les prérequis négatifs du gate de release.
- La restauration complète reste non implémentée ; aucun parcours de restauration ne doit être considéré comme prêt.

### Validation des pièces jointes selon le type métier

- La validation des pièces jointes n'interprète plus n'importe quel objet JSON contenant une propriété `filePath` comme un document.
- Elle construit maintenant l'ensemble des champs réellement typés `Document`, puis contrôle uniquement leurs valeurs : JSON valide, chemin relatif dans `attachments/`, entrée présente et absence de pièces jointes orphelines.
- Une valeur de document non JSON est rejetée explicitement ; une valeur nulle reste autorisée pour un champ document vide. Cela évite les faux positifs sur les autres types de champs et ferme le cas des documents mal formés.


## Mise à jour du contrôle de publication — 22 décembre 2026

- Le contrôle MSBuild refuse désormais un code de version Android nul ou négatif, ainsi qu'une version commerciale vide.
- Les clés Google Maps manifestement factices (`YOUR_API_KEY`, `your_google_maps_api_key`, `ci-test-key`, `REPLACE_ME`) sont refusées par le gate de publication.
- La CI contient des tests négatifs explicites pour les configurations non valides. Une clé de test non factice n'est utilisée que pour atteindre les autres contrôles ; aucune clé réelle n'est nécessaire dans la CI de validation.
- Ces contrôles ne remplacent pas la configuration du package ID permanent, des secrets de signature, ni la restriction de la vraie clé Google Maps.
- Le dernier harness détaillé consulté (run #51134405308, HEAD `16fa27b`) a exécuté 117 scénarios : 117 PASS, 0 échec. Le build Android Release de ce run a terminé avec 0 avertissement et 0 erreur. Cela ne constitue pas un test sur appareil ni une validation de publication.


## Vérification courante — 31 décembre 2026

- Branche `feature/pre-playstore-hardening`, SHA `24f9ce33d5690e267697ff15dbc11d5dfbed0c2`.
- Workflow #52906127886 : harness SQLite/formulaires **PASS (133 scénarios/assertions, 0 échec)** ; build Android Release **PASS (0 avertissement, 0 erreur)**.
- Cette validation confirme la compilation et les garde-fous automatisés. Elle n'ajoute aucun point au score de publication et ne valide ni signature réelle, ni installation/mise à jour sur appareil, ni déclaration Play Console.
- Les blocages de publication restent ceux listés dans la checklist : identifiant permanent, version de première livraison, keystore/signature, clé Google Maps restreinte, restauration, chiffrement au repos, confidentialité/Data safety et permissions.
