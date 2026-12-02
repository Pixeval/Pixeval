### Compatibilité

Chaque extension est conçue pour une version précise de Pixeval. Vérifiez que vos versions sont compatibles pour que Pixeval puisse charger l’extension.

### Priorité

Vous pouvez modifier l’ordre des extensions sur la page de gestion des extensions. Celles qui figurent en haut de la liste sont prioritaires.

Certaines opérations, comme la traduction, ne peuvent utiliser qu’une extension à la fois.
Si l’interface ne permet pas de choisir l’extension, Pixeval utilise automatiquement celle qui a la priorité la plus élevée.

### Désinstallation

Pixeval propose de désinstaller les extensions, mais certaines [limites de .NET](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/libraries)
empêchent de décharger complètement une extension .NET pendant l’exécution de l’application. Pour la supprimer complètement, fermez Pixeval, puis supprimez manuellement l’extension de son dossier.
