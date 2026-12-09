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
- **Le Bloc 2 SISR est inclus** : 97 cours libres et 926 cartes, entièrement relus (commandes et calculs vérifiés). Au programme : câblage, adressage IPv4 et IPv6, DHCP et DNS, VLAN, routage, NAT et pare-feu, Windows Server et Active Directory, GPO, VyOS, stockage et administration Linux, SSH, PowerShell, scripts bash, dépannage, supervision et sauvegarde.
- **Option SLAM / SISR** : Atome te demande une fois ton option et n'affiche que le Bloc 2 qui te concerne. Tu peux la changer dans Réglages → Révision, sans rien perdre.
- Tes données et ta progression sont conservées.
