Application Windows de révision pour le BTS SIO.

## Installer
Télécharge **Atome-Setup-x.y.z.exe**, lance-le et suis l'assistant. Rien d'autre à installer.
Une version sans installation est aussi disponible : **Atome-portable.zip** (décompresse, puis ouvre `Atome.exe`).
Pour mettre à jour, installe la nouvelle version par-dessus : tes données sont conservées.
Si Atome a été installé avec le setup, il propose lui-même les nouvelles versions (bandeau en bas de l'accueil).
`Atome-Setup-x.y.z.exe.sha256` est l'empreinte de sécurité du setup : Atome la vérifie avant d'installer.

## Windows affiche un avertissement ?
L'application n'est pas encore signée numériquement, donc Windows se méfie. C'est normal.
- Écran bleu « Windows a protégé votre ordinateur » : clique sur **Informations complémentaires**, puis **Exécuter quand même**.
- Si le **Contrôle intelligent des applications** bloque l'installation, tu peux le désactiver le temps de l'installer (Sécurité Windows → Contrôle des applications et du navigateur), ou utiliser le ZIP portable.
Le code est entièrement visible dans ce dépôt si tu veux vérifier.

## Pour commencer
Atome est livré avec **537 cours libres**, basés sur le référentiel officiel du programme de 1ère année de BTS SIO, **option SLAM et option SISR**, pour commencer tout de suite. Pour réviser tes propres cours, lis la section « Créer ses propres packs » du README ; le pack d’exemple (`samples/exemple.json`) permet aussi d’essayer l’application.

## Nouveautés
- **Trois collections au choix dans la Bibliothèque** : « Cours BTS SIO », « Cours d'anglais A1 → C1 » et « Pack perso » (si tu as ton propre pack). Le parcours d'anglais A1 → C1 a maintenant sa propre tuile, séparée de l'anglais du BTS.
- Les anciennes séances libres qui ne sont plus livrées avec Atome sont retirées automatiquement (fini les doublons).
- **Nouveau look « Fusion »** : nouvelles polices (Sora et JetBrains Mono), couleurs plus vives en sombre comme en clair, mascotte animée, et un écran de révision entièrement repensé. Par défaut, Atome suit maintenant le mode clair ou sombre de Windows.
- **Thèmes simplifiés** : Comme Windows, Clair, Sombre, Crépuscule, Braise, Menthe et Rose. Si tu utilisais un thème retiré, Atome repasse sur « Comme Windows » (tu peux en rechoisir un dans Réglages).
- **Deux nouveaux thèmes « Sauge » (clair) et « Sauge nuit » (sombre)**, aux couleurs de mon portfolio, avec un quadrillage de fond qui réagit à la souris.
- **Calculatrice des TD** : elle s'ouvre dans sa propre fenêtre et reprend les matrices de l'énoncé.
- **Réponse retournée** : l’encadré « Réponse » a maintenant les mêmes marges que « Ta réponse », et les formules sont à la bonne taille.
- Corrections et retouches un peu partout (planning, statistiques, acquis, fin de séance).
- Tes données et ta progression sont conservées.
