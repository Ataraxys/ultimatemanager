# Conception cible — Groupes et collaboration

## Positionnement

Un Groupe est un espace métier collaboratif rattaché à un Workspace. Ce n'est ni une variante de Contact, ni un simple filtre de contacts, ni un formulaire dynamique. Il rassemble des personnes, des activités et des ressources autour d'un objectif commun.

Le groupe doit pouvoir exister avant que toutes les fonctionnalités collaboratives soient disponibles. Son noyau métier doit donc rester indépendant des modules Tâches, Discussions, Documents et Agenda.

## Périmètre fonctionnel cible

- **Membres** : contacts externes et utilisateurs internes disposant d'un compte UltimateManager.
- **Rôles** : propriétaire/administrateur, gestionnaire et membre, avec permissions explicites et extensibles.
- **Tâches** : tâches rattachées au groupe, assignées à un ou plusieurs membres, avec statut, priorité, échéance, commentaires et historique.
- **Discussions** : conversations du groupe et, à terme, fils liés à une tâche ou à un événement.
- **Documents** : fichiers partagés au niveau du groupe ou associés à une tâche/conversation.
- **Agenda** : réunions et événements rattachés au groupe, avec liens facultatifs vers contacts et tâches.
- **Activité** : journal chronologique des événements métier utiles (adhésion, attribution, changement de statut, document ajouté, message publié).

## Identité et appartenance

Il faut distinguer deux notions qui ne doivent jamais être confondues :

1. **Contact externe** : personne ou organisation suivie dans le carnet de contacts, sans compte ni droit de connexion présumé.
2. **Utilisateur interne** : identité authentifiée pouvant se connecter à UltimateManager et recevoir des autorisations.

Une adhésion de groupe référence un sujet membre typé (par exemple utilisateur interne ou contact externe), avec une contrainte d'unicité sur le groupe et le sujet. Elle porte son propre rôle, son statut d'adhésion, ses dates d'entrée/sortie et éventuellement son initiateur.

Un Contact externe ne reçoit pas implicitement un accès à l'application. Pour participer au chat ou recevoir des tâches dans une future expérience connectée, il faudra une invitation et une identité authentifiée/activée, sans transformer silencieusement le Contact en compte utilisateur.

Les utilisateurs internes appartiennent à un Workspace via une adhésion distincte. L'accès à un groupe est donc conditionné par l'appartenance au Workspace, l'adhésion au groupe et les permissions correspondantes.

## Frontières des modules

- **Groups** possède les groupes, leurs paramètres, les adhésions, les invitations et les règles de rôle.
- **Tasks** possède les tâches, les affectations, les transitions de statut, les échéances et les commentaires de tâche.
- **Discussions** possède les conversations, les participants, les messages, les pièces jointes de message et les marqueurs de lecture.
- **Documents** possède les métadonnées, le stockage, les versions et les autorisations des fichiers.
- **Calendar/Events** possède les événements et les participants.
- **Activity** projette les événements métier utiles; il ne devient pas la source de vérité des autres modules.
- **Dynamic Forms** peut personnaliser les champs descriptifs d'un Groupe ou d'une Tâche si le besoin le justifie, mais ne possède ni les adhésions, ni les permissions, ni les messages, ni les transitions métier.

Les modules communiquent par identifiants et contrats Application explicites. Éviter les dépendances circulaires et les accès directs aux tables d'un autre module.

## Modèle de données conceptuel

Les noms ci-dessous sont des concepts cibles, pas des tables à créer immédiatement :

- `Group` : identité, WorkspaceId, nom, description, état, dates.
- `GroupMembership` : GroupId, MemberType, MemberId, Role, Status, dates.
- `GroupInvitation` : cible, rôle proposé, jeton/invitation sécurisée, expiration et état.
- `Task` / `TaskAssignment` : tâche métier et affectations distinctes.
- `Conversation` / `ConversationParticipant` / `Message` : discussion et historique.
- `Document` / `DocumentLink` : fichier et relation explicite vers groupe, tâche ou conversation.
- `Event` / `EventParticipant` : calendrier et participants.
- `ActivityEntry` : projection d'événements utiles, avec auteur et date.

