# WoopBooth — stratégie de parité avec dslrBooth

WoopBooth vise à reproduire les usages de dslrBooth pour les événements de l’utilisateur. Les comportements et les résultats servent de référence. WoopBooth aura sa propre interface et ses propres modèles de démonstration. La personnalisation du produit viendra après la phase de parité. L’import de templates fait partie du premier lot, car il est nécessaire à la préparation des événements.

## Référence et mesure

Choisir une version Windows de dslrBooth et noter son numéro, son édition et les réglages utilisés. Pour chaque fonction, consigner le scénario, la source, le résultat de référence, le résultat WoopBooth, l’écart éventuel et le matériel testé. Distinguer une fonction documentée d’un comportement effectivement observé. Si la référence est inaccessible, identifier le comportement comme à vérifier.

Suivre séparément la progression de la référence et celle de WoopBooth. Pour WoopBooth, distinguer les états « à faire », « vérifié en simulation », « vérifié sous Windows » et « vérifié sur matériel ». Calculer la couverture sur les scénarios effectivement retenus, en gardant visibles les écarts et les scénarios qui restent à inventorier.

## Lots

| Lot | Périmètre | Critère de validation |
|---|---|---|
| 1 — Événement photo | Créer et rouvrir un événement. Importer un template PNG, configurer une ou plusieurs zones photo et prévisualiser le montage. Faire une prise d’essai, lancer le plein écran, afficher la vue en direct, compter à rebours, déclencher et enregistrer les prises et le montage. Imprimer et réimprimer en 10 × 15. | L’opérateur enchaîne plusieurs sessions hors ligne sur son PC, retrouve les fichiers après redémarrage et vérifie le tirage physique. Les mêmes boutons fonctionnent à la souris et au toucher. |
| 2 — Variantes et exploitation | Relever les formats et calques de template, les règles de recadrage et de miroir, les variantes de compte à rebours, la reprise d’une pose, le nombre d’exemplaires et les options de gestion des événements. | Chaque comportement retenu dispose d’un scénario de référence et d’une vérification depuis l’application intégrée. |
| 3 — Parité élargie | Inventorier les autres fonctions de l’édition de référence, notamment les modes médias et le partage, puis les ordonner selon la valeur pour les événements et les dépendances. | Les écarts, fonctions indisponibles et exigences de matériel ou de service sont documentés et revus avant de passer à la personnalisation. |

Le pilote du lot 1 est un jalon terrain. L’inventaire des lots suivants se poursuit en parallèle afin que les fonctions avancées soient prises en compte dans les choix techniques.

## Matériel et reprise

- **Canon USB.** Relever la référence exacte. EOS M50 Mark II est une hypothèse. Vérifier la compatibilité dans la documentation Canon et les conditions du SDK avant de retenir une intégration. Sur le PC Windows, vérifier la détection, la vue en direct, le déclenchement, le transfert du fichier et la reconnexion après débranchement.
- **DNP DS620, 10 × 15.** Utiliser le pilote et la file Windows. Vérifier le format, l’orientation, le recadrage et le nombre d’exemplaires sur un vrai tirage. Distinguer un travail soumis à Windows d’un tirage physiquement produit. Quand l’issue d’un travail est inconnue, laisser l’opérateur décider de le relancer pour limiter les doublons.
- **Essais de panne.** Débrancher et reconnecter l’appareil, suspendre la file ou épuiser le papier, redémarrer après la capture et couper le réseau. Vérifier que les fichiers déjà enregistrés restent disponibles et que l’opérateur peut reprendre le parcours ou réimprimer.

## Travail des sous-agents

1. **Référence et parcours.** Inventorier les scénarios dslrBooth, préciser les variantes observées et définir les critères d’acceptation.
2. **Capture.** Établir le contrat de détection, de vue en direct et de capture. Préparer un simulateur puis vérifier l’adaptateur Canon sur le matériel exact.
3. **Templates et impression.** Établir le contrat de composition, préparer des cas de rendu et vérifier la soumission des tirages à Windows, puis le résultat sur papier.

Le responsable de l’intégration fixe les contrats communs et possède le parcours événement de bout en bout. Pour chaque lot de code, il donne à chaque agent ses scénarios, ses fichiers et ses vérifications. Si deux tâches touchent la même interface ou les mêmes fichiers, il séquence les modifications ou reprend lui-même le point commun. Les agents remettent leurs résultats et les cas qui restent à vérifier. Le responsable assemble le lot et relance les scénarios depuis l’application avant de lui attribuer un statut.

Le cloud sert au développement et aux essais simulés. Le PC de la borne sert aux essais Windows avec les périphériques. La personnalisation commence après revue du périmètre de parité et des écarts encore ouverts.

## État du premier prototype

Le prototype web décrit dans ce tableau reste une preuve de concept. La version active est désormais l’application de bureau Windows dans `desktop/WoopBooth`. Elle reprend la gestion des événements, les dispositions, le mode borne, l’enregistrement sur disque et l’impression. Sa compilation Windows x64 est vérifiée depuis Linux. Les essais d’exécution et de périphériques se font sur le PC Windows.

| Scénario | WoopBooth | Référence dslrBooth |
|---|---|---|
| Préparer un événement et importer un PNG | Plusieurs événements enregistrés, dispositions prédéfinies, calque PNG et aperçu | Éditeur de disposition et plusieurs modèles par événement documentés dans la référence |
| Prendre une série | Deux poses, délais distincts et aperçu après prise vérifiés avec le simulateur. Mode webcam disponible pour un essai sur PC | Réglages documentés. Reprise et capture Canon à valider sur matériel |
| Conserver et rouvrir une session | Montage JPEG et deux originaux retrouvés après rechargement du navigateur | Règles d’enregistrement à relever |
| Imprimer | Ouverture de la commande d’impression vérifiée et PDF contrôlé au format 6 × 4 pouces | Impression sur DS620 et comportement de référence à vérifier |

Le relevé direct reste à faire sur une installation Windows de dslrBooth. Le modèle Canon exact reste à confirmer avant l’intégration USB.

La [matrice de référence Windows](docs/REFERENCE-DSLRBOOTH.md) suit le périmètre complet. Les priorités ordonnent les lots. Elles ne réduisent pas la couverture visée. Les fonctions propres aux apps compagnons restent identifiées comme intégrations lorsqu’elles sont utilisées depuis la version Windows.
