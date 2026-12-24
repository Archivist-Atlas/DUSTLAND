# DUSTLAND — Documentation d'Architecture (Phase 1)

## 1. Vue d'ensemble
**DUSTLAND** est un jeu de tir mobile dans l'univers Western développé avec **Unity 6 (`6000.5.4f1`)** et **URP (`17.5.0`)**.
L'architecture cible initialement **Android** (mode paysage obligatoire, ARM64 / IL2CPP, API minimale 26) tout en préparant dès la conception le portage **iOS** et **Windows PC**.

---

## 2. Organisation du projet

```text
Assets/_Project/
├── Art/
│   ├── Environments/       # TerrainData, TerrainLayers, meshes procéduraux (montagnes, rochers, buissons, tumbleweed)
│   ├── Characters/         # Réservé Phase 2+
│   ├── Props/              # Réservé aux objets 3D et bâtiments Western futurs
│   ├── Materials/          # Matériaux URP Lit/Unlit + Skybox WesternGoldenSky
│   ├── Textures/           # Textures PBR (Albedo + Normal) sable, piste, roche, sauge, tumbleweed, nuages, poussière
│   ├── Shaders/            # WesternGoldenSky.shader (ciel atmosphérique coucher de soleil + nuages)
│   └── UI/                 # Sprites Western (boutons, cadres, dégradé, séparateur laiton)
├── Audio/
│   ├── Music/              # Dust and Steel.mp3
│   ├── Ambience/           # Dusty Frontier Ambience.mp3
│   └── SFX/                # Réservé SFX armes / tumbleweed / boutons
├── Video/                  # HackOeil.mp4
├── Animations/             # Réservé Phase 2+
├── Prefabs/                # GameManager.prefab, Tumbleweed.prefab
├── Scenes/
│   ├── 00_Intro.unity                # Scène de boot : vidéo HackOeil.mp4 + préchargement asynchrone du menu
│   ├── 01_MainMenu.unity             # Menu principal 3D Western réaliste + tumbleweed + musique
│   └── 02_GameplayPlaceholder.unity  # Écran de vérification de navigation (Phase 2)
├── Scripts/
│   ├── Core/               # PlatformService, GameSettingsSO, SceneLoader
│   ├── Managers/           # GameManager (DontDestroyOnLoad), SettingsManager
│   ├── Audio/              # AudioManager (musique crossfade, ambiance, UI SFX, Gameplay SFX)
│   ├── Localization/       # LocalizationService (Unity Localization), LocalizedTMPText
│   ├── Input/              # AimInputContracts (IAimInputProvider, IGyroAimController), InputService
│   ├── SaveSystem/         # ISaveService, LocalSaveService, ILevelCodeService (stub Phase 2)
│   ├── Gameplay/           # Contrats Phase 2 (IAutoMovementController, IStopZoneController, IWeaponController, ILevelSystem)
│   ├── Environment/        # IAmbientWorldEvent, TumbleweedSpawner, TumbleweedController, WesternMenuCameraRig, CloudLayerDrifter
│   ├── UI/                 # IntroVideoController, MainMenuController, WesternButtonAnimator, CreditsDataSO, GameplayPlaceholderController, SafeAreaFitter
│   └── Editor/             # DustlandProjectBuilder (génération complète automatisée + capture d'aperçu)
├── Settings/               # URP_Mobile_Pipeline, URP_UniversalRenderer, WesternPostProcessProfile, CreditsData
├── Resources/              # GameSettings.asset
├── Localization/           # LocalizationSettings, 6 Locales (EN, FR, DE, IT, ES, PT), StringTable UI_Strings
└── Fonts/                  # WesternSerifBold.ttf, WesternSerifBold_SDF.asset
```

---

## 3. Systèmes clés implémentés