Les relations vers les objets métier doivent être typées et vérifiées. Ne pas utiliser un champ texte libre universel comme substitut à des relations métier sûres.

## Règles d'accès et d'isolation

- Chaque groupe appartient à un seul Workspace.
- Toute lecture, écriture, recherche, notification ou téléchargement doit vérifier le Workspace et l'autorisation sur la ressource.
- Une tâche, conversation, pièce jointe ou entrée d'activité ne doit jamais être accessible simplement parce que son identifiant est connu.
- Les rôles du groupe ne remplacent pas les permissions du Workspace : les deux niveaux sont évalués.
- Les suppressions et départs de membres doivent préserver l'historique métier selon une politique explicite; ne pas effacer les messages ou tâches historiques par cascade implicite.
- Le serveur devra refaire toutes les vérifications d'accès en mode connecté; les contrôles du client ne sont pas une frontière de sécurité.

## Chat : contraintes particulières

Le chat est un module à part entière, pas une colonne texte sur le Groupe. Il doit prévoir :
- messages persistés avec identifiants stables, auteur, conversation et horodatage ;
- ordre déterministe et pagination de l'historique ;
- édition/suppression avec politique d'audit explicite ;
- pièces jointes référencées par le module Documents ;
- accusés de lecture et notifications comme capacités séparées ;
- transport temps réel abstrait (le protocole et le fournisseur ne sont pas décidés à ce stade).

En mode local, l'historique doit rester consultable hors ligne. En mode connecté, une couche de synchronisation dédiée devra gérer l'envoi différé, les doublons, l'ordre, les conflits et les reprises. Ne pas concevoir le chat comme un simple flux temps réel sans persistance durable.

## Tâches : contraintes particulières

Les tâches restent des agrégats métier spécialisés, indépendants du moteur de formulaires. Une tâche possède son cycle de vie, son créateur, ses affectations, ses dates, ses commentaires et son historique. L'assignation doit référencer une identité membre autorisée, pas seulement un Contact arbitraire. Les tâches peuvent être liées à un Groupe, un Contact, un Projet ou un événement via des relations explicites.

## Stratégie offline et synchronisation

La première version collaborative locale peut utiliser SQLite et rester mono-appareil. Cela ne suffit pas à fournir du partage multi-utilisateur. Le partage réel nécessitera une API authentifiée, des identités, des permissions serveur et une synchronisation.

Avant cette étape, les objets destinés à être partagés doivent prévoir :
- identifiants stables ;
- WorkspaceId et relations contrôlées ;
- dates de création/modification et auteur quand pertinent ;
- suppression logique ou tombstones lorsque nécessaire ;
- version/concurrency token et identifiant d'opération pour l'idempotence ;
- stratégie de résolution des conflits adaptée au type d'objet.

Les messages de chat, les affectations de tâches et les modifications de membres n'ont pas nécessairement la même stratégie de conflit. Ne pas imposer une résolution universelle.

## Séquence de livraison

1. Stabiliser SQLite, migrations, Workspace et frontières Domain/Application/Infrastructure.
2. Introduire l'identité utilisateur et l'adhésion Workspace.
3. Livrer le noyau Groups : groupe, membres typés, rôles, invitations et tests d'accès.
4. Livrer Tasks comme module indépendant, avec liens aux groupes et contacts.
5. Livrer Documents et Calendar avec relations explicites.
6. Livrer Discussions persistées localement, puis notifications et transport temps réel.
7. Ajouter API et synchronisation multi-utilisateur après définition des règles de sécurité et de conflits.

La conception est documentée pour guider les fondations; aucune de ces fonctionnalités collaboratives n'est déclarée implémentée à ce stade.
