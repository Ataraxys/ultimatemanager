---
applyTo: "src/**/*.cs,**/*.csproj,**/MauiProgram.cs"
---

# Préparation au backend sans le construire prématurément

- Contacts : fonctionnement local SQLite sans compte/backend requis.
- Future portée partagée : API authentifiée comme frontière réseau ; jamais de connexion mobile directe à une base serveur.
- Application ne référence ni SQLite, ni HttpClient, ni DbContext. Les ports expriment des capacités métier, pas un protocole de transport.
- Infrastructure contient des adaptateurs distincts SQLite et HTTP ; la composition sélectionne l'adaptateur selon le Workspace/contexte.
- Identité locale et identité distante sont distinctes jusqu'à une liaison explicite et persistée. Ne jamais envoyer un identifiant local en supposant qu'il est valide côté serveur.
- Toute ressource partagée et toute appartenance est vérifiée côté serveur ; le cache SQLite n'est pas une autorité de permission.
- Concevoir pour annulation, idempotence, erreurs réseau et versions lorsque cela est pertinent, sans implémenter synchronisation/outbox/conflits avant définition produit.
- Groupes collaboratifs : backend requis. La portée de groupes personnels locaux n'est pas arbitrée ; ne pas supposer qu'elle est validée.
- Ne pas introduire de branches de code SQLite/HTTP dans les ViewModels ou le Domain.