### 3.1. Introduction cinématique (`00_Intro.unity`)
- Lit `HackOeil.mp4` via `VideoPlayer` -> `RenderTexture` -> `RawImage` (avec `AspectRatioFitter` 16:9) et piste audio dédiée.
- Précharge `01_MainMenu.unity` en tâche de fond dès le lancement (`allowSceneActivation = false`) pour éliminer tout écran noir entre la fin de la vidéo et l'apparition du décor 3D.
- Bouton **Passer** localisé apparaissant discrètement après 1 seconde.
- Gestion complète des erreurs et timeout de préparation (passage fluide au menu en cas d'impossibilité de lecture).
- Déclenche le fondu entrant de `Dust and Steel.mp3` pendant la transition vers le menu.

### 3.2. Univers 3D Western & Tumbleweed (`01_MainMenu.unity`)
- **Ciel** : shader URP personnalisé `Dustland/WesternGoldenSky` simulant un coucher de soleil chaud de l'Ouest américain, halo solaire, brume d'horizon et nuages d'altitude animés, complété par des nappes nuageuses 3D (`CloudLayerDrifter`).
- **Reliefs** : 3 plans de chaînes montagneuses rocheuses sculptées (`Foothills_NearRight`, `Foothills_NearLeft`, `SierraRange_MidBackdrop`, `DistantPeaks_FarHorizon`) avec perspective atmosphérique (brouillard exponentiel doré) et lumière rasante de fin de journée.
- **Sol** : `Terrain` Unity sculpté (260 m x 260 m) avec piste centrale poussiéreuse à ornières (prête à accueillir les bâtiments 3D Western sur les côtés), pierres/rochers désertiques, buissons de sauge sèche et particules de poussière dorée.
- **Tumbleweed** : `TumbleweedSpawner` (pool d'objets sans allocation mémoire) faisant rouler un tumbleweed sur des trajectoires de Bézier variées toutes les **60 à 90 secondes** aléatoirement, avec rotation physiquement cohérente, rafales de vent, petits rebonds et suivi de la hauteur du terrain. Implémente `IAmbientWorldEvent` pour ajouter facilement d'autres animations vivantes (aigles, tourbillons de poussière, cavaliers lointains).

### 3.3. Audio (`AudioManager`)
- Lecture automatique en boucle sans coupure de `Dust and Steel.mp3` à l'arrivée sur le menu principal, accompagnée en fond discret de `Dusty Frontier Ambience.mp3`.
- Ne relance jamais la musique lors de l'ouverture des panneaux (`Reprendre à un niveau`, `Crédits`) ou du changement de langue.
- Canaux dédiés prêts pour les futurs sons (vent, tumbleweeds, tirs, rechargements, effets UI).

### 3.4. Localisation multilingue (Unity Localization)
- Reprend exactement les **6 langues** du projet `AR_gun` : **Anglais (`en`), Français (`fr`), Allemand (`de`), Italien (`it`), Espagnol (`es`), Portugais (`pt`)**.
- Détection automatique de la langue de l'appareil au premier lancement + mémorisation dans `PlayerPrefs`.
- Changement de langue instantané à chaud depuis la barre en bas à droite du menu sans redémarrer l'application.
- Toutes les chaînes sont stockées dans la table `UI_Strings` (`Assets/_Project/Localization/Tables/`).

### 3.5. Préparation Phase 2 (Gameplay 180° gyroscopique & multiplateforme)
- `IAimInputProvider` / `IGyroAimController` + `Gyro180AimProvider` & `DesktopAimProvider` prêts pour le système de visée 180° (inspiré du mode solo 180° de `AR_gun`) avec le **New Input System**.
- Contrats prêts dans `Scripts/Gameplay/GameplayContracts.cs` : `IAutoMovementController`, `IStopZoneController`, `IWeaponController`, `ILevelSystem`, `LevelDefinitionSO`.
- Contrat `ILevelCodeService` prêt pour le futur système de codes de reprise de niveau.

---

## 4. Commandes Editor & Reconstruction
Dans Unity, le menu **`Dustland`** expose :
- `Dustland > Build Complete Phase 1 Project` : reconstruit/met à jour proprement les assets, la localisation et les 3 scènes.
- `Dustland > Capture Main Menu Preview (1920x1080)` : génère un rendu haute résolution dans `docs/preview_main_menu.png`.

## 5. Configuration Android & Tests restants
- **Déjà configuré** : `ColorSpace.Linear`, orientation paysage uniquement (`LandscapeLeft` / `LandscapeRight`), `Min SDK 26`, `IL2CPP`, `ARM64`, package `com.hackoeil.dustland`, URP mobile optimisé.
- **À tester sur matériel réel** :
  - Déploiement APK sur un smartphone Android (aucun appareil ADB n'était connecté lors de la génération) pour valider la fluidité FPS, le décodage matériel de `HackOeil.mp4` et l'affichage des zones sûres (`SafeAreaFitter`).
  - Ajout des bâtiments/objets 3D Western fournis ultérieurement le long des deux côtés de la piste centrale déjà dégagée dans `01_MainMenu.unity`.
