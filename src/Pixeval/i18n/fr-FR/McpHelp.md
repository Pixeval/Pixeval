L’application de bureau Pixeval peut servir de serveur MCP local. Un outil d’IA compatible peut ainsi consulter le compte connecté, rechercher des œuvres sur Pixiv, lire les œuvres, les profils, les commentaires et les historiques, ou encore interpréter les macros de téléchargement et les requêtes de filtrage. Avec votre autorisation explicite, il peut aussi ajouter des œuvres aux favoris, publier des commentaires, suivre des utilisateurs ou ajouter des œuvres à la file de téléchargement.

Le serveur MCP de Pixeval utilise le transport Streamable HTTP et s’exécute dans le même processus que l’interface graphique. Pixeval joue le rôle du serveur et votre outil d’IA celui du client. Vous n’avez ni exécutable supplémentaire à lancer ni variable d’environnement à définir.

## Fonctionnalités disponibles

En lecture seule, votre outil d’IA peut généralement effectuer les opérations suivantes.

- Consulter l’état du serveur MCP de Pixeval, le compte connecté et les fonctionnalités activées.
- Rechercher des illustrations, des mangas, des romans, des utilisateurs, des classements, des favoris, des tags et des tags populaires.
- Consulter les œuvres, les profils, le texte des romans, les commentaires et leurs réponses, les tâches de téléchargement, la liste « À voir plus tard » et les historiques de navigation, de recherche, de téléchargement et d’abonnement.
- Consulter l’état des extensions, leur nombre par type et la structure de leurs paramètres. Les valeurs des paramètres restent confidentielles.
- Analyser les macros de téléchargement, prévisualiser les chemins obtenus, interpréter les requêtes de filtrage et les appliquer aux œuvres.
- Effectuer une recherche inversée par image avec la clé API SauceNAO configurée dans Pixeval.
- Récupérer des œuvres, des romans, des profils et des miniatures sous forme de ressources MCP. Le serveur MCP de Pixeval transmet les miniatures et les autres ressources binaires au client d’IA dans la limite de la taille définie dans les paramètres.

Les opérations d’écriture sont désactivées par défaut. Si vous les activez, votre outil d’IA peut demander à Pixeval d’effectuer les opérations suivantes.

- Modifier les macros de téléchargement.
- Ajouter ou supprimer des commentaires.
- Ajouter ou retirer des œuvres des favoris ou de la liste « À voir plus tard », suivre des utilisateurs ou cesser de les suivre.
- Ajouter des œuvres à la file de téléchargement de Pixeval et gérer les tâches de téléchargement.
- Ajouter, supprimer et synchroniser des abonnements aux œuvres.

## Activer MCP

Ouvrez les paramètres de Pixeval et cherchez la rubrique « Paramètres MCP ».

- « Activer le serveur MCP » démarre le service MCP local dans l’application de bureau.
- Le « Port MCP » est réglé sur `52163` par défaut. Toute modification du port redémarre le service MCP. Les clients déjà connectés doivent se reconnecter à la nouvelle adresse.
- L’option « Activer les outils d’écriture MCP » est désactivée par défaut. Activez-la pour permettre aux outils d’IA connectés de publier des commentaires, d’ajouter des œuvres aux favoris, de lancer des téléchargements ou de suivre des utilisateurs.
- La « Taille maximale des ressources binaires MCP (Mo) » limite la taille des miniatures et des autres ressources binaires que le serveur MCP de Pixeval transmet au client. Si une ressource dépasse cette limite, le serveur renvoie un message d’erreur sans poursuivre le transfert.

Le serveur MCP fonctionne uniquement dans l’application de bureau. Les versions Android, iOS et web ne démarrent pas le service MCP.

## Adresse de connexion

Utilisez l’adresse de connexion suivante par défaut.

```text
http://127.0.0.1:52163/mcp
```

Si vous avez changé de port, remplacez `52163` par le numéro de port que vous avez choisi.

