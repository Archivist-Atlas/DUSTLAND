<p align="center">
  <img src="docs/screenshots/app_icon.png" alt="DUSTLAND Icon" width="140" />
</p>

<h1 align="center">DUSTLAND</h1>

<p align="center">
  <strong>Rail-shooter Western 3D à 180° au gyroscope sur Android</strong><br/>
  Développé en vibe coding par <strong>LECOMTE Cyril</strong> avec <strong>Unity 6 (URP)</strong>, <strong>New Input System</strong> et <strong>Unity Localization</strong>.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6%20(6000.5)-000000?logo=unity&logoColor=white" alt="Unity 6" />
  <img src="https://img.shields.io/badge/Render-URP%203D-1E88E5" alt="URP" />
  <img src="https://img.shields.io/badge/Android-8.0%2B%20(API%2026)-3DDC84?logo=android&logoColor=white" alt="Android 8.0+" />
  <img src="https://img.shields.io/badge/Contr%C3%B4le-Gyroscope%20180%C2%B0-F57C00" alt="Gyroscope 180" />
  <img src="https://img.shields.io/badge/Langues-6-0288D1" alt="6 Langues" />
  <img src="https://img.shields.io/badge/Niveaux-3%20%2B%20Duels%20Boss-C62828" alt="3 Niveaux" />
</p>

---

## Aperçu du jeu

<p align="center">
  <img src="docs/screenshots/menu_preview.png" alt="Menu principal 3D Western DUSTLAND" width="820" />
</p>

> *Menu principal 3D vivant au coucher du soleil : ville western, cheval animé, tumbleweeds aléatoires, musique « Dust and Steel » et interface multilingue.*

---

## Fonctionnalités clés

- **Visée gyroscopique 180° complète** : tenez votre smartphone à l'horizontale et visez naturellement sur **180° gauche/droite** et **180° haut/bas** (du sol jusqu'aux snipers sur les toits) avec bouton de recentrage instantané.
- **3 Niveaux progressifs & variés** :
  - **Niveau 1 — Ville Western & Ranch** : introduction cinématique devant le mur *WANTED* (`Black Jack — $500`), rue principale (Saloon, General Store, Banque, Bureau du Shérif, Hôtel), snipers sur les toits avec chutes spectaculaires (dont atterrissage ou rebond sur le balcon du Saloon), porcherie animée, chevaux qui s'enfuient au galop et train à vapeur fumant dans la vallée.
  - **Niveau 2 — Plaines & Canyon de l'Ouest** *(~2× plus long)* : piste sinueuse de ~170 m, affleurements de grès, cactus saguaros, vautours perchés, **9 vagues aléatoires (2 à 4 ennemis)** et entrée cinématique du Boss **El Diablo** à cheval depuis le fond du canyon (descente de selle + tape pour faire repartir le cheval).
  - **Niveau 3 — Forêt de l'Ouest** *(~3× plus long)* : sentier forestier de ~240 m au milieu des sapins, chênes, souches et rochers moussus, **13 vagues aléatoires (2 à 4 ennemis)** et duel final contre **Grizzly Jack**.
- **Duels de Boss « READY – STEADY – GO! »** :
  - Ambiance sonore dédiée (*Dusty Frontier Ambience*), voix d'annonceur énergique, délai aléatoire après *STEADY*, pénalité immédiate en cas de tir anticipé (*TROP TÔT !*) et temps de réaction des boss de plus en plus rapides à chaque niveau.
- **Combat tactique & survie** :
  - **Colt .45 à 6 coups** en vue première personne avec rechargement manuel/automatique et recul réaliste.
  - **Système de couverture & lignes de vue réelles** (les tirs sont bloqués par les caisses, chariots, rochers et bâtiments).
  - **Headshots instantanés**, grognements de douleur ennemis, **barre de vie**, consommable **Tabac à chiquer** (`x3`, `+30 PV` avec icône dédiée et bruitage) et **séquence de mort cinématique** en vue FPS avec recul de caméra.
- **Codes secrets de progression** : un code unique non devinable s'affiche après chaque Boss vaincu pour reprendre directement au niveau suivant depuis le menu **Reprendre à un niveau**.
- **Multilingue (6 langues)** : Français, Anglais, Allemand, Italien, Espagnol et Portugais (détection automatique de la langue du téléphone + changement à chaud sans redémarrer).
- **Mises à jour intégrées via GitHub Releases** : vérification silencieuse au démarrage et bouton **`MAJ`** dans le menu principal pour télécharger directement la dernière release APK depuis ce dépôt.

---

## Architecture technique

| Module | Dossier | Rôle |
| :--- | :--- | :--- |
| **Cœur & Mises à jour** | `Assets/_Project/Scripts/Core` | `GameSettingsSO`, `GitHubUpdateManager` (GitHub Releases API), gestion multiplateforme |
| **Managers & Scènes** | `Assets/_Project/Scripts/Managers` | `GameManager` persistant, `SceneLoader` (avec scène tampon `00_Loading`), réglages |
| **Gameplay & IA** | `Assets/_Project/Scripts/Gameplay` | `Level1RailController`, `OutlawTarget` (couverture, LOS, chutes toits/balcons), `BossDuelController`, `FirstPersonColtController`, `PlayerHealthController`, `PlayerDeathSequence` |
| **Contrôles 180°** | `Assets/_Project/Scripts/Input` | `Level1GyroAimController` (New Input System, gyroscope Android + fallback souris PC) |
| **Environnement vivant** | `Assets/_Project/Scripts/Environment` | `TumbleweedSpawner`, `WesternHorseAmbientController`, `FleeingHorseController`, `PigWanderAmbient`, `SteamTrainController` |
| **Localisation & Save** | `Localization`, `SaveSystem` | Unity Localization 6 langues, sauvegarde JSON locale et codes secrets de niveaux |
| **Builder & Outils** | `Scripts/Editor`, `Tools/` | Générateur automatisé des scènes (`DustlandProjectBuilder.cs`), conversion QEM étanche (`qem_convert_assets.py`) et serveur APK local |

---

## Installation & Compilation

### Installer sur Android (Releases)
1. Rendez-vous dans l'onglet **[Releases](https://github.com/Archivist-Atlas/DUSTLAND/releases/latest)** de ce dépôt.
2. Téléchargez le fichier `.apk` le plus récent sur votre smartphone Android (`Android 8.0 / API 26+`, `ARM64`) et installez-le.
3. Les futures versions vous seront automatiquement proposées directement dans le menu du jeu via le bouton **`MAJ`**.

### Compiler depuis Unity 6
1. Ouvrez le projet avec **Unity 6 (`6000.5.4f1`)** (module Android Build Support installé).
2. Dans la barre de menu Unity :
   - `Dustland → Build Complete Phase 1 Project` pour reconstruire toutes les scènes (`00_Intro` à `04_Level3`).
   - `Dustland → Build Android APK (Builds/DUSTLAND_Phase1.apk)` pour générer l'APK dans `Builds/`.
3. Serveur HTTP local pratique pour transférer l'APK en Wi-Fi :
   ```bash
   python Tools/serve_apk.py --port 8080
   ```

---

## Crédits

- **Création & développement** : **LECOMTE Cyril** *(vibe coding)*
- **Moteur** : Unity 6 (URP)
