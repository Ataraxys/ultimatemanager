# Configuration sécurisée de Google Maps

Ce guide décrit la configuration de la clé utilisée par les fonctions cartographiques Android. La clé intégrée à une application mobile n'est jamais un secret : elle peut être extraite du package distribué. La protection repose donc sur des restrictions Google Cloud, pas sur la seule absence de la clé dans Git.

## Sources de configuration

Le projet lit la propriété MSBuild `GoogleMapsApiKey`, avec repli sur la variable d'environnement `GOOGLE_MAPS_API_KEY`.

Pour un poste de développement, créer à la racine du dépôt un fichier `GoogleMaps.Local.props` (ignoré par Git) :

```xml
<Project>
  <PropertyGroup>
    <GoogleMapsApiKey>VOTRE_CLE_DE_DEVELOPPEMENT</GoogleMapsApiKey>
  </PropertyGroup>
</Project>
```

Le fichier `GoogleMaps.Local.props.example` est un modèle sans clé. Ne jamais y placer une vraie clé.

Pour une compilation automatisée, fournir `GOOGLE_MAPS_API_KEY` comme variable d'environnement du runner ou secret de l'environnement GitHub Actions. Ne pas écrire la valeur dans le YAML, les arguments de commande journalisés, les logs ou les rapports. Le workflow actuel compile avec une clé vide si la variable n'est pas définie : le succès de compilation ne valide donc pas le fonctionnement des cartes.

## Restrictions Google Cloud obligatoires avant publication

1. Créer une clé dédiée à UltimateManager, distincte des clés d'autres applications et environnements.
2. Appliquer une restriction d'application Android : nom de package exact et empreinte SHA-1 du certificat réellement utilisé pour signer la version distribuée. Ne pas utiliser l'empreinte debug pour la clé release.
3. Appliquer une restriction d'API limitée aux API effectivement utilisées : Maps SDK for Android, Places API (New) et Geocoding API. Retirer toute API non nécessaire.
4. Définir des quotas et alertes de consommation/budget. Les alertes ne constituent pas un plafond de dépense.
5. Séparer les clés debug et release lorsque cela est possible, avec des restrictions correspondant à chaque certificat.
6. Après configuration, tester autocomplete, récupération des détails de lieu, géocodage inverse et affichage de la carte sur une installation signée avec le certificat cible.

Le package Android est actuellement `com.companyname.ultimatemanager`. Il doit être remplacé par l'identifiant définitif avant d'enregistrer la restriction Android release. Le changement de package après publication peut empêcher les mises à jour de l'application.

## Contrôle avant livraison

- Vérifier que `GoogleMaps.Local.props` n'est pas suivi par Git : `git check-ignore GoogleMaps.Local.props`.
- Vérifier qu'aucune clé réelle n'est présente dans les fichiers suivis, les commits, les logs ou les artefacts.
- Vérifier les restrictions d'application et d'API dans Google Cloud Console.
- Vérifier les empreintes SHA-1 des certificats debug et release et la correspondance avec les restrictions configurées.
- Effectuer un test fonctionnel avec la configuration release. Une compilation CI sans clé ne prouve pas que Google Maps fonctionne.
- En cas d'exposition accidentelle, révoquer/faire tourner la clé concernée et contrôler son utilisation ; supprimer une valeur d'un commit ultérieur ne la retire pas de l'historique Git.

## Limites connues de l'implémentation

`GooglePlaceSearchProvider` retourne actuellement une liste vide ou `null` pour plusieurs réponses HTTP non réussies. Une clé absente, une restriction incorrecte, un quota dépassé et une panne réseau peuvent donc être difficiles à distinguer dans l'interface. Cette limite UX reste à traiter dans un lot de code séparé, avec tests des contrats d'erreur et sans exposer la clé dans les messages utilisateur.