Pixeval écoute uniquement sur `127.0.0.1`, l’adresse de bouclage locale. Les outils d’IA exécutés sur le même ordinateur peuvent s’y connecter. Les autres appareils du réseau local ou d’Internet ne peuvent pas y accéder directement.

> [!INFO]
> Avant de vous connecter, vérifiez les points suivants.
>
> - Pixeval est en cours d’exécution.
> - Le serveur MCP est activé dans les paramètres.
> - L’outil d’IA et Pixeval s’exécutent sur le même ordinateur.
> - Aucune autre application n’utilise le port choisi.
> - Les outils qui appellent l’API de Pixiv nécessitent généralement que vous soyez connecté à votre compte dans Pixeval.

## Configurer votre outil d’IA

Les menus et l’emplacement du fichier de configuration varient d’un outil à l’autre. Tous les clients compatibles avec Streamable HTTP MCP ou Remote MCP utilisent cependant la même URL.

```text
http://127.0.0.1:52163/mcp
```

Si votre outil dispose d’une interface graphique, choisissez l’option d’ajout d’un serveur MCP, puis le type `HTTP`, `Streamable HTTP` ou `Remote`. Vous pouvez nommer le serveur `Pixeval`. Saisissez ensuite l’URL indiquée ci-dessus.

Le format du fichier de configuration dépend de l’outil. Vous pouvez prendre comme modèle la configuration d’un serveur MCP qui fonctionne déjà dans votre outil. Voici quelques exemples courants.

Si votre outil utilise un fichier de configuration du type `mcp.json` et prend en charge MCP sur HTTP, vous pouvez vous inspirer de cet exemple.

```json
{
  "servers": {
    "pixeval": {
      "type": "http",
      "url": "http://127.0.0.1:52163/mcp"
    }
  }
}
```

Certains outils utilisent la clé `mcpServers`.

```json
{
  "mcpServers": {
    "pixeval": {
      "type": "http",
      "url": "http://127.0.0.1:52163/mcp"
    }
  }
}
```

Si la documentation de votre outil indique que sa configuration TOML accepte les URL HTTP pour les serveurs MCP, vous pouvez utiliser la forme suivante.

```toml
[mcp_servers.pixeval]
type = "http"
url = "http://127.0.0.1:52163/mcp"
```

Un outil qui prend uniquement en charge le transport `stdio` doit lancer le serveur MCP sous forme de programme en ligne de commande. Il ne peut donc pas se connecter directement au serveur HTTP intégré à Pixeval. Pixeval ne fournit pas d’exécutable stdio distinct. Vous pouvez attendre que votre outil prenne en charge MCP sur HTTP ou utiliser une passerelle HTTP vers stdio en laquelle vous avez confiance.

## Conseils pour les clients courants

### Éditeurs tels que VS Code et Cursor

Ces éditeurs permettent généralement d’ajouter un serveur MCP dans les paramètres utilisateur, ceux de l’espace de travail ou la configuration du projet. Choisissez le type HTTP et saisissez l’URL suivante.

```text
http://127.0.0.1:52163/mcp
```

Si la configuration doit être au format JSON, utilisez de préférence les noms de clés recommandés par la documentation du client. Pixeval ne nécessite aucun jeton, argument de ligne de commande ou variable d’environnement.

### Outils d’IA tels que Claude, ChatGPT et Codex

Si votre outil s’exécute sur votre ordinateur et permet d’ajouter un serveur MCP distant ou HTTP, donnez-lui le nom `Pixeval` et saisissez l’adresse MCP de Pixeval.

Si votre outil accepte uniquement les serveurs MCP lancés en ligne de commande via stdio, avec par exemple les seuls champs `command` et `args`, il ne peut pas se connecter directement au serveur intégré à Pixeval.

Un outil hébergé dans le cloud, par exemple le connecteur d’une application web, ne peut généralement pas accéder à l’adresse `127.0.0.1` de votre ordinateur. Dans ce cas, saisir l’adresse locale de Pixeval ne permet pas d’établir la connexion à l’application.

### Scripts locaux et outils de débogage

