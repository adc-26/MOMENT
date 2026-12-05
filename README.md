# WoopBooth pour Windows

WoopBooth est une application de bureau Windows. Le code de la version de
bureau est dans `desktop/WoopBooth`. Le dossier `app/` contient le prototype
web précédent.

## Lancer l’application

Extraire l’intégralité de l’archive Windows x64, puis ouvrir
`WoopBooth.exe` dans le dossier extrait. Le paquet inclut le runtime .NET.
Il n’a pas besoin d’un navigateur ni d’un serveur local.

1. Créer un événement, choisir sa disposition 10 × 15 et régler les délais de
   capture. Un cadre PNG transparent de 1 800 × 1 200 px peut être ajouté.
   **Modifier les zones photo** permet de déplacer et dimensionner chaque pose.
   **Calques de texte** ajoute des légendes que l’on peut placer, colorer et
   réordonner sur le montage.
2. Choisir **Simulation** pour un premier essai, ou une source **Webcam**
   pour essayer la vue en direct sur Windows.
3. Cliquer sur **Lancer la borne** ou appuyer sur F5 pour ouvrir la borne
   plein écran. **Cadrage** permet de vérifier l’aperçu avant le compte à rebours.
   Échap permet de revenir à la fenêtre opérateur.
4. Après la prise, imprimer depuis la borne, ou sélectionner une session dans
   **Sessions** pour afficher directement le montage et le réimprimer.
   Sélectionner la DS620 dans Windows.
   Le pilote doit proposer du 10 × 15 (4 × 6 pouces). Dans **Réglages
   d’impression**, choisir l’imprimante et le nombre d’exemplaires, ajuster
   l’échelle et le décalage à l’aide du tirage de test, puis activer le tirage
   automatique si nécessaire.

Dans **Sortie → Résultat invité**, l’opérateur choisit
la visibilité, le libellé, la couleur et l’ancrage des boutons Imprimer et QR.
Les boutons se superposent à l’aperçu. Le JPEG sauvegardé ne les contient pas.
Le QR partage uniquement le montage de cette session sur le réseau local.
Le téléphone et le PC doivent pouvoir communiquer sur le même réseau, et le
pare-feu Windows doit autoriser WoopBooth sur ce réseau privé. Les liens
cessent de fonctionner quand la borne est fermée.

Dans **Sortie**, **Créer un GIF des poses** ajoute une animation aux fichiers de
la session. La durée par image et la lecture aller-retour sont configurables.
Le GIF peut être ouvert dans le résultat invité ou dans la liste des sessions.
La duplication d’un événement reprend ses réglages et son cadre sans copier
les sessions.

Les événements, les cadres importés, les originaux et les montages sont dans
`%LOCALAPPDATA%\WoopBooth\Events`. Le bouton **Ouvrir le dossier** ouvre le
dossier de l’événement. Les anciennes données de démonstration du navigateur
restent dans son profil.

Dans **Gérer les événements**, **Exporter les réglages** crée un fichier `.woopbooth` avec la configuration
et le cadre, sans les photos des sessions. **Importer un événement** en crée
une copie indépendante. L’imprimante est à sélectionner sur le PC de
destination. L’impression automatique doit aussi être réactivée si nécessaire.

La webcam passe par Windows Media Foundation. Certaines installations Windows
peuvent nécessiter le redistribuable Microsoft Visual C++ x64 pour charger OpenCV.
Le pilotage du Canon par USB reste à intégrer. La compilation Windows x64 et
le parcours de simulation sous Wine ont été vérifiés depuis Linux. Les essais
de webcam et d’impression physique restent à effectuer sur Windows.

## Compiler

Avec le SDK .NET 8 :

```sh
dotnet restore desktop/WoopBooth/WoopBooth.csproj -r win-x64 --locked-mode
dotnet publish desktop/WoopBooth/WoopBooth.csproj -c Release -r win-x64 --self-contained true --no-restore -o artifacts/WoopBooth-win-x64
```

[Stratégie de parité](STRATEGIE.md) · [Référence dslrBooth Windows](docs/REFERENCE-DSLRBOOTH.md)
