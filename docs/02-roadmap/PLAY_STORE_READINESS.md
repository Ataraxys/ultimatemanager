# Préparation Google Play — critères de sortie

Ce document suit les conditions de publication de la première version Android. Un élément « bloquant » ne doit pas être considéré comme validé sur la seule base d'une compilation.

## Bloquants avant publication

- [ ] **Identifiant Android définitif** : remplacer `com.companyname.ultimatemanager` dans `UltimateManager.csproj` par l'identifiant de package choisi définitivement. Il ne doit plus changer après la première publication.
- [ ] **Version de publication** : définir `ApplicationDisplayVersion` et incrémenter `ApplicationVersion` pour chaque livraison Google Play.
- [ ] **Target SDK** : fixer et vérifier la cible Android effective dans le build Release. `SupportedOSPlatformVersion` définit le minimum pris en charge, pas le Target SDK.
- [ ] **Signature** : configurer le keystore de publication dans les secrets CI, vérifier l'empreinte et tester une mise à jour signée d'une installation précédente. Ne jamais committer le keystore ni ses mots de passe.
- [ ] **Clé Google Maps** : restreindre la clé par application Android, certificat de signature, API et quotas. Vérifier les clés de debug et release séparément. Une clé intégrée à l'application est extractible.
- [ ] **Sauvegarde / restauration** : l'export ZIP complet existe, mais `PickAndRestoreAsync` n'est pas implémenté. Ne pas annoncer une restauration disponible. Implémenter et tester une restauration transactionnelle avec staging, validation de toutes les sections et pièces jointes, sauvegarde pré-restauration, rollback et isolation Workspace.
- [ ] **Protection des données au repos** : SQLite et l'archive ZIP ne sont pas chiffrés par les implémentations actuellement identifiées. Définir une stratégie de chiffrement et de gestion de clés Android avant de stocker des données professionnelles réelles. Ne pas ajouter SQLCipher sans plan de migration des bases existantes et test de récupération.
- [ ] **Déclaration de confidentialité / Data safety** : inventorier les données collectées, stockées, partagées et les SDK tiers. Faire correspondre la fiche Google Play à la réalité de l'application et à la politique de confidentialité publiée.
- [ ] **Permissions** : justifier chaque permission Android, vérifier les demandes runtime et tester refus, révocation et absence de permission.

## Corrections déjà appliquées sur la branche de préparation

- [x] Désactivation de la sauvegarde Android automatique du répertoire privé (`android:allowBackup="false"`).
- [x] Suppression du partage externe automatique de la sauvegarde lors d'une modification ordinaire. Le partage doit rester une action explicite.
- [x] Mise à jour des documents d'architecture pour refléter le catalogue de migrations versionné et l'état réel du fournisseur cartographique.

## Vérifications techniques à obtenir

- [ ] Build Android Release du HEAD de cette branche avec les secrets de publication fournis via CI.
- [ ] Harness SQLite complet sur le même commit.
- [ ] Test d'installation propre sur appareil Android réel.
- [ ] Test de mise à jour depuis la version précédente, avec conservation des données.
- [ ] Test des migrations depuis une base issue d'une version antérieure représentative.
- [ ] Test tactile des parcours principaux : création/modification de contact, formulaire dynamique, drag-and-drop, agenda, sélection d'adresse, import contacts.
- [ ] Test export, partage explicite et restauration de sauvegarde (ce dernier reste bloqué tant que le parcours n'est pas implémenté).
- [ ] Vérification du comportement hors ligne et des erreurs réseau / API Google.
- [ ] Vérification des notifications, de leur permission et du comportement après redémarrage.
- [ ] Vérification de l'absence de secrets dans l'APK/AAB, les logs CI et le dépôt.

## Risques connus à traiter

- `App.Services` est encore utilisé par plusieurs pages MAUI ; le service locator doit être supprimé progressivement au profit de l'injection constructeur.
- Les classes `ClientEditPage.xaml.cs`, `ClientDynamicRecordViewModel` et `ClientEditViewModel` restent volumineuses. Le découpage doit être progressif et protégé par des tests de non-régression.
- `GooglePlaceSearchProvider` transforme les réponses HTTP non réussies en résultats vides/null. Cela masque les différences entre absence de résultat, clé invalide, quota et panne réseau ; le contrat d'erreur UX doit être amélioré sans rendre l'écran instable.
- Les migrations sont centralisées dans `SqliteMigrationCatalog` et `SqliteMigrationRunner`; la couverture du catalogue ne remplace pas un essai sur des bases utilisateur réelles.
- La CI n'a pas encore fourni de run ou de statut associé aux commits de cette branche dans les vérifications effectuées. Aucune validation de build ne doit être revendiquée avant obtention d'un résultat observable.

## Règle de décision

La publication est autorisée uniquement lorsque tous les bloquants sont résolus ou qu'une décision explicite et documentée accepte le risque. Une sauvegarde exportable sans restauration testée ne constitue pas un plan de reprise après incident.