Pour déboguer une connexion, vous pouvez envoyer directement des requêtes MCP JSON-RPC à `http://127.0.0.1:52163/mcp`. Une fois connecté, appelez `tools/list` pour afficher les outils disponibles, puis `help`, `status` ou `capabilities` pour connaître les fonctionnalités proposées par Pixeval.

## Autorisations et sécurité

Le serveur MCP dispose des mêmes autorisations que l’application Pixeval en cours d’exécution.

- MCP utilise le compte connecté et les paramètres réseau de Pixeval.
- MCP ne transmet au client aucune donnée sensible telle qu’un jeton d’actualisation, un cookie, une adresse de proxy ou la valeur d’un paramètre d’extension.
- Les outils d’écriture sont désactivés par défaut. Une fois ces outils activés, l’IA peut modifier des données sur Pixiv ou dans votre installation locale de Pixeval en votre nom. Connectez uniquement des clients en lesquels vous avez confiance.
- Pixeval écoute uniquement sur l’adresse locale de votre ordinateur, inaccessible depuis le réseau local ou Internet.
- Les miniatures et les autres ressources binaires envoyées au client sont soumises à la limite définie dans « Taille maximale des ressources binaires MCP (Mo) ».

## Utiliser Pixeval avec votre outil d’IA

Une fois la connexion établie, demandez d’abord à votre outil d’IA d’appeler les outils suivants.

- `status` indique si une session Pixiv est ouverte et quel compte est connecté.
- `capabilities` indique notamment si les outils d’écriture et les ressources binaires sont activés.
- `settings_summary` fournit un résumé des paramètres de Pixeval dont les données sensibles ont été retirées.
- `help` permet de lire la documentation de Pixeval.

Si votre outil d’IA doit manipuler des chemins de téléchargement, demandez-lui d’abord d’effectuer l’appel suivant.

```text
help(topic: "download_macro")
```

Si votre outil d’IA doit rédiger une requête de filtrage, demandez-lui d’abord d’effectuer l’appel suivant.

```text
help(topic: "work_filter")
```

Si votre outil d’IA doit comprendre le fonctionnement des extensions, demandez-lui d’abord d’effectuer l’appel suivant.

```text
help(topic: "extensions")
```

## Questions fréquentes

### Mon outil d’IA ne parvient pas à se connecter à Pixeval

Vérifiez que Pixeval est en cours d’exécution, que MCP est activé, que le numéro de port est correct et que votre outil prend en charge MCP sur HTTP. Un outil qui prend uniquement en charge stdio ne peut pas se connecter directement à Pixeval.
Vous pouvez aussi essayer d’ouvrir Pixeval avant de démarrer votre outil d’IA.

### Les outils sont visibles, mais la recherche ou la lecture des données de Pixiv échoue

Vérifiez que vous êtes connecté à votre compte dans Pixeval et que l’application peut accéder normalement à Pixiv. MCP utilise le même compte et les mêmes paramètres réseau que Pixeval.

### Pourquoi les opérations d’écriture échouent-elles ?

Par défaut, les outils d’IA ne sont pas autorisés à effectuer des opérations d’écriture. Dans « Paramètres MCP », activez l’option « Activer les outils d’écriture MCP ». Si l’opération échoue encore, vérifiez vos autorisations sur Pixiv, l’état de l’œuvre, la longueur du commentaire et votre connexion réseau.

### Pourquoi la lecture d’une miniature échoue-t-elle ?

L’œuvre n’existe peut-être plus, votre session Pixeval est peut-être fermée, la requête réseau a pu échouer ou la taille de l’image dépasse la valeur fixée dans « Taille maximale des ressources binaires MCP (Mo) ». Cette valeur limite la quantité de données que le serveur MCP de Pixeval peut renvoyer au client d’IA pour une ressource binaire.

### Pourquoi le client se déconnecte-t-il quand je change de port ?

Lorsque vous changez de port, Pixeval arrête le service MCP sur l’ancien port et le redémarre sur le nouveau. Reconnectez les clients qui utilisaient l’ancienne adresse en remplaçant le numéro de port dans `http://127.0.0.1:port/mcp`.
