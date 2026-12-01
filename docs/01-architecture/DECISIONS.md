# Décisions et questions ouvertes — UltimateManager

## Décisions déjà établies

- La cible est .NET MAUI .NET 10.
- L’application doit rester local-first et fonctionner offline.
- Les identifiants métier sont des Guid.
- Les données doivent être isolées par Workspace.
- Les valeurs de champs personnalisés sont stockées séparément de la configuration de structure.
- Le champ autonome « Coordonnées GPS » n'est plus proposé à la création : les coordonnées appartiennent au Value Object Adresse. `GeoPointValue` reste le type interne de `AddressValue.Location`; la prise en charge de `FieldType.GeoPoint` est conservée temporairement pour lire les anciennes fiches sans perte de données.
- Un champ dynamique de type Adresse reste un Value Object fortement typé. L'interface expose une seule adresse complète et deux coordonnées distinctes (latitude/longitude), alimentées principalement par la carte. En consultation comme en modification, chaque propriété est présentée avec son libellé « Adresse : », « Latitude : » et « Longitude : ». La lecture des anciennes propriétés d'adresse séparées doit rester rétrocompatible; les nouvelles écritures utilisent `AddressValue.Address` et `AddressValue.Location`.
- Les templates et les fiches doivent être indépendants.
- L’édition des données et l’édition de la structure sont deux responsabilités distinctes.
- Chaque contact possède un template privé; aucun template global n’est appliqué automatiquement. La structure de départ contient uniquement le champ Adresse (prénom/nom sont des propriétés Client). Tous les blocs sont supprimables. Un template n’est réutilisable par un autre contact et visible dans Templates qu’après sauvegarde explicite.
- OpenStreetMap est le fournisseur cartographique de départ préféré, derrière une abstraction remplaçable.
- Toute clé d’API doit être fournie à la compilation depuis un secret d’environnement et ne doit pas être versionnée. Une clé Google Maps utilisée par une application mobile reste extractible du binaire; elle doit être restreinte par application et révoquée/renouvelée si elle a été publiée.
- Les objets métier standards ne doivent pas tous être transformés en records dynamiques.
- Aucune suppression automatique de donnée métier ne doit être introduite sans règle de conservation explicite.
- La restauration SQLite et la restauration des fichiers physiques doivent être coordonnées par une stratégie temporaire, réversible et journalisée ; elles ne peuvent pas être rendues atomiques par une transaction SQLite seule.

## Clé Google Maps (Android)

En local, copier `GoogleMaps.Local.props.example` en `GoogleMaps.Local.props` à la racine du projet, puis renseigner `GoogleMapsApiKey` dans ce fichier. Le fichier réel est ignoré par Git. Compiler ensuite avec `dotnet build UltimateManager.csproj -f net10.0-android`. En CI, ne pas créer ni versionner ce fichier : mapper le secret du gestionnaire de secrets vers la variable d’environnement `GOOGLE_MAPS_API_KEY` uniquement dans l’étape de build et ne pas l’écrire dans les journaux. La variable d’environnement est aussi une solution de repli locale si le fichier n’est pas utilisé.

La ressource Android est générée dans le répertoire intermédiaire et incluse dans l’application. Une clé mobile peut donc être extraite du binaire : la variable d’environnement empêche sa publication dans les sources, mais ne la rend pas confidentielle à l’exécution. Restreindre la clé dans Google Cloud à l’API nécessaire, au nom de package Android et aux empreintes de certificats de signature, et appliquer des quotas. Toute clé déjà publiée doit être révoquée et remplacée; retirer le fichier du dépôt ne supprime pas ses anciennes versions de l’historique Git.

## État observé à ne pas confondre avec une décision cible

- Le code actuel utilise `Client` comme modèle SQLite et métier.
- Le code actuel utilise des templates, blocs, champs et records dynamiques.
- Le code actuel utilise Google comme fournisseur cartographique.
- Le code actuel ne possède pas encore les utilisateurs, groupes, permissions ou synchronisation cloud cibles.
- Les services SQLite créent plusieurs connexions vers le même fichier.
- Aucun projet de test ni framework de test n’a été identifié.

## Décisions en attente

### Tests

Quel framework de test et quel adaptateur seront utilisés avec .NET 10 ?

Comment injecter un chemin SQLite temporaire, un stockage de fichiers temporaire et des erreurs simulées sans dépendre de MAUI ?

### Connexions SQLite

La base utilisera-t-elle une connexion singleton sérialisée ou des connexions par opération protégées par un verrou partagé ?

Quel composant possédera la connexion, les migrations et les transactions ?

### Restauration et fichiers

La restauration utilisera-t-elle une base temporaire complète ou une transaction SQLite avec staging de fichiers ?

Comment reprendre une opération après un crash entre le commit SQLite et la finalisation des pièces jointes ?

### Conservation

Les champs et blocs utilisés seront-ils archivés, versionnés ou migrés avant toute suppression ?

Les records existants doivent-ils toujours être conservés lors d’un changement de template ?

### Identité

Quel fournisseur d’identité sera utilisé pour les comptes et la collaboration ?

### Synchronisation

Quel sera le serveur de référence ? Comment seront résolus les conflits offline ?

### Templates

Un template est-il personnel, partagé par Workspace ou partagé par organisation ?

### Permissions

Quels droits sont nécessaires pour lire, modifier les données, modifier la structure, gérer les membres et restaurer une sauvegarde ?

### Objets standards

Quels objets doivent rester spécialisés et quels types doivent être configurables par l’utilisateur ?

### Commercialisation

Quel périmètre est inclus dans chaque niveau d’abonnement, et quelles fonctions nécessitent un service cloud ?
