using System;
using System.Collections.Generic;
using System.IO;
using Dustland.Core;
using Dustland.Environment;
using Dustland.Gameplay;
using Dustland.Localization;
using Dustland.Managers;
using Dustland.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Dustland.Editor
{
    public static class DustlandProjectBuilder
    {
        private const string ProjectRoot = "Assets/_Project";
        private const string ScenesDir = ProjectRoot + "/Scenes";
        private const string SettingsDir = ProjectRoot + "/Settings";
        private const string MaterialsDir = ProjectRoot + "/Art/Materials";
        private const string TexturesDir = ProjectRoot + "/Art/Textures";
        private const string UiArtDir = ProjectRoot + "/Art/UI";
        private const string EnvArtDir = ProjectRoot + "/Art/Environments";
        private const string PrefabsDir = ProjectRoot + "/Prefabs";
        private const string FontsDir = ProjectRoot + "/Fonts";
        private const string LocDir = ProjectRoot + "/Localization";

        [MenuItem("Dustland/Build Complete Phase 1 Project")]
        public static void BuildAll()
        {
            Debug.Log("[DustlandProjectBuilder] Starting complete Phase 1 build...");
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            ConfigureTextureImporters();
            ConfigureUrpAndQualitySettings();
            ConfigurePlatformPlayerSettings();

            TMP_FontAsset westernFont = BuildWesternTmpFont();
            GameSettingsSO gameSettings = BuildGameSettingsAsset();
            CreditsDataSO creditsData = BuildCreditsDataAsset();
            BuildUnityLocalizationAssets();

            GameObject gameManagerPrefab = BuildGameManagerPrefab(gameSettings);
            TumbleweedController tumbleweedPrefab = BuildTumbleweedPrefab();

            BuildIntroScene(westernFont, gameManagerPrefab);
            BuildLoadingScene();
            BuildMainMenuScene(westernFont, gameManagerPrefab, tumbleweedPrefab, creditsData);
            BuildLevel1Scene(westernFont, gameManagerPrefab, tumbleweedPrefab);
            BuildLevel2PlainsScene(westernFont, gameManagerPrefab, tumbleweedPrefab);
            BuildLevel3ForestScene(westernFont, gameManagerPrefab, tumbleweedPrefab);
            BuildGameplayPlaceholderScene(westernFont, gameManagerPrefab);

            ConfigureBuildScenes();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DustlandProjectBuilder] Phase 1 build completed successfully!");
        }

        public static void BuildAllBatch()
        {
            BuildAll();
            CaptureMenuPreview();
        }

        [MenuItem("Dustland/Build Android APK (Builds/DUSTLAND_Phase1.apk)")]
        public static void BuildAndroidApk()
        {
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 20;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.optimizedFramePacing = false;
            string buildsDir = Path.Combine(Directory.GetCurrentDirectory(), "Builds");
            Directory.CreateDirectory(buildsDir);
            string apkPath = Path.Combine(buildsDir, "DUSTLAND_Phase1.apk");

            string[] scenes =
            {
                ScenesDir + "/00_Intro.unity",
                ScenesDir + "/00_Loading.unity",
                ScenesDir + "/01_MainMenu.unity",
                ScenesDir + "/02_Level1.unity",
                ScenesDir + "/03_Level2.unity",
                ScenesDir + "/04_Level3.unity",
                ScenesDir + "/02_GameplayPlaceholder.unity"
            };

            BuildPlayerOptions opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log($"[DustlandProjectBuilder] Android APK built successfully: {apkPath} ({report.summary.totalSize / (1024f * 1024f):F2} MB)");
            }
            else
            {
                Debug.LogError($"[DustlandProjectBuilder] Android APK build failed: {report.summary.result}");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Dustland/Capture Main Menu Preview (1920x1080)")]
        public static void CaptureMenuPreview()
        {
            string scenePath = ScenesDir + "/01_MainMenu.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogError("[DustlandProjectBuilder] 01_MainMenu.unity not found.");
                return;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[DustlandProjectBuilder] Main Camera not found in 01_MainMenu.");
                return;
            }

            // Temporarily switch ScreenSpaceOverlay canvases to ScreenSpaceCamera so the preview captures UI + 3D together
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var origModes = new Dictionary<Canvas, RenderMode>();
            foreach (Canvas c in canvases)
            {
                origModes[c] = c.renderMode;
                if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 1.0f;
                }
            }

            int width = 1920;
            int height = 1080;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            cam.targetTexture = null;
            RenderTexture.active = prev;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            // Restore Canvas modes
            foreach (var kv in origModes)
            {
                if (kv.Key != null)
                {
                    kv.Key.renderMode = kv.Value;
                    kv.Key.worldCamera = null;
                }
            }

            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "docs");
            Directory.CreateDirectory(outDir);
            string outPath = Path.Combine(outDir, "preview_main_menu.png");
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            Debug.Log($"[DustlandProjectBuilder] Captured Main Menu preview to {outPath}");
        }

        // =========================================================================
        // 1. IMPORTERS, URP & PLAYER SETTINGS
        // =========================================================================
        private static void ConfigureTextureImporters()
        {
            string[] normalMaps =
            {
                TexturesDir + "/DesertSand_Normal.png",
                TexturesDir + "/DesertTrail_Normal.png",
                TexturesDir + "/WesternRock_Normal.png",
                TexturesDir + "/RailwayGravel_Normal.png",
                ProjectRoot + "/Art/Characters/Cheval_1/Cheval_1_Normal.png",
                ProjectRoot + "/Art/Props/Buildings/Saloon/Saloon_Normal.png",
                ProjectRoot + "/Art/Props/Buildings/GeneralStore/GeneralStore_Normal.png",
                ProjectRoot + "/Art/Props/Buildings/WesternBuilding4/WesternBuilding4_Normal.png",
                ProjectRoot + "/Art/Props/Cactus_1/Cactus_1_Normal.png"
            };
            foreach (string path in normalMaps)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.mipmapEnabled = true;
                    ti.SaveAndReimport();
                }
            }

            string[] repeatTextures =
            {
                TexturesDir + "/DesertSand_Albedo.png",
                TexturesDir + "/DesertTrail_Albedo.png",
                TexturesDir + "/WesternRock_Albedo.png",
                TexturesDir + "/RailwayGravel_Albedo.png"
            };
            foreach (string path in repeatTextures)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.mipmapEnabled = true;
                    ti.SaveAndReimport();
                }
            }

            string[] alphaTextures =
            {
                TexturesDir + "/Sagebrush_Alpha.png",
                TexturesDir + "/PrairieGrass_Alpha.png",
                TexturesDir + "/Tumbleweed_Alpha.png",
                TexturesDir + "/CloudWisp_Alpha.png",
                TexturesDir + "/DustMote_Alpha.png"
            };
            foreach (string path in alphaTextures)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.mipmapEnabled = true;
                    ti.SaveAndReimport();
                }
            }

            string[] uiSprites =
            {
                UiArtDir + "/UI_ButtonNormal.png",
                UiArtDir + "/UI_ButtonHover.png",
                UiArtDir + "/UI_PanelFrame.png",
                UiArtDir + "/UI_InputField.png",
                UiArtDir + "/UI_BrassDivider.png",
                UiArtDir + "/UI_LeftScrimGradient.png",
                UiArtDir + "/Logo_DUSTLAND.png"
            };
            foreach (string path in uiSprites)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    if (!path.EndsWith("UI_BrassDivider.png") && !path.EndsWith("UI_LeftScrimGradient.png") && !path.EndsWith("Logo_DUSTLAND.png"))
                    {
                        ti.spriteBorder = new Vector4(20, 20, 20, 20);
                    }
                    ti.SaveAndReimport();
                }
            }

            // Configure App Icon & Transparent Foreground for full-bleed Android Adaptive Icons (no white circle!)
            string[] iconPaths = { UiArtDir + "/AppIcon.png", UiArtDir + "/AppIcon_TransparentFg.png" };
            foreach (string iconPath in iconPaths)
            {
                if (AssetImporter.GetAtPath(iconPath) is TextureImporter iconTi)
                {
                    iconTi.textureType = TextureImporterType.Default;
                    iconTi.npotScale = TextureImporterNPOTScale.None;
                    iconTi.mipmapEnabled = false;
                    iconTi.alphaIsTransparency = true;
                    iconTi.isReadable = true;
                    iconTi.textureCompression = TextureImporterCompression.Uncompressed;
                    iconTi.maxTextureSize = 1024;
                    iconTi.SaveAndReimport();
                }
            }

            // Stream large MP3 music & ambience tracks from disk instead of decompressing PCM into Android RAM
            string[] musicPaths =
            {
                ProjectRoot + "/Audio/Music/Dust and Steel.mp3",
                ProjectRoot + "/Audio/Music/Dusty Trail Waltz_1.mp3",
                ProjectRoot + "/Audio/Music/level_3.mp3",
                ProjectRoot + "/Audio/Ambience/Dusty Frontier Ambience.mp3"
            };
            foreach (string mp in musicPaths)
            {
                if (AssetImporter.GetAtPath(mp) is AudioImporter ai)
                {
                    AudioImporterSampleSettings ss = ai.defaultSampleSettings;
                    ss.loadType = AudioClipLoadType.Streaming;
                    ai.defaultSampleSettings = ss;
                    ai.SaveAndReimport();
                }
            }

            // Configure imported OBJ models (32-bit indices + calculated clean normals)
            string[] importedObjs =
            {
                ProjectRoot + "/Art/Characters/Cheval_1/cheval_1.obj",
                ProjectRoot + "/Art/Characters/Hero/Hero.obj",
                ProjectRoot + "/Art/Characters/Boss1/Boss1.obj",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj",
                ProjectRoot + "/Art/Weapons/Colt1/Colt1.obj",
                ProjectRoot + "/Art/Props/MurWanted/MurWanted.obj",
                ProjectRoot + "/Art/Props/Cover/BarrelsCrates/BarrelsCrates.obj",
                ProjectRoot + "/Art/Props/Cover/CratesSacks/CratesSacks.obj",
                ProjectRoot + "/Art/Props/Cover/Wagon/Wagon.obj",
                ProjectRoot + "/Art/Props/Cover/Fence/Fence.obj",
                ProjectRoot + "/Art/Props/Cover/Firewood/Firewood.obj",
                ProjectRoot + "/Art/Props/Train/Train.obj",
                ProjectRoot + "/Art/Characters/Animals/Ane/Ane.obj",
                ProjectRoot + "/Art/Characters/Animals/Cheval2/Cheval2.obj",
                ProjectRoot + "/Art/Characters/Animals/Chien1/Chien1.obj",
                ProjectRoot + "/Art/Characters/Animals/Porc1/Porc1.obj",
                ProjectRoot + "/Art/Characters/Animals/Porc2/Porc2.obj",
                ProjectRoot + "/Art/Props/Ranch/NicheChien/NicheChien.obj",
                ProjectRoot + "/Art/Props/Ranch/EnclosCochons/EnclosCochons.obj",
                ProjectRoot + "/Art/Props/Ranch/Wheel/Wheel.obj",
                ProjectRoot + "/Art/Props/Buildings/GrandeGrange/GrandeGrange.obj",
                ProjectRoot + "/Art/Props/Buildings/Scirie/Scirie.obj",
                ProjectRoot + "/Art/Props/Buildings/PetiteCabane/PetiteCabane.obj",
                ProjectRoot + "/Art/Props/Buildings/Bergerie/Bergerie.obj",
                ProjectRoot + "/Art/Props/Buildings/VieilleCabane/VieilleCabane.obj",
                ProjectRoot + "/Art/Props/Buildings/Grange2/Grange2.obj",
                ProjectRoot + "/Art/Props/Buildings/CabaneAnimaux/CabaneAnimaux.obj",
                ProjectRoot + "/Art/Props/Buildings/Bank/Bank.obj",
                ProjectRoot + "/Art/Props/Buildings/SheriffOffice/SheriffOffice.obj",
                ProjectRoot + "/Art/Props/Buildings/HotelBalcon/HotelBalcon.obj",
                ProjectRoot + "/Art/Props/Buildings/TrainStation/TrainStation.obj",
                ProjectRoot + "/Art/Props/TownProps/TrottoirBois/TrottoirBois.obj",
                ProjectRoot + "/Art/Props/TownProps/Eolienne/Eolienne.obj",
                ProjectRoot + "/Art/Props/TownProps/HitchingPost/HitchingPost.obj",
                ProjectRoot + "/Art/Props/TownProps/Abreuvoir/Abreuvoir.obj",
                ProjectRoot + "/Art/Props/TownProps/ArbreMort1/ArbreMort1.obj",
                ProjectRoot + "/Art/Props/TownProps/ArbreMort2/ArbreMort2.obj",
                ProjectRoot + "/Art/Props/TownProps/Lanterne/Lanterne.obj",
                ProjectRoot + "/Art/Props/TownProps/Foin/Foin.obj",
                ProjectRoot + "/Art/Props/Buildings/Saloon/Saloon.obj",
                ProjectRoot + "/Art/Props/Buildings/GeneralStore/GeneralStore.obj",
                ProjectRoot + "/Art/Props/Buildings/Grange/Grange.obj",
                ProjectRoot + "/Art/Props/Buildings/WesternBuilding4/WesternBuilding4.obj",
                ProjectRoot + "/Art/Props/Cactus_1/Cactus_1.obj"
            };
            foreach (string objPath in importedObjs)
            {
                if (AssetImporter.GetAtPath(objPath) is ModelImporter mi)
                {
                    mi.indexFormat = ModelImporterIndexFormat.UInt32;
                    mi.importNormals = ModelImporterNormals.Calculate;
                    mi.normalSmoothingAngle = 60f;
                    mi.importTangents = ModelImporterTangents.CalculateMikk;
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.SaveAndReimport();
                }
            }
        }

        private static void ConfigureUrpAndQualitySettings()
        {
            string rendererPath = SettingsDir + "/URP_UniversalRenderer.asset";
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            string urpMobilePath = SettingsDir + "/URP_Mobile_Pipeline.asset";
            UniversalRenderPipelineAsset mobileAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpMobilePath);
            if (mobileAsset == null)
            {
                mobileAsset = UniversalRenderPipelineAsset.Create(rendererData);
                mobileAsset.supportsHDR = true;
                mobileAsset.msaaSampleCount = 2;
                mobileAsset.shadowDistance = 120f;
                mobileAsset.shadowCascadeCount = 2;
                mobileAsset.renderScale = 1.0f;
                AssetDatabase.CreateAsset(mobileAsset, urpMobilePath);
            }

            GraphicsSettings.defaultRenderPipeline = mobileAsset;
            QualitySettings.renderPipeline = mobileAsset;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = mobileAsset;
            }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
        }

        private static void ConfigurePlatformPlayerSettings()
        {
            PlayerSettings.companyName = "HackOeil";
            PlayerSettings.productName = "DUSTLAND";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Landscape-only for mobile Western 180° experience
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Android configuration
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.hackoeil.dustland");
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.optimizedFramePacing = false;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // Future iOS & Windows bundle identifiers
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.hackoeil.dustland");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.hackoeil.dustland");

            // Assign Full-Bleed Game App Icon across all platforms (Android Adaptive, Round, Legacy, iOS, Windows)
            Texture2D appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(UiArtDir + "/AppIcon.png");
            Texture2D transparentFg = AssetDatabase.LoadAssetAtPath<Texture2D>(UiArtDir + "/AppIcon_TransparentFg.png");
            if (appIcon != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { appIcon }, IconKind.Application);

                // Android Adaptive Icon (API 26+): full-bleed background + transparent foreground (NO white circle!)
                PlatformIcon[] adaptiveSlots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
                if (adaptiveSlots != null && adaptiveSlots.Length > 0)
                {
                    for (int i = 0; i < adaptiveSlots.Length; i++)
                    {
                        adaptiveSlots[i].SetTextures(new[] { appIcon, transparentFg != null ? transparentFg : appIcon });
                    }
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptiveSlots);
                }

                PlatformIcon[] roundSlots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Round);
                if (roundSlots != null && roundSlots.Length > 0)
                {
                    for (int i = 0; i < roundSlots.Length; i++) roundSlots[i].SetTexture(appIcon);
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Round, roundSlots);
                }

                PlatformIcon[] legacySlots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Legacy);
                if (legacySlots != null && legacySlots.Length > 0)
                {
                    for (int i = 0; i < legacySlots.Length; i++) legacySlots[i].SetTexture(appIcon);
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Legacy, legacySlots);
                }
            }

            // Ensure New Input System is enabled in ProjectSettings
            SerializedObject ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty activeInputProp = ps.FindProperty("activeInputHandler");
            if (activeInputProp != null)
            {
                activeInputProp.intValue = 1; // New Input System only (recommended on Android)
                ps.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static TMP_FontAsset BuildWesternTmpFont()
        {
            // Ensure TMP Settings asset exists in a Resources folder before creating TMP_FontAsset
            if (Resources.Load<TMP_Settings>("TMP Settings") == null)
            {
                string tmpResDir = "Assets/TextMesh Pro/Resources";
                Directory.CreateDirectory(tmpResDir);
                TMP_Settings tmpSettings = ScriptableObject.CreateInstance<TMP_Settings>();
                AssetDatabase.CreateAsset(tmpSettings, tmpResDir + "/TMP Settings.asset");
                AssetDatabase.SaveAssets();
            }

            string sdfPath = FontsDir + "/WesternSerifBold_SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(sdfPath);
            if (existing != null) return existing;

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(FontsDir + "/WesternSerifBold.ttf");
            if (sourceFont == null)
            {
                Debug.LogWarning("[DustlandProjectBuilder] WesternSerifBold.ttf not found; using default TMP font.");
                return TMP_Settings.defaultFontAsset;
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                90,
                9,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic
            );
            fontAsset.name = "WesternSerifBold_SDF";
            AssetDatabase.CreateAsset(fontAsset, sdfPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "WesternSerifBold_SDF Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "WesternSerifBold_SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static GameSettingsSO BuildGameSettingsAsset()
        {
            string resDir = ProjectRoot + "/Resources";
            Directory.CreateDirectory(resDir);
            string path = resDir + "/GameSettings.asset";
            GameSettingsSO asset = AssetDatabase.LoadAssetAtPath<GameSettingsSO>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<GameSettingsSO>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.introSceneName = "00_Intro";
            asset.mainMenuSceneName = "01_MainMenu";
            asset.level1SceneName = "02_Level1";
            asset.gameplayPlaceholderSceneName = "02_GameplayPlaceholder";
            asset.mainMenuMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/Dust and Steel.mp3");
            asset.level1Music = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/Dusty Trail Waltz_1.mp3");
            asset.desertWindAmbience = null; // Main menu plays exclusively Dust and Steel.mp3
            asset.defaultMusicVolume = 0.78f;
            asset.defaultAmbienceVolume = 0.28f;
            asset.fallbackLocaleCode = "fr";
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static CreditsDataSO BuildCreditsDataAsset()
        {
            string path = SettingsDir + "/CreditsData.asset";
            CreditsDataSO asset = AssetDatabase.LoadAssetAtPath<CreditsDataSO>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CreditsDataSO>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.entries = new[]
            {
                new CreditEntry { roleLocalizationKey = "credits_creator", defaultRoleLabel = "Créateur", names = "LECOMTE Cyril" },
                new CreditEntry { roleLocalizationKey = "credits_music", defaultRoleLabel = "Musique", names = "\"Dust and Steel\"" }
            };
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // =========================================================================
        // 2. UNITY LOCALIZATION (6 LANGUAGES FROM AR_GUN: EN, FR, DE, IT, ES, PT)
        // =========================================================================
        private static void BuildUnityLocalizationAssets()
        {
            Directory.CreateDirectory(LocDir + "/Locales");
            Directory.CreateDirectory(LocDir + "/Tables");

            string settingsPath = LocDir + "/LocalizationSettings.asset";
            LocalizationSettings locSettings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(settingsPath);
            if (locSettings == null)
            {
                locSettings = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(locSettings, settingsPath);
            }
            LocalizationEditorSettings.ActiveLocalizationSettings = locSettings;

            string[] codes = { "en", "fr", "de", "it", "es", "pt" };
            var locales = new Dictionary<string, Locale>();
            foreach (string code in codes)
            {
                string localePath = $"{LocDir}/Locales/Locale_{code}.asset";
                Locale locale = AssetDatabase.LoadAssetAtPath<Locale>(localePath);
                if (locale == null)
                {
                    locale = Locale.CreateLocale(new LocaleIdentifier(code));
                    locale.name = $"Locale_{code.ToUpperInvariant()}";
                    AssetDatabase.CreateAsset(locale, localePath);
                }
                if (!LocalizationEditorSettings.GetLocales().Contains(locale))
                {
                    LocalizationEditorSettings.AddLocale(locale);
                }
                locales[code] = locale;
            }

            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationService.DefaultStringTable);
            if (collection == null)
            {
                collection = LocalizationEditorSettings.CreateStringTableCollection(
                    LocalizationService.DefaultStringTable,
                    LocDir + "/Tables"
                );
            }

            // Order: EN, FR, DE, IT, ES, PT
            var translations = new Dictionary<string, string[]>
            {
                ["intro_skip"] = new[] { "SKIP", "PASSER", "ÜBERSPRINGEN", "SALTA", "OMITIR", "PULAR" },
                ["menu_subtitle"] = new[]
                {
                    "WESTERN FRONTIER",
                    "L'OUEST SAUVAGE",
                    "WILDER WESTEN",
                    "SELVAGGIO WEST",
                    "LEJANO OESTE",
                    "VELHO OESTE"
                },
                ["menu_start"] = new[]
                {
                    "START GAME",
                    "DÉMARRER UNE PARTIE",
                    "SPIEL STARTEN",
                    "INIZIA PARTITA",
                    "INICIAR PARTIDA",
                    "INICIAR JOGO"
                },
                ["menu_resume"] = new[]
                {
                    "RESUME AT A LEVEL",
                    "REPRENDRE À UN NIVEAU",
                    "LEVEL FORTSETZEN",
                    "RIPRENDI DA UN LIVELLO",
                    "REANUDAR EN UN NIVEL",
                    "RETOMAR EM UM NÍVEL"
                },
                ["menu_howto"] = new[]
                {
                    "HOW TO PLAY",
                    "COMMENT JOUER",
                    "ANLEITUNG",
                    "COME GIOCARE",
                    "CÓMO JUGAR",
                    "COMO JOGAR"
                },
                ["howto_title"] = new[]
                {
                    "HOW TO PLAY",
                    "COMMENT JOUER",
                    "SPIELANLEITUNG",
                    "COME GIOCARE",
                    "CÓMO JUGAR",
                    "COMO JOGAR"
                },
                ["howto_body"] = new[]
                {
                    "<b>1. AUTO MOVEMENT & COMBAT</b>\nYour cowboy moves forward automatically and stops at each enemy wave. Move your phone (180° gyroscope) to aim, shoot all outlaws (headshots kill instantly), and reload your Colt.\nUse chewing tobacco (+30 HP) or set up camp between waves (Level 3+, 100% HP).\n\n<b>2. BOSS DUEL — READY • STEADY • GO</b>\nWhen the boss arrives, your gun is holstered for a Western duel.\n• <b>READY / STEADY</b>: DO NOT shoot! Firing early means instant defeat.\n• <b>GO!</b>: Draw and shoot before the boss — one single bullet wins the duel!",
                    "<b>1. DÉPLACEMENT AUTOMATIQUE & COMBAT</b>\nVotre personnage avance tout seul et s'arrête automatiquement devant chaque vague d'ennemis. Bougez votre téléphone (gyroscope 180°) pour viser, éliminez tous les hors-la-loi (tir en tête = élimination directe) et rechargez votre Colt.\nUtilisez le tabac à chiquer (+30 PV) ou installez le campement entre deux vagues (dès le Niveau 3, 100 % PV).\n\n<b>2. DUEL DE BOSS — READY • STEADY • GO</b>\nArrivé face au boss, votre arme est rangée pour un vrai duel Western.\n• <b>READY / STEADY</b> : interdiction de tirer ! Un tir anticipé entraîne la défaite immédiate.\n• <b>GO !</b> : dégainez et tirez avant le boss — une seule balle décide du vainqueur !",
                    "<b>1. AUTOMATISCHE BEWEGUNG & KAMPF</b>\nDein Cowboy bewegt sich automatisch vorwärts und hält bei jeder Gegnerwelle an. Ziele mit dem 180°-Gyroskop, besiege alle Banditen (Kopfschuss = sofortiger Treffer) und lade deinen Colt nach.\nNutze Kautabak (+30 TP) oder das Lager zwischen den Wellen (ab Level 3, 100 % TP).\n\n<b>2. BOSS-DUELL — READY • STEADY • GO</b>\nBeim Boss wird deine Waffe für das Duell geholstert.\n• <b>READY / STEADY</b>: NICHT schießen! Zu frühes Schießen bedeutet sofortige Niederlage.\n• <b>GO!</b>: Ziehe und schieße schneller als der Boss — eine einzige Kugel entscheidet!",
                    "<b>1. MOVIMENTO AUTOMATICO & COMBATTIMENTO</b>\nIl tuo cowboy avanza da solo e si ferma automaticamente a ogni ondata di nemici. Muovi il telefono (giroscopio 180°) per mirare, elimina tutti i fuorilegge (colpo alla testa = eliminazione immediata) e ricarica il Colt.\nUsa il tabacco da masticare (+30 PS) o l'accampamento tra due ondate (dal Livello 3, 100% PS).\n\n<b>2. DUELLO BOSS — READY • STEADY • GO</b>\nDavanti al boss l'arma viene riposta per il duello.\n• <b>READY / STEADY</b>: NON sparare! Sparare in anticipo significa sconfitta immediata.\n• <b>GO!</b>: Estrai e spara prima del boss — un solo proiettile decide il vincitore!",
                    "<b>1. MOVIMIENTO AUTOMÁTICO Y COMBATE</b>\nTu personaje avanza solo y se detiene automáticamente ante cada oleada de enemigos. Mueve tu teléfono (giroscopio 180°) para apuntar, elimina a todos los forajidos (disparo a la cabeza = baja instantánea) y recarga tu Colt.\nUsa el tabaco de mascar (+30 PV) o acampa entre oleadas (desde el Nivel 3, 100% PV).\n\n<b>2. DUELO DE JEFE — READY • STEADY • GO</b>\nAl llegar al jefe, tu arma se guarda para un duelo del Oeste.\n• <b>READY / STEADY</b>: ¡PROHIBIDO disparar! Disparar antes significa derrota inmediata.\n• <b>GO!</b>: Desenfunda y dispara antes que el jefe — ¡una sola bala decide el ganador!",
                    "<b>1. MOVIMENTO AUTOMÁTICO E COMBATE</b>\nSeu cowboy avança sozinho e para automaticamente a cada onda de inimigos. Mova o celular (giroscópio 180°) para mirar, elimine todos os bandidos (tiro na cabeça = eliminação imediata) e recarregue seu Colt.\nUse tabaco de mascar (+30 PV) ou monte acampamento entre ondas (a partir do Nível 3, 100% PV).\n\n<b>2. DUELO DE CHEFE — READY • STEADY • GO</b>\nAo chegar no chefe, sua arma é guardada para o duelo.\n• <b>READY / STEADY</b>: NÃO atire! Atirar antes causa derrota imediata.\n• <b>GO!</b>: Saque e atire antes do chefe — uma única bala decide o vencedor!"
                },
                ["menu_credits"] = new[]
                {
                    "CREDITS",
                    "CRÉDITS",
                    "CREDITS",
                    "CREDITI",
                    "CRÉDITOS",
                    "CRÉDITOS"
                },
                ["menu_quit"] = new[]
                {
                    "QUIT",
                    "QUITTER",
                    "BEENDEN",
                    "ESCI",
                    "SALIR",
                    "SAIR"
                },
                ["resume_title"] = new[]
                {
                    "RESUME AT A LEVEL",
                    "REPRENDRE À UN NIVEAU",
                    "LEVEL FORTSETZEN",
                    "RIPRENDI DA UN LIVELLO",
                    "REANUDAR EN UN NIVEL",
                    "RETOMAR EM UM NÍVEL"
                },
                ["resume_desc"] = new[]
                {
                    "Enter the progression code received at the end of a previous run.",
                    "Saisissez le code de progression reçu à la fin d'une partie précédente.",
                    "Gib den Fortschrittscode ein, den du am Ende einer Runde erhalten hast.",
                    "Inserisci il codice di progressione ricevuto alla fine di una partita.",
                    "Introduce el código de progreso recibido al final de una partida anterior.",
                    "Digite o código de progresso recebido ao final de uma partida anterior."
                },
                ["resume_placeholder"] = new[]
                {
                    "LEVEL CODE...",
                    "CODE DU NIVEAU...",
                    "LEVEL-CODE...",
                    "CODICE LIVELLO...",
                    "CÓDIGO DE NIVEL...",
                    "CÓDIGO DO NÍVEL..."
                },
                ["resume_confirm"] = new[]
                {
                    "VALIDATE",
                    "VALIDER",
                    "BESTÄTIGEN",
                    "CONFERMA",
                    "VALIDAR",
                    "VALIDAR"
                },
                ["resume_empty_hint"] = new[]
                {
                    "Please enter a level code.",
                    "Veuillez saisir un code de niveau.",
                    "Bitte gib einen Level-Code ein.",
                    "Inserisci un codice livello.",
                    "Por favor, introduce un código de nivel.",
                    "Por favor, digite um código de nível."
                },
                ["resume_phase2_notice"] = new[]
                {
                    "Level code validation will be activated in Phase 2.",
                    "La validation des codes de niveau sera activée dans la Phase 2.",
                    "Die Prüfung der Level-Codes wird in Phase 2 aktiviert.",
                    "La convalida dei codici livello sarà attivata nella Fase 2.",
                    "La validación de códigos de nivel se activará en la Fase 2.",
                    "A validação dos códigos de nível será ativada na Fase 2."
                },
                ["credits_title"] = new[] { "CREDITS", "CRÉDITS", "CREDITS", "CREDITI", "CRÉDITOS", "CRÉDITOS" },
                ["credits_tagline"] = new[]
                {
                    "A game developed in vibe coding by LECOMTE Cyril.",
                    "Un jeu développé en vibe coding par LECOMTE Cyril.",
                    "Ein Spiel, entwickelt im Vibe Coding von LECOMTE Cyril.",
                    "Un gioco sviluppato in vibe coding da LECOMTE Cyril.",
                    "Un juego desarrollado en vibe coding por LECOMTE Cyril.",
                    "Um jogo desenvolvido em vibe coding por LECOMTE Cyril."
                },
                ["credits_creator"] = new[] { "Game Creator", "Créateur du jeu", "Spieleschöpfer", "Creatore del gioco", "Creador del juego", "Criador do jogo" },
                ["credits_dev"] = new[] { "Development", "Développement", "Entwicklung", "Sviluppo", "Desarrollo", "Desenvolvimento" },
                ["credits_art"] = new[] { "Art & 3D Direction", "Graphismes & 3D", "Grafik & 3D", "Grafica & 3D", "Gráficos y 3D", "Gráficos e 3D" },
                ["credits_music"] = new[] { "Music & Sound", "Musiques & Son", "Musik & Sound", "Musica e Suono", "Música y Sonido", "Música e Som" },
                ["credits_thanks"] = new[] { "Special Thanks", "Remerciements", "Besonderer Dank", "Ringraziamenti", "Agradecimientos", "Agradecimentos" },
                ["btn_close"] = new[] { "CLOSE", "FERMER", "SCHLIESSEN", "CHIUDI", "CERRAR", "FECHAR" },
                ["btn_back"] = new[] { "BACK TO MENU", "RETOUR AU MENU", "ZURÜCK ZUM MENÜ", "TORNA AL MENU", "VOLVER AL MENÚ", "VOLTAR AO MENU" },
                ["btn_recenter"] = new[] { "RECENTER", "RECENTRER", "ZENTRIEREN", "RICENTRA", "RECENTRAR", "RECENTRALIZAR" },
                ["btn_fire"] = new[] { "FIRE", "TIRER", "FEUERN", "SPARA", "DISPARAR", "ATIRAR" },
                ["btn_reload"] = new[] { "RELOAD", "RECHARGER", "NACHLADEN", "RICARICA", "RECARGAR", "RECARREGAR" },
                ["btn_retry"] = new[] { "RETRY", "RECOMMENCER", "ERNEUT VERSUCHEN", "RIPROVA", "REINTENTAR", "TENTAR NOVAMENTE" },
                ["gameover_title"] = new[] { "YOU DIED", "VOUS ÊTES MORT", "DU BIST GESTORBEN", "SEI MORTO", "HAS MUERTO", "VOCÊ MORREU" },
                ["gameover_body"] = new[]
                {
                    "The outlaws got the best of you this time.",
                    "Les hors-la-loi ont eu raison de vous cette fois.",
                    "Die Gesetzlosen waren diesmal schneller.",
                    "I fuorilegge hanno avuto la meglio questa volta.",
                    "Los forajidos fueron más rápidos esta vez.",
                    "Os fora da lei levaram a melhor desta vez."
                },
                ["placeholder_title"] = new[]
                {
                    "PHASE 2 — WESTERN SHOOTER",
                    "PHASE 2 — SYSTÈME DE JEU",
                    "PHASE 2 — GAMEPLAY-SYSTEM",
                    "FASE 2 — SISTEMA DI GIOCO",
                    "FASE 2 — SISTEMA DE JUEGO",
                    "FASE 2 — SISTEMA DE JOGO"
                },
                ["placeholder_body"] = new[]
                {
                    "Scene navigation is ready.\n\nThe 180° gyroscope shooting gameplay, automatic trail progression, stop zones, and weapons will be implemented in Phase 2.",
                    "La navigation entre les scènes est opérationnelle.\n\nLe gameplay de tir gyroscopique à 180°, l'avancée automatique, les zones d'arrêt et les armes seront développés lors de la Phase 2.",
                    "Die Szenennavigation funktioniert.\n\nDas 180°-Gyroskop-Gameplay, die automatische Bewegung, Stoppzonen und Waffen folgen in Phase 2.",
                    "La navigazione tra le scene è attiva.\n\nIl gameplay con giroscopio a 180°, il movimento automatico, le zone di sosta e le armi arriveranno nella Fase 2.",
                    "La navegación entre escenas funciona correctamente.\n\nEl sistema de disparo giroscópico a 180°, avance automático, zonas de parada y armas se desarrollarán en la Fase 2.",
                    "A navegação entre cenas está pronta.\n\nO gameplay de tiro com giroscópio 180°, avanço automático, zonas de parada e armas serão desenvolvidos na Fase 2."
                }
            };

            foreach (var kv in translations)
            {
                for (int i = 0; i < codes.Length; i++)
                {
                    StringTable table = collection.GetTable(locales[codes[i]].Identifier) as StringTable;
                    if (table == null) continue;
                    StringTableEntry entry = table.GetEntry(kv.Key) ?? table.AddEntry(kv.Key, kv.Value[i]);
                    entry.Value = kv.Value[i];
                    EditorUtility.SetDirty(table);
                }
            }

            EditorUtility.SetDirty(collection.SharedData);
            EditorUtility.SetDirty(locSettings);
            AssetDatabase.SaveAssets();
        }

        // =========================================================================
        // 3. PREFABS (GAME MANAGER + REALISTIC TUMBLEWEED)
        // =========================================================================
        private static GameObject BuildGameManagerPrefab(GameSettingsSO settings)
        {
            string path = PrefabsDir + "/GameManager.prefab";
            var go = new GameObject("GameManager");
            var gm = go.AddComponent<GameManager>();
            SerializedObject so = new SerializedObject(gm);
            so.FindProperty("gameSettings").objectReferenceValue = settings;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static TumbleweedController BuildTumbleweedPrefab()
        {
            string meshPath = EnvArtDir + "/Tumbleweed_Mesh.asset";
            Mesh mesh = CreateTumbleweedMesh();
            SaveMeshAsset(mesh, meshPath);

            Texture2D twTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/Tumbleweed_Alpha.png");
            Material twMat = CreateUrpLitMaterial(
                MaterialsDir + "/Mat_Tumbleweed.mat",
                twTex,
                null,
                new Color(0.95f, 0.88f, 0.74f, 1f),
                smoothness: 0.08f,
                alphaClip: true,
                doubleSided: true
            );

            var root = new GameObject("Tumbleweed");
            var controller = root.AddComponent<TumbleweedController>();

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var mf = visual.AddComponent<MeshFilter>();
            mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            var mr = visual.AddComponent<MeshRenderer>();
            mr.sharedMaterial = twMat;
            mr.shadowCastingMode = ShadowCastingMode.On;

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("visualMeshRoot").objectReferenceValue = visual.transform;
            so.FindProperty("baseRadius").floatValue = 0.44f;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabsDir + "/Tumbleweed.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab.GetComponent<TumbleweedController>();
        }

        private static Mesh CreateTumbleweedMesh()
        {
            // Multi-plane intersecting spherical twig volume (8 angled planes) for convincing 3D silhouette from every angle
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            float r = 0.46f;
            Quaternion[] rots =
            {
                Quaternion.Euler(0, 0, 0),
                Quaternion.Euler(0, 45, 0),
                Quaternion.Euler(0, 90, 0),
                Quaternion.Euler(0, 135, 0),
                Quaternion.Euler(55, 20, 15),
                Quaternion.Euler(-55, 70, -15),
                Quaternion.Euler(35, 115, 45),
                Quaternion.Euler(-35, 160, -45)
            };

            foreach (Quaternion q in rots)
            {
                int baseIdx = verts.Count;
                Vector3 p0 = q * new Vector3(-r, -r, 0);
                Vector3 p1 = q * new Vector3(r, -r, 0);
                Vector3 p2 = q * new Vector3(r, r, 0);
                Vector3 p3 = q * new Vector3(-r, r, 0);
                Vector3 n = q * Vector3.forward;

                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);

                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
            }

            var mesh = new Mesh { name = "Tumbleweed_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================
        // 4. SCENE 00: INTRO CINEMATIC (HackOeil.mp4)
        // =========================================================================
        private static void BuildIntroScene(TMP_FontAsset font, GameObject gameManagerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PrefabUtility.InstantiatePrefab(gameManagerPrefab);
            CreateEventSystem();

            // Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            // Canvas
            Canvas canvas = CreateScreenCanvas("IntroCanvas");

            // Fullscreen Video RawImage with AspectRatioFitter
            var videoGo = new GameObject("VideoSurface");
            videoGo.transform.SetParent(canvas.transform, false);
            var rawImg = videoGo.AddComponent<RawImage>();
            rawImg.color = Color.black;
            StretchFull(videoGo.GetComponent<RectTransform>());
            var fitter = videoGo.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;

            // Safe area container for Skip Button
            var safeGo = new GameObject("SafeArea");
            safeGo.transform.SetParent(canvas.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>());
            safeGo.AddComponent<SafeAreaFitter>();

            Sprite btnNorm = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonNormal.png");
            Sprite btnHover = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonHover.png");

            GameObject skipBtnGo = CreateWesternButton(
                safeGo.transform,
                "SkipButton",
                "intro_skip",
                "PASSER",
                font,
                btnNorm,
                btnHover,
                new Vector2(210, 56),
                22
            );
            var skipRt = skipBtnGo.GetComponent<RectTransform>();
            skipRt.anchorMin = new Vector2(1, 0);
            skipRt.anchorMax = new Vector2(1, 0);
            skipRt.pivot = new Vector2(1, 0);
            skipRt.anchoredPosition = new Vector2(-42, 34);
            var skipCg = skipBtnGo.AddComponent<CanvasGroup>();
            skipCg.alpha = 0f;

            // Fade overlay for seamless transition to Main Menu
            var fadeGo = new GameObject("TransitionFade");
            fadeGo.transform.SetParent(canvas.transform, false);
            var fadeImg = fadeGo.AddComponent<Image>();
            fadeImg.color = new Color(0.05f, 0.03f, 0.02f, 1f);
            fadeImg.raycastTarget = false;
            StretchFull(fadeGo.GetComponent<RectTransform>());
            var fadeCg = fadeGo.AddComponent<CanvasGroup>();
            fadeCg.alpha = 0f;

            // IntroVideoController
            var ctrlGo = new GameObject("IntroVideoController");
            var ctrl = ctrlGo.AddComponent<IntroVideoController>();
            VideoClip clip = AssetDatabase.LoadAssetAtPath<VideoClip>(ProjectRoot + "/Video/HackOeil.mp4");

            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("introClip").objectReferenceValue = clip;
            so.FindProperty("videoSurface").objectReferenceValue = rawImg;
            so.FindProperty("skipButtonGroup").objectReferenceValue = skipCg;
            so.FindProperty("skipButton").objectReferenceValue = skipBtnGo.GetComponent<Button>();
            so.FindProperty("fadeOverlayGroup").objectReferenceValue = fadeCg;
            so.FindProperty("nextSceneName").stringValue = "01_MainMenu";
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenesDir + "/00_Intro.unity");
        }

        private static void BuildLoadingScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("LoadingCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.04f, 0.03f, 1f);
            camGo.AddComponent<UniversalAdditionalCameraData>();
            EditorSceneManager.SaveScene(scene, ScenesDir + "/00_Loading.unity");
        }

        // =========================================================================
        // 5. SCENE 01: REALISTIC 3D WESTERN MAIN MENU
        // =========================================================================
        private static void BuildMainMenuScene(
            TMP_FontAsset font,
            GameObject gameManagerPrefab,
            TumbleweedController tumbleweedPrefab,
            CreditsDataSO creditsData)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PrefabUtility.InstantiatePrefab(gameManagerPrefab);
            CreateEventSystem();

            // --- 1. WESTERN GOLDEN-HOUR SKYBOX & ATMOSPHERE ---
            Material skyMat = CreateWesternSkyMaterial();
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.43f, 0.44f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.46f, 0.30f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.21f, 0.14f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.94f, 0.72f, 0.48f, 1f);
            RenderSettings.fogDensity = 0.0028f;

            // --- 2. LOW-ANGLE GOLDEN SUN DIRECTIONAL LIGHT (MATCHING EXEMPLE_DECOR.JPG) ---
            var sunGo = new GameObject("WesternSunsetSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.82f, 0.56f, 1f);
            sun.intensity = 2.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            // Warm late-afternoon sun raking from front-left across the valley and lighting mountain slopes
            sunGo.transform.rotation = Quaternion.Euler(15.5f, 114f, 0f);
            RenderSettings.sun = sun;

            // Subtle warm fill light from opposite sky bounce so shadows stay rich, never pitch black
            var bounceGo = new GameObject("DesertSkyBounceLight");
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.52f, 0.62f, 0.80f, 1f);
            bounce.intensity = 0.32f;
            bounce.shadows = LightShadows.None;
            bounceGo.transform.rotation = Quaternion.Euler(35f, -45f, 0f);

            // --- 3. CINEMATIC WESTERN CAMERA + POST-PROCESSING ---
            var camRigGo = new GameObject("WesternCameraRig");
            camRigGo.transform.position = new Vector3(0f, 2.25f, -4.5f);
            camRigGo.transform.rotation = Quaternion.Euler(-2.8f, 0f, 0f);
            camRigGo.AddComponent<WesternMenuCameraRig>();

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(camRigGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 46f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 700f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            BuildWesternPostProcessingVolume();

            // --- 4. SCULPTED DESERT TERRAIN WITH DUSTY TRAIL ---
            var envRoot = new GameObject("WesternEnvironment");
            Terrain terrain = BuildWesternDesertTerrain(envRoot.transform);

            // --- 5. MULTI-LAYERED ROCKY WESTERN MOUNTAIN RANGES ---
            BuildWesternMountainRanges(envRoot.transform);

            // --- 6. FOREGROUND ROCKS, DRY SAGEBRUSH, WESTERN TOWN, HORSE, CACTI, CLOUDS & GOLDEN DUST ---
            BuildDesertRocksAndVegetation(envRoot.transform, terrain);
            BuildWesternTownAndCacti(envRoot.transform, terrain);
            BuildWesternHorseInMenu(envRoot.transform, terrain);
            BuildVolumetricCloudLayers(envRoot.transform);
            BuildDesertDustParticles(envRoot.transform);

            // --- 7. POOLED TUMBLEWEED SPAWNER (60-90 SECONDS) ---
            var spawnerGo = new GameObject("TumbleweedSpawner");
            spawnerGo.transform.SetParent(envRoot.transform, false);
            var spawner = spawnerGo.AddComponent<TumbleweedSpawner>();
            SerializedObject spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("tumbleweedPrefab").objectReferenceValue = tumbleweedPrefab;
            spawnerSo.FindProperty("desertTerrain").objectReferenceValue = terrain;
            spawnerSo.FindProperty("minIntervalSeconds").floatValue = 60f;
            spawnerSo.FindProperty("maxIntervalSeconds").floatValue = 90f;
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();

            // --- 8. WESTERN MAIN MENU UI ---
            BuildMainMenuUI(font, creditsData);

            EditorSceneManager.SaveScene(scene, ScenesDir + "/01_MainMenu.unity");
        }

        private static Material CreateWesternSkyMaterial()
        {
            string path = MaterialsDir + "/Mat_WesternGoldenSky.mat";
            Shader shader = Shader.Find("Dustland/WesternGoldenSky");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            // Direction pointing toward the sun in the sky (opposite of light travel direction)
            Vector3 sunDir = new Vector3(-0.70f, 0.17f, 0.69f).normalized;
            mat.SetVector("_SunDirection", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            mat.SetColor("_ZenithColor", new Color(0.14f, 0.34f, 0.58f, 1f));
            mat.SetColor("_MidSkyColor", new Color(0.56f, 0.62f, 0.68f, 1f));
            mat.SetColor("_HorizonColor", new Color(0.96f, 0.69f, 0.40f, 1f));
            mat.SetColor("_GroundHazeColor", new Color(0.52f, 0.34f, 0.21f, 1f));
            mat.SetColor("_SunColor", new Color(1.0f, 0.95f, 0.78f, 1f));
            mat.SetColor("_SunHaloColor", new Color(1.0f, 0.67f, 0.30f, 1f));
            mat.SetFloat("_SunSize", 0.025f);
            mat.SetFloat("_SunHaloPower", 7.5f);
            mat.SetFloat("_SunHaloIntensity", 1.15f);
            mat.SetFloat("_CloudCoverage", 0.40f);
            mat.SetFloat("_CloudSpeed", 0.006f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildWesternPostProcessingVolume()
        {
            string profilePath = SettingsDir + "/WesternPostProcessProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet(out Tonemapping tone))
                tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet(out Bloom bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.26f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.68f;

            if (!profile.TryGet(out ColorAdjustments colorAdj))
                colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 10f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 6f;

            if (!profile.TryGet(out Vignette vignette))
                vignette = profile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.24f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;

            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.profile = profile;
        }

        private static Terrain BuildWesternDesertTerrain(Transform parent)
        {
            string dataPath = EnvArtDir + "/WesternDesertTerrainData.asset";
            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, dataPath);
            }

            int res = 257;
            data.heightmapResolution = res;
            data.size = new Vector3(260f, 18f, 260f);

            float[,] heights = new float[res, res];
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float nx = (x / (float)(res - 1)) * 2f - 1f; // -1..1
                    float nz = (z / (float)(res - 1));           // 0..1

                    // Wide flat-ish dusty Western road along center (|nx| < 0.075), gently rising desert banks on sides
                    float roadDist = Mathf.Abs(nx);
                    float roadMask = Mathf.SmoothStep(0.045f, 0.16f, roadDist);

                    float broadRolling = Mathf.PerlinNoise(x * 0.025f + 3.1f, z * 0.025f + 7.4f);
                    float mediumDunes = Mathf.PerlinNoise(x * 0.085f + 19.2f, z * 0.085f + 11.8f);
                    float fineGrit = Mathf.PerlinNoise(x * 0.28f + 41.0f, z * 0.28f + 23.0f);

                    // Subtle side embankments framing the valley floor (leaving space for future buildings)
                    float sideRise = Mathf.Pow(Mathf.Clamp01(roadDist - 0.14f), 1.65f) * 0.42f;
                    float h = 0.05f
                        + roadMask * (broadRolling * 0.12f + mediumDunes * 0.04f + sideRise)
                        + fineGrit * 0.012f;

                    // Keep the central trail slightly recessed like worn wagon ruts
                    h -= (1f - roadMask) * 0.014f;
                    heights[z, x] = Mathf.Clamp01(h);
                }
            }
            data.SetHeights(0, 0, heights);

            // Terrain Layers: Sand + Dusty Wagon Trail
            TerrainLayer sandLayer = CreateTerrainLayer(
                EnvArtDir + "/Layer_DesertSand.terrainlayer",
                TexturesDir + "/DesertSand_Albedo.png",
                TexturesDir + "/DesertSand_Normal.png",
                new Vector2(8f, 8f)
            );
            TerrainLayer trailLayer = CreateTerrainLayer(
                EnvArtDir + "/Layer_DesertTrail.terrainlayer",
                TexturesDir + "/DesertTrail_Albedo.png",
                TexturesDir + "/DesertTrail_Normal.png",
                new Vector2(10f, 10f)
            );
            data.terrainLayers = new[] { sandLayer, trailLayer };

            // Paint the central dusty trail smoothly onto the alphamap
            int alphaRes = 256;
            data.alphamapResolution = alphaRes;
            float[,,] splat = new float[alphaRes, alphaRes, 2];
            for (int z = 0; z < alphaRes; z++)
            {
                for (int x = 0; x < alphaRes; x++)
                {
                    float nx = (x / (float)(alphaRes - 1)) * 2f - 1f;
                    float warp = (Mathf.PerlinNoise(x * 0.05f, z * 0.05f) - 0.5f) * 0.025f;
                    float dist = Mathf.Abs(nx + warp);
                    float trailWeight = 1f - Mathf.SmoothStep(0.035f, 0.085f, dist);
                    splat[z, x, 0] = 1f - trailWeight;
                    splat[z, x, 1] = trailWeight;
                }
            }
            data.SetAlphamaps(0, 0, splat);
            EditorUtility.SetDirty(data);

            GameObject terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "WesternDesertTerrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(-130f, -0.85f, -35f);
            Terrain terrain = terrainGo.GetComponent<Terrain>();
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 400f;
            terrain.shadowCastingMode = ShadowCastingMode.TwoSided;

            return terrain;
        }

        private static TerrainLayer CreateTerrainLayer(string assetPath, string albedoPath, string normalPath, Vector2 tileSize)
        {
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(assetPath);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, assetPath);
            }
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            layer.normalScale = 1.15f;
            layer.tileSize = tileSize;
            layer.smoothness = 0.05f;
            layer.metallic = 0.0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void BuildWesternMountainRanges(Transform parent, float zOffset = 0f)
        {
            var mountainsRoot = new GameObject("WesternMountainRanges");
            mountainsRoot.transform.SetParent(parent, false);

            Texture2D rockAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/WesternRock_Albedo.png");
            Texture2D rockNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/WesternRock_Normal.png");

            Material nearRockMat = CreateUrpLitMaterial(
                MaterialsDir + "/Mat_MountainNear.mat",
                rockAlbedo,
                rockNormal,
                new Color(0.95f, 0.78f, 0.62f, 1f),
                smoothness: 0.06f,
                tiling: new Vector2(14f, 6f)
            );
            Material midRockMat = CreateUrpLitMaterial(
                MaterialsDir + "/Mat_MountainMid.mat",
                rockAlbedo,
                rockNormal,
                new Color(0.92f, 0.72f, 0.56f, 1f),
                smoothness: 0.04f,
                tiling: new Vector2(18f, 7f)
            );
            Material farRockMat = CreateUrpLitMaterial(
                MaterialsDir + "/Mat_MountainFar.mat",
                rockAlbedo,
                rockNormal,
                new Color(0.86f, 0.68f, 0.54f, 1f),
                smoothness: 0.02f,
                tiling: new Vector2(22f, 8f)
            );

            // Plane 1 (Near-Right & Near-Left rocky foothills framing the wide sunlit golden valley, matching exemple_decor.jpg)
            CreateMountainRangeObject(
                mountainsRoot.transform,
                "Foothills_NearRight",
                EnvArtDir + "/Mesh_FoothillsNearRight.asset",
                width: 195f, depth: 80f, maxHeight: 38f,
                pos: new Vector3(96f, -2.5f, 165f + zOffset),
                rotY: -14f, seed: 14.3f, mat: nearRockMat
            );
            CreateMountainRangeObject(
                mountainsRoot.transform,
                "Foothills_NearLeft",
                EnvArtDir + "/Mesh_FoothillsNearLeft.asset",
                width: 185f, depth: 75f, maxHeight: 30f,
                pos: new Vector3(-115f, -2.5f, 175f + zOffset),
                rotY: 14f, seed: 29.7f, mat: nearRockMat
            );

            // Plane 2 (Grand Western Sierra Mountain Wall across the horizon with dramatic sky above)
            CreateMountainRangeObject(
                mountainsRoot.transform,
                "SierraRange_MidBackdrop",
                EnvArtDir + "/Mesh_SierraMid.asset",
                width: 520f, depth: 125f, maxHeight: 62f,
                pos: new Vector3(-8f, -3.5f, 265f + zOffset),
                rotY: 0f, seed: 52.1f, mat: midRockMat
            );

            // Plane 3 (Distant atmospheric hazy peaks behind the main sierra)
            CreateMountainRangeObject(
                mountainsRoot.transform,
                "DistantPeaks_FarHorizon",
                EnvArtDir + "/Mesh_PeaksFar.asset",
                width: 680f, depth: 155f, maxHeight: 84f,
                pos: new Vector3(26f, -5f, 365f + zOffset),
                rotY: 4f, seed: 88.6f, mat: farRockMat
            );
        }

        private static void CreateMountainRangeObject(
            Transform parent, string objName, string meshPath,
            float width, float depth, float maxHeight,
            Vector3 pos, float rotY, float seed, Material mat)
        {
            Mesh mesh = GenerateRidgedMountainMesh(objName, 96, 36, width, depth, maxHeight, seed);
            SaveMeshAsset(mesh, meshPath);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            go.isStatic = true;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        private static Mesh GenerateRidgedMountainMesh(
            string name, int segX, int segZ, float width, float depth, float maxHeight, float seed)
        {
            int vertCount = (segX + 1) * (segZ + 1);
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[segX * segZ * 6];

            for (int z = 0; z <= segZ; z++)
            {
                float vz = z / (float)segZ; // 0..1
                // Clamp Sin to >= 0 so float imprecision at PI never yields NaN in Pow()
                float depthEnvelope = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(vz * Mathf.PI)), 0.72f);

                for (int x = 0; x <= segX; x++)
                {
                    float vx = x / (float)segX; // 0..1
                    float edgeFade = Mathf.Pow(Mathf.Clamp01(Mathf.Max(0f, Mathf.Sin(vx * Mathf.PI)) * 1.18f), 0.52f);

                    // Multi-octave ridged multifractal noise for realistic eroded American West mountains
                    float ridge = 0.22f;
                    float amp = 0.56f;
                    float freq = 2.4f;
                    for (int o = 0; o < 5; o++)
                    {
                        float n = Mathf.PerlinNoise(vx * freq + seed + o * 13.7f, vz * freq * 0.7f + seed * 0.5f + o * 7.1f);
                        float r = 1f - Mathf.Abs(n * 2f - 1f);
                        ridge += (r * r) * amp;
                        freq *= 2.12f;
                        amp *= 0.48f;
                    }

                    // Slight mesa/plateau stepping on high peaks
                    float y = ridge * maxHeight * depthEnvelope * edgeFade;
                    if (y > maxHeight * 0.80f)
                    {
                        y = Mathf.Lerp(y, maxHeight * 0.82f, 0.30f);
                    }

                    int idx = z * (segX + 1) + x;
                    verts[idx] = new Vector3((vx - 0.5f) * width, y, (vz - 0.5f) * depth);
                    uvs[idx] = new Vector2(vx, vz);
                }
            }

            int t = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = z * (segX + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + (segX + 1);
                    int i3 = i2 + 1;

                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildDesertRocksAndVegetation(Transform parent, Terrain terrain)
        {
            var propsRoot = new GameObject("DesertPropsAndVegetation");
            propsRoot.transform.SetParent(parent, false);

            // 1. Deformed Rock Mesh
            string rockMeshPath = EnvArtDir + "/Mesh_DesertRock.asset";
            Mesh rockMesh = GenerateDesertRockMesh();
            SaveMeshAsset(rockMesh, rockMeshPath);
            Mesh savedRockMesh = AssetDatabase.LoadAssetAtPath<Mesh>(rockMeshPath);

            Texture2D rockAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/WesternRock_Albedo.png");
            Texture2D rockNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/WesternRock_Normal.png");
            Material rockMat = CreateUrpLitMaterial(
                MaterialsDir + "/Mat_DesertBoulder.mat",
                rockAlbedo,
                rockNormal,
                new Color(0.92f, 0.78f, 0.62f, 1f),
                smoothness: 0.08f,
                tiling: new Vector2(2f, 2f)
            );

            // 2. Crossed Sagebrush Bush Mesh
            string bushMeshPath = EnvArtDir + "/Mesh_Sagebrush.asset";
            Mesh bushMesh = GenerateCrossedBushMesh();
            SaveMeshAsset(bushMesh, bushMeshPath);
            Mesh savedBushMesh = AssetDatabase.LoadAssetAtPath<Mesh>(bushMeshPath);

            Texture2D bushTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/Sagebrush_Alpha.png");
            Material bushMat = CreateUrpLitMaterial(
                MaterialsDir + "/Mat_Sagebrush.mat",
                bushTex,
                null,
                new Color(0.56f, 0.45f, 0.30f, 1f),
                smoothness: 0.02f,
                alphaClip: true,
                doubleSided: true
            );

            System.Random rng = new System.Random(1885);

            // Scatter rocks along both sides of the early desert trail ONLY (kept sparse past z=42 so end of level is clean!)
            for (int i = 0; i < 38; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float z = Mathf.Lerp(2f, 44f, (float)rng.NextDouble());
                float x = side * Mathf.Lerp(5.8f, 36f, (float)rng.NextDouble());
                float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;

                var rockGo = new GameObject($"DesertRock_{i:00}");
                rockGo.transform.SetParent(propsRoot.transform, false);
                float sx = Mathf.Lerp(0.18f, 0.95f, (float)rng.NextDouble());
                float sy = sx * Mathf.Lerp(0.45f, 0.80f, (float)rng.NextDouble());
                float sz = sx * Mathf.Lerp(0.75f, 1.25f, (float)rng.NextDouble());
                rockGo.transform.position = new Vector3(x, y + sy * 0.25f, z);
                rockGo.transform.rotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 25f,
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 25f
                );
                rockGo.transform.localScale = new Vector3(sx, sy, sz);
                rockGo.isStatic = true;

                rockGo.AddComponent<MeshFilter>().sharedMesh = savedRockMesh;
                var mr = rockGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = rockMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }

            // Scatter dry sagebrush & scrub tufts along outer desert shoulders (avoiding curved ranch road)
            for (int i = 0; i < 42; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float z = Mathf.Lerp(3f, 46f, (float)rng.NextDouble());
                float x = side * Mathf.Lerp(6.2f, 40f, (float)rng.NextDouble());
                float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;

                var bushGo = new GameObject($"Sagebrush_{i:00}");
                bushGo.transform.SetParent(propsRoot.transform, false);
                float s = Mathf.Lerp(0.55f, 1.55f, (float)rng.NextDouble());
                bushGo.transform.position = new Vector3(x, y - 0.05f, z);
                bushGo.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                bushGo.transform.localScale = new Vector3(s * 1.15f, s * 0.92f, s * 1.15f);
                bushGo.isStatic = true;

                bushGo.AddComponent<MeshFilter>().sharedMesh = savedBushMesh;
                var mr = bushGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = bushMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        private static Mesh GenerateDesertRockMesh()
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh src = temp.GetComponent<MeshFilter>().sharedMesh;
            Mesh rock = UnityEngine.Object.Instantiate(src);
            rock.name = "Mesh_DesertRock";
            UnityEngine.Object.DestroyImmediate(temp);

            Vector3[] verts = rock.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                float n1 = Mathf.PerlinNoise(v.x * 2.4f + 4.2f, v.z * 2.4f + 1.9f);
                float n2 = Mathf.PerlinNoise(v.y * 3.1f + 9.1f, v.x * 2.7f + 5.3f);
                float disp = 0.72f + n1 * 0.36f + n2 * 0.22f;
                // Slightly flatten underside & angular top
                if (v.y < 0f) v.y *= 0.65f;
                verts[i] = v * disp;
            }
            rock.vertices = verts;
            rock.RecalculateNormals();
            rock.RecalculateTangents();
            rock.RecalculateBounds();
            return rock;
        }

        private static Mesh GenerateCrossedBushMesh()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            float halfW = 0.65f;
            float h = 1.05f;
            float[] angles = { 0f, 60f, 120f };

            foreach (float ang in angles)
            {
                Quaternion q = Quaternion.Euler(0f, ang, 0f);
                int b = verts.Count;
                verts.Add(q * new Vector3(-halfW, 0f, 0f));
                verts.Add(q * new Vector3(halfW, 0f, 0f));
                verts.Add(q * new Vector3(halfW, h, 0f));
                verts.Add(q * new Vector3(-halfW, h, 0f));

                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(0, 1));

                Vector3 upNorm = Vector3.up;
                normals.Add(upNorm); normals.Add(upNorm); normals.Add(upNorm); normals.Add(upNorm);

                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }

            var mesh = new Mesh { name = "Mesh_Sagebrush" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildWesternHorseInMenu(Transform parent, Terrain terrain)
        {
            string horseDir = ProjectRoot + "/Art/Characters/Cheval_1";
            GameObject horseModel = AssetDatabase.LoadAssetAtPath<GameObject>(horseDir + "/cheval_1.obj");
            if (horseModel == null)
            {
                Debug.LogWarning("[DustlandProjectBuilder] cheval_1.obj not found; skipping horse placement.");
                return;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(horseDir + "/Cheval_1_Albedo.png");
            Shader horseShader = Shader.Find("Dustland/WesternHorseAnimated");
            string matPath = MaterialsDir + "/Mat_Cheval_1.mat";
            Material horseMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (horseMat == null)
            {
                horseMat = new Material(horseShader != null ? horseShader : Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(horseMat, matPath);
            }
            else if (horseShader != null)
            {
                horseMat.shader = horseShader;
            }

            horseMat.SetTexture("_BaseMap", albedo);
            horseMat.SetColor("_BaseColor", Color.white);
            horseMat.SetVector("_NeckPivot", new Vector4(0.0f, 1.04f, 0.30f, 0.0f));
            horseMat.SetFloat("_HeadPitchRad", 0.0f);
            horseMat.SetFloat("_HeadYawRad", 0.0f);
            horseMat.SetFloat("_HeadRollRad", 0.0f);
            EditorUtility.SetDirty(horseMat);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(horseModel);
            instance.name = "WesternHorse_Cheval1";
            instance.transform.SetParent(parent, false);

            // Place horse naturally near the Saloon on the right-midground of the dusty desert trail
            float hx = 3.55f;
            float hz = 5.6f;
            float hy = terrain.SampleHeight(new Vector3(hx, 0f, hz)) + terrain.transform.position.y;
            instance.transform.position = new Vector3(hx, hy - 0.02f, hz);
            instance.transform.rotation = Quaternion.Euler(0f, -128f, 0f);
            instance.transform.localScale = Vector3.one * 1.18f;

            MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>();
            foreach (MeshRenderer mr in renderers)
            {
                mr.sharedMaterial = horseMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }

            // Attach ambient upright idle + 30-45s random fly-swatting head-shake controller (no grazing / no grass tuft)
            var horseCtrl = instance.AddComponent<WesternHorseAmbientController>();
            SerializedObject hso = new SerializedObject(horseCtrl);
            SerializedProperty rendProp = hso.FindProperty("horseRenderers");
            rendProp.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++)
            {
                rendProp.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            }
            hso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildWesternTownAndCacti(Transform parent, Terrain terrain)
        {
            var townRoot = new GameObject("WesternTownAndCacti");
            townRoot.transform.SetParent(parent, false);

            string bRoot = ProjectRoot + "/Art/Props/Buildings";

            // 1. Saloon — QEM hole-free mesh angled three-quarter so its front entrance & porch are clearly visible
            PlaceImportedProp(
                townRoot.transform, terrain, "Saloon",
                bRoot + "/Saloon/Saloon.obj",
                bRoot + "/Saloon/Saloon_Albedo.png",
                bRoot + "/Saloon/Saloon_Normal.png",
                MaterialsDir + "/Mat_Saloon.mat",
                x: 12.6f, z: 18.0f, rotY: -138f, scale: 15.2f, ySink: 0.12f,
                doubleSided: true
            );

            // 2. General Store — right side further down Main Street
            PlaceImportedProp(
                townRoot.transform, terrain, "GeneralStore",
                bRoot + "/GeneralStore/GeneralStore.obj",
                bRoot + "/GeneralStore/GeneralStore_Albedo.png",
                bRoot + "/GeneralStore/GeneralStore_Normal.png",
                MaterialsDir + "/Mat_GeneralStore.mat",
                x: 14.5f, z: 36.5f, rotY: -90f, scale: 14.8f, ySink: 0.12f
            );

            // 3. WesternBuilding4 — left midground framing Main Street
            PlaceImportedProp(
                townRoot.transform, terrain, "WesternBuilding4",
                bRoot + "/WesternBuilding4/WesternBuilding4.obj",
                bRoot + "/WesternBuilding4/WesternBuilding4_Albedo.png",
                bRoot + "/WesternBuilding4/WesternBuilding4_Normal.png",
                MaterialsDir + "/Mat_WesternBuilding4.mat",
                x: -14.5f, z: 22.0f, rotY: 90f, scale: 17.5f, ySink: 0.12f
            );

            // 4. Grange — left side further down toward the foothills
            PlaceImportedProp(
                townRoot.transform, terrain, "Grange",
                bRoot + "/Grange/Grange.obj",
                bRoot + "/Grange/Grange_Albedo.png",
                null,
                MaterialsDir + "/Mat_Grange.mat",
                x: -15.8f, z: 43.0f, rotY: 85f, scale: 15.0f, ySink: 0.15f
            );

            // 5. Desert Cacti (Cactus_1) — kept out in the open desert outskirts, NEVER inside the Main Street alley!
            string cRoot = ProjectRoot + "/Art/Props/Cactus_1";
            (float x, float z, float rotY, float scale)[] cactusPlacements =
            {
                (-24.5f, 12.0f, 24f, 3.1f),
                ( 26.5f, 28.0f, -35f, 3.3f)
            };

            for (int i = 0; i < cactusPlacements.Length; i++)
            {
                var cp = cactusPlacements[i];
                PlaceImportedProp(
                    townRoot.transform, terrain, $"Cactus_{i:00}",
                    cRoot + "/Cactus_1.obj",
                    cRoot + "/Cactus_1_Albedo.png",
                    cRoot + "/Cactus_1_Normal.png",
                    MaterialsDir + "/Mat_Cactus_1.mat",
                    x: cp.x, z: cp.z, rotY: cp.rotY, scale: cp.scale, ySink: 0.06f
                );
            }

            // 6. Iconic Western Street Dressing shared by Main Menu & Level 1 (clean Main Street — no left boardwalk or alley trees!)
            string tpRoot = ProjectRoot + "/Art/Props/TownProps";
            PlaceImportedProp(townRoot.transform, terrain, "Windmill_Skyline", tpRoot + "/Eolienne/Eolienne.obj", tpRoot + "/Eolienne/Eolienne_Albedo.png", null, MaterialsDir + "/Mat_Eolienne.mat", 24.5f, 44.0f, -28f, 16.5f, 0.10f);
            PlaceImportedProp(townRoot.transform, terrain, "HitchingPost_Saloon", tpRoot + "/HitchingPost/HitchingPost.obj", tpRoot + "/HitchingPost/HitchingPost_Albedo.png", null, MaterialsDir + "/Mat_HitchingPost.mat", 6.2f, 15.6f, -90f, 2.65f, 0.04f);
            PlaceImportedProp(townRoot.transform, terrain, "Abreuvoir_Saloon", tpRoot + "/Abreuvoir/Abreuvoir.obj", tpRoot + "/Abreuvoir/Abreuvoir_Albedo.png", null, MaterialsDir + "/Mat_Abreuvoir.mat", 6.8f, 18.8f, -88f, 2.35f, 0.04f);
            PlaceImportedProp(townRoot.transform, terrain, "Trottoir_Saloon", tpRoot + "/TrottoirBois/TrottoirBois.obj", tpRoot + "/TrottoirBois/TrottoirBois_Albedo.png", null, MaterialsDir + "/Mat_TrottoirBois.mat", 7.8f, 17.5f, -90f, 7.2f, 0.03f);
            PlaceImportedProp(townRoot.transform, terrain, "Trottoir_Store", tpRoot + "/TrottoirBois/TrottoirBois.obj", tpRoot + "/TrottoirBois/TrottoirBois_Albedo.png", null, MaterialsDir + "/Mat_TrottoirBois.mat", 8.2f, 36.2f, -90f, 7.2f, 0.03f);
            PlaceImportedProp(townRoot.transform, terrain, "Lanterne_Saloon", tpRoot + "/Lanterne/Lanterne.obj", tpRoot + "/Lanterne/Lanterne_Albedo.png", null, MaterialsDir + "/Mat_Lanterne.mat", 7.4f, 14.8f, 0f, 1.35f, 0.0f);
            PlaceImportedProp(townRoot.transform, terrain, "Lanterne_Left", tpRoot + "/Lanterne/Lanterne.obj", tpRoot + "/Lanterne/Lanterne_Albedo.png", null, MaterialsDir + "/Mat_Lanterne.mat", -7.6f, 19.2f, 180f, 1.35f, 0.0f);
        }

        private static void BuildOverheadStreetRopes(Transform parent, Terrain terrain)
        {
            var ropesRoot = new GameObject("OverheadStreetRopes_3D");
            ropesRoot.transform.SetParent(parent, false);

            Material ropeMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_WesternRope.mat", null, null, new Color(0.42f, 0.31f, 0.19f, 1f), smoothness: 0.04f);

            (Vector3 a, Vector3 b, float sag)[] spans =
            {
                (new Vector3(-11.0f, 4.7f, 18.2f), new Vector3(10.2f, 6.2f, 16.8f), 1.05f),
                (new Vector3(-11.0f, 4.9f, 24.5f), new Vector3(10.5f, 5.8f, 24.8f), 1.15f),
                (new Vector3(-11.2f, 5.6f, 32.0f), new Vector3(10.4f, 6.0f, 33.8f), 1.10f),
                (new Vector3(-11.5f, 6.0f, 39.5f), new Vector3(10.6f, 5.7f, 39.2f), 1.20f)
            };

            for (int i = 0; i < spans.Length; i++)
            {
                float baseY = terrain.SampleHeight((spans[i].a + spans[i].b) * 0.5f) + terrain.transform.position.y;
                Vector3 pA = spans[i].a + Vector3.up * baseY;
                Vector3 pB = spans[i].b + Vector3.up * baseY;

                Mesh ropeMesh = GenerateCatenaryRopeMesh($"StreetRope_{i:00}", pA, pB, spans[i].sag, radius: 0.042f, lengthSegs: 20, radialSegs: 6);
                string meshPath = EnvArtDir + $"/Mesh_StreetRope_{i:00}.asset";
                SaveMeshAsset(ropeMesh, meshPath);

                var go = new GameObject($"OverheadRope_{i:00}");
                go.transform.SetParent(ropesRoot.transform, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ropeMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        private static Mesh GenerateCatenaryRopeMesh(string name, Vector3 a, Vector3 b, float sag, float radius, int lengthSegs, int radialSegs)
        {
            int vertCount = (lengthSegs + 1) * radialSegs;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            int[] tris = new int[lengthSegs * radialSegs * 6];

            Vector3 dir = (b - a).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            if (side.sqrMagnitude < 0.001f) side = Vector3.right;
            Vector3 up = Vector3.Cross(dir, side).normalized;

            for (int i = 0; i <= lengthSegs; i++)
            {
                float t = i / (float)lengthSegs;
                // Parabolic catenary droop: max sag at t = 0.5
                float droop = 4f * t * (1f - t) * sag;
                Vector3 center = Vector3.Lerp(a, b, t) - Vector3.up * droop;

                for (int r = 0; r < radialSegs; r++)
                {
                    float ang = (r / (float)radialSegs) * Mathf.PI * 2f;
                    Vector3 radial = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                    int idx = i * radialSegs + r;
                    verts[idx] = center + radial * radius;
                    norms[idx] = radial;
                }
            }

            int ti = 0;
            for (int i = 0; i < lengthSegs; i++)
            {
                for (int r = 0; r < radialSegs; r++)
                {
                    int rn = (r + 1) % radialSegs;
                    int i0 = i * radialSegs + r;
                    int i1 = i * radialSegs + rn;
                    int i2 = (i + 1) * radialSegs + r;
                    int i3 = (i + 1) * radialSegs + rn;

                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static GameObject PlaceImportedProp(
            Transform parent, Terrain terrain, string objName,
            string objPath, string albedoPath, string normalPath, string matPath,
            float x, float z, float rotY, float scale, float ySink = 0.05f, bool doubleSided = false)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
            if (model == null)
            {
                Debug.LogWarning($"[DustlandProjectBuilder] Model not found: {objPath}");
                return null;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);

            // Use clean calculated OBJ normals + high-res baked PBR albedo (avoids glTF->OBJ handedness normal artifacts)
            Material mat = CreateUrpLitMaterial(matPath, albedo, null, new Color(0.95f, 0.90f, 0.84f, 1f), smoothness: 0.05f, doubleSided: doubleSided);
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = objName;
            instance.transform.SetParent(parent, false);
            instance.isStatic = true;

            float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
            instance.transform.position = new Vector3(x, y - ySink, z);
            instance.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            instance.transform.localScale = Vector3.one * scale;

            foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>())
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
            return instance;
        }

        private static void BuildVolumetricCloudLayers(Transform parent)
        {
            var cloudRoot = new GameObject("WesternSkyClouds");
            cloudRoot.transform.SetParent(parent, false);

            Texture2D cloudTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/CloudWisp_Alpha.png");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            string matPath = MaterialsDir + "/Mat_WesternCloud.mat";
            Material cloudMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (cloudMat == null)
            {
                cloudMat = new Material(unlitShader);
                AssetDatabase.CreateAsset(cloudMat, matPath);
            }
            cloudMat.SetTexture("_BaseMap", cloudTex);
            cloudMat.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.72f, 0.52f));
            cloudMat.SetFloat("_Surface", 1f); // Transparent
            cloudMat.SetFloat("_Blend", 0f);
            cloudMat.SetFloat("_ZWrite", 0f);
            cloudMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            cloudMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            cloudMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            cloudMat.renderQueue = 3000;
            EditorUtility.SetDirty(cloudMat);

            Vector3[] positions =
            {
                new Vector3(-95f, 92f, 250f),
                new Vector3(35f, 108f, 290f),
                new Vector3(145f, 84f, 235f),
                new Vector3(-165f, 102f, 305f),
                new Vector3(-15f, 128f, 340f)
            };
            Vector3[] scales =
            {
                new Vector3(140f, 44f, 1f),
                new Vector3(180f, 52f, 1f),
                new Vector3(135f, 40f, 1f),
                new Vector3(155f, 46f, 1f),
                new Vector3(210f, 56f, 1f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = $"CloudWisp_{i}";
                quad.transform.SetParent(cloudRoot.transform, false);
                quad.transform.position = positions[i];
                quad.transform.localScale = scales[i];
                quad.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
                UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());

                var mr = quad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = cloudMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var drifter = quad.AddComponent<CloudLayerDrifter>();
                SerializedObject so = new SerializedObject(drifter);
                so.FindProperty("driftSpeed").floatValue = 0.35f + i * 0.08f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildDesertDustParticles(Transform parent)
        {
            var go = new GameObject("DesertDustMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 3.2f, 16f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.65f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.84f, 0.56f, 0.16f),
                new Color(0.95f, 0.72f, 0.44f, 0.08f)
            );
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 5f, 26f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.14f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            Texture2D dustTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/DustMote_Alpha.png");
            string matPath = MaterialsDir + "/Mat_DustMote.mat";
            Material dustMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (dustMat == null)
            {
                Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                dustMat = new Material(particleShader);
                AssetDatabase.CreateAsset(dustMat, matPath);
            }
            dustMat.SetTexture("_BaseMap", dustTex);
            dustMat.SetFloat("_Surface", 1f);
            dustMat.SetFloat("_Blend", 0f);
            dustMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            dustMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            dustMat.SetFloat("_ZWrite", 0f);
            dustMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dustMat.renderQueue = 3000;
            EditorUtility.SetDirty(dustMat);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = dustMat;
        }

        // =========================================================================
        // 6. MAIN MENU UI (CINEMATIC WESTERN OVERLAY)
        // =========================================================================
        private static void BuildMainMenuUI(TMP_FontAsset font, CreditsDataSO creditsData)
        {
            Canvas canvas = CreateScreenCanvas("MainMenuCanvas");

            // Edge-to-edge left-side gradient scrim directly under Canvas (OUTSIDE SafeArea so it reaches 100% of physical left screen edge!)
            Sprite scrimSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_LeftScrimGradient.png");
            var scrimGo = new GameObject("LeftMenuScrim");
            scrimGo.transform.SetParent(canvas.transform, false);
            var scrimImg = scrimGo.AddComponent<Image>();
            scrimImg.sprite = scrimSprite;
            scrimImg.color = Color.white;
            scrimImg.raycastTarget = false;
            var scrimRt = scrimImg.rectTransform;
            scrimRt.anchorMin = new Vector2(0f, 0f);
            scrimRt.anchorMax = new Vector2(0.48f, 1f);
            scrimRt.offsetMin = Vector2.zero;
            scrimRt.offsetMax = Vector2.zero;

            var safeGo = new GameObject("SafeArea");
            safeGo.transform.SetParent(canvas.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>());
            safeGo.AddComponent<SafeAreaFitter>();

            var mainCg = safeGo.AddComponent<CanvasGroup>();

            Sprite btnNorm = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonNormal.png");
            Sprite btnHover = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonHover.png");
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_PanelFrame.png");
            Sprite inputSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_InputField.png");
            Sprite dividerSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_BrassDivider.png");

            // Centered DUSTLAND Western Steampunk Emblem at top-center of screen
            Sprite logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/Logo_DUSTLAND.png");
            var logoGo = new GameObject("DustlandLogo");
            logoGo.transform.SetParent(safeGo.transform, false);
            var logoImg = logoGo.AddComponent<Image>();
            logoImg.sprite = logoSprite;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;
            var logoRt = logoImg.rectTransform;
            logoRt.anchorMin = new Vector2(0.5f, 1f);
            logoRt.anchorMax = new Vector2(0.5f, 1f);
            logoRt.pivot = new Vector2(0.5f, 1f);
            logoRt.anchoredPosition = new Vector2(0f, -20f);
            logoRt.sizeDelta = new Vector2(880f, 294f);

            // Left-balanced cinematic menu column below the centered emblem (keeps right-center horse & valley unobstructed!)
            var leftCol = new GameObject("MenuColumn");
            leftCol.transform.SetParent(safeGo.transform, false);
            var colRt = leftCol.AddComponent<RectTransform>();
            colRt.anchorMin = new Vector2(0f, 0f);
            colRt.anchorMax = new Vector2(0f, 0f);
            colRt.pivot = new Vector2(0f, 0f);
            colRt.anchoredPosition = new Vector2(68f, 52f);
            colRt.sizeDelta = new Vector2(580f, 470f);

            // 5 Primary Western Menu Buttons (large, crisp & mobile-friendly)
            GameObject btnStart = CreateWesternButton(leftCol.transform, "Btn_StartGame", "menu_start", "DÉMARRER UNE PARTIE", font, btnNorm, btnHover, new Vector2(570, 82), 30);
            PositionTopLeft(btnStart.GetComponent<RectTransform>(), 0, 0);

            GameObject btnResume = CreateWesternButton(leftCol.transform, "Btn_ResumeLevel", "menu_resume", "REPRENDRE À UN NIVEAU", font, btnNorm, btnHover, new Vector2(570, 82), 30);
            PositionTopLeft(btnResume.GetComponent<RectTransform>(), 0, -96);

            GameObject btnHowToPlay = CreateWesternButton(leftCol.transform, "Btn_HowToPlay", "menu_howto", "COMMENT JOUER", font, btnNorm, btnHover, new Vector2(570, 82), 30);
            PositionTopLeft(btnHowToPlay.GetComponent<RectTransform>(), 0, -192);

            GameObject btnCredits = CreateWesternButton(leftCol.transform, "Btn_Credits", "menu_credits", "CRÉDITS", font, btnNorm, btnHover, new Vector2(570, 82), 30);
            PositionTopLeft(btnCredits.GetComponent<RectTransform>(), 0, -288);

            GameObject btnQuit = CreateWesternButton(leftCol.transform, "Btn_Quit", "menu_quit", "QUITTER", font, btnNorm, btnHover, new Vector2(570, 82), 30);
            PositionTopLeft(btnQuit.GetComponent<RectTransform>(), 0, -384);

            // Large, touch-friendly Bottom-Right 6-Language Selector Bar (EN FR DE IT ES PT)
            var langBar = new GameObject("LanguageBar");
            langBar.transform.SetParent(safeGo.transform, false);
            var langRt = langBar.AddComponent<RectTransform>();
            langRt.anchorMin = new Vector2(1, 0);
            langRt.anchorMax = new Vector2(1, 0);
            langRt.pivot = new Vector2(1, 0);
            langRt.anchoredPosition = new Vector2(-42, 32);
            langRt.sizeDelta = new Vector2(612, 76);

            var hlg = langBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] langCodes = { "en", "fr", "de", "it", "es", "pt" };
            Button[] langButtons = new Button[langCodes.Length];
            Image[] langBgs = new Image[langCodes.Length];

            for (int i = 0; i < langCodes.Length; i++)
            {
                var lGo = new GameObject($"Lang_{langCodes[i].ToUpperInvariant()}");
                lGo.transform.SetParent(langBar.transform, false);
                var bg = lGo.AddComponent<Image>();
                bg.sprite = btnNorm;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(0.85f, 0.80f, 0.72f, 0.90f);
                var btn = lGo.AddComponent<Button>();
                btn.targetGraphic = bg;

                TMP_Text lt = CreateText(lGo.transform, "Label", langCodes[i].ToUpperInvariant(), font, 30, new Color(0.99f, 0.94f, 0.84f, 1f), TextAlignmentOptions.Center);
                StretchFull(lt.rectTransform);

                langButtons[i] = btn;
                langBgs[i] = bg;
            }

            // --- MODAL 1: RESUME AT A LEVEL (PROVISIONAL CODE ENTRY, lowered below centered logo) ---
            GameObject resumePanel = CreateModalBackdrop(canvas.transform, "ResumeLevelModal", panelSprite, new Vector2(760, 440), out RectTransform resumeCard, new Vector2(0f, -135f));
            TMP_Text resumeTitle = CreateText(resumeCard, "Title", "REPRENDRE À UN NIVEAU", font, 34, new Color(0.96f, 0.82f, 0.54f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(resumeTitle.gameObject, "resume_title", true);
            AnchorTopCenter(resumeTitle.rectTransform, 0, -34, 680, 48);

            TMP_Text resumeDesc = CreateText(resumeCard, "Description", "Saisissez le code de progression reçu à la fin d'une partie précédente.", font, 22, new Color(0.92f, 0.86f, 0.76f, 0.95f), TextAlignmentOptions.Center);
            AttachLocalizedKey(resumeDesc.gameObject, "resume_desc", false);
            AnchorTopCenter(resumeDesc.rectTransform, 0, -96, 660, 64);

            TMP_InputField codeInput = CreateWesternInputField(resumeCard, font, inputSprite, new Vector2(460, 68));
            AnchorTopCenter(codeInput.GetComponent<RectTransform>(), 0, -176, 460, 68);

            TMP_Text feedbackTxt = CreateText(resumeCard, "FeedbackText", "", font, 20, new Color(0.96f, 0.74f, 0.42f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(feedbackTxt.rectTransform, 0, -256, 660, 46);

            GameObject btnValidate = CreateWesternButton(resumeCard, "Btn_ValidateCode", "resume_confirm", "VALIDER", font, btnNorm, btnHover, new Vector2(240, 66), 26);
            AnchorBottomCenter(btnValidate.GetComponent<RectTransform>(), -138, 34, 240, 66);

            GameObject btnCloseResume = CreateWesternButton(resumeCard, "Btn_CloseResume", "btn_close", "FERMER", font, btnNorm, btnHover, new Vector2(240, 66), 26);
            AnchorBottomCenter(btnCloseResume.GetComponent<RectTransform>(), 138, 34, 240, 66);

            // --- MODAL 1B: HOW TO PLAY / COMMENT JOUER (lowered cleanly below centered logo!) ---
            GameObject howToPlayPanel = CreateModalBackdrop(canvas.transform, "HowToPlayModal", panelSprite, new Vector2(1060, 520), out RectTransform howCard, new Vector2(0f, -118f));
            TMP_Text howTitle = CreateText(howCard, "Title", "COMMENT JOUER", font, 36, new Color(0.96f, 0.82f, 0.54f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(howTitle.gameObject, "howto_title", true);
            AnchorTopCenter(howTitle.rectTransform, 0, -28, 960, 48);

            TMP_Text howBody = CreateText(howCard, "HowToPlayBody", "", font, 22, new Color(0.95f, 0.90f, 0.80f, 1f), TextAlignmentOptions.Left);
            howBody.richText = true;
            howBody.enableAutoSizing = true;
            howBody.fontSizeMin = 17;
            howBody.fontSizeMax = 23;
            AttachLocalizedKey(howBody.gameObject, "howto_body", false);
            AnchorTopCenter(howBody.rectTransform, 0, -86, 950, 315);

            GameObject btnCloseHow = CreateWesternButton(howCard, "Btn_CloseHowToPlay", "btn_close", "FERMER", font, btnNorm, btnHover, new Vector2(260, 66), 26);
            AnchorBottomCenter(btnCloseHow.GetComponent<RectTransform>(), 0, 28, 260, 66);

            // --- MODAL 2: CREDITS (lowered cleanly below centered DUSTLAND logo!) ---
            GameObject creditsPanel = CreateModalBackdrop(canvas.transform, "CreditsModal", panelSprite, new Vector2(820, 420), out RectTransform creditsCard, new Vector2(0f, -140f));
            TMP_Text creditsTitle = CreateText(creditsCard, "Title", "CRÉDITS", font, 38, new Color(0.96f, 0.82f, 0.54f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(creditsTitle.gameObject, "credits_title", true);
            AnchorTopCenter(creditsTitle.rectTransform, 0, -32, 740, 52);

            TMP_Text creditsBody = CreateText(creditsCard, "CreditsBody", "", font, 25, new Color(0.94f, 0.88f, 0.78f, 1f), TextAlignmentOptions.Center);
            creditsBody.richText = true;
            AnchorTopCenter(creditsBody.rectTransform, 0, -104, 720, 195);

            GameObject btnCloseCredits = CreateWesternButton(creditsCard, "Btn_CloseCredits", "btn_close", "FERMER", font, btnNorm, btnHover, new Vector2(260, 68), 26);
            AnchorBottomCenter(btnCloseCredits.GetComponent<RectTransform>(), 0, 34, 260, 68);

            // --- GITHUB UPDATE BUTTON & VERSION STATUS (Top-Right of Main Menu — 100% clear of Bottom-Right LanguageBar!) ---
            GameObject btnCheckUpdate = CreateWesternButton(safeGo.transform, "Btn_CheckUpdate", "", "MAJ", font, btnNorm, btnHover, new Vector2(160, 64), 24);
            ForceSingleLineButtonLabel(btnCheckUpdate, 18, 24);
            var updBtnRt = btnCheckUpdate.GetComponent<RectTransform>();
            updBtnRt.anchorMin = new Vector2(1, 1);
            updBtnRt.anchorMax = new Vector2(1, 1);
            updBtnRt.pivot = new Vector2(1, 1);
            updBtnRt.anchoredPosition = new Vector2(-42, -28);

            TMP_Text versionStatusTxt = CreateText(safeGo.transform, "VersionStatusText", "v1.0.0", font, 23, new Color(0.28f, 0.14f, 0.06f, 1.0f), TextAlignmentOptions.Right);
            versionStatusTxt.fontStyle = FontStyles.Bold;
            var verRt = versionStatusTxt.rectTransform;
            verRt.anchorMin = new Vector2(1, 1);
            verRt.anchorMax = new Vector2(1, 1);
            verRt.pivot = new Vector2(1, 1);
            verRt.anchoredPosition = new Vector2(-42, -100);
            verRt.sizeDelta = new Vector2(460, 38);

            // --- MODAL 3: GITHUB RELEASE UPDATE AVAILABLE ---
            GameObject updatePanel = CreateModalBackdrop(canvas.transform, "UpdateModal", panelSprite, new Vector2(920, 480), out RectTransform updateCard, new Vector2(0f, -110f));
            TMP_Text updateTitle = CreateText(updateCard, "Title", "MISE À JOUR DISPONIBLE", font, 34, new Color(0.98f, 0.84f, 0.44f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(updateTitle.rectTransform, 0, -34, 840, 52);

            TMP_Text updateBody = CreateText(updateCard, "UpdateBody", "", font, 22, new Color(0.95f, 0.90f, 0.80f, 1f), TextAlignmentOptions.Center);
            updateBody.richText = true;
            AnchorTopCenter(updateBody.rectTransform, 0, -104, 820, 220);

            GameObject btnDownloadUpdate = CreateWesternButton(updateCard, "Btn_DownloadUpdate", "", "TÉLÉCHARGER", font, btnNorm, btnHover, new Vector2(340, 74), 26);
            ForceSingleLineButtonLabel(btnDownloadUpdate, 20, 26);
            AnchorBottomCenter(btnDownloadUpdate.GetComponent<RectTransform>(), -190, 36, 340, 74);

            GameObject btnCloseUpdate = CreateWesternButton(updateCard, "Btn_CloseUpdate", "", "PLUS TARD", font, btnNorm, btnHover, new Vector2(340, 74), 26);
            ForceSingleLineButtonLabel(btnCloseUpdate, 20, 26);
            AnchorBottomCenter(btnCloseUpdate.GetComponent<RectTransform>(), 190, 36, 340, 74);

            // Wire MainMenuController
            var menuCtrl = canvas.gameObject.AddComponent<MainMenuController>();
            SerializedObject so = new SerializedObject(menuCtrl);
            so.FindProperty("mainMenuGroup").objectReferenceValue = mainCg;
            so.FindProperty("menuColumnObject").objectReferenceValue = leftCol;
            so.FindProperty("languageBarObject").objectReferenceValue = langBar;
            so.FindProperty("startGameButton").objectReferenceValue = btnStart.GetComponent<Button>();
            so.FindProperty("resumeLevelButton").objectReferenceValue = btnResume.GetComponent<Button>();
            so.FindProperty("howToPlayButton").objectReferenceValue = btnHowToPlay.GetComponent<Button>();
            so.FindProperty("creditsButton").objectReferenceValue = btnCredits.GetComponent<Button>();
            so.FindProperty("quitButton").objectReferenceValue = btnQuit.GetComponent<Button>();

            so.FindProperty("howToPlayPanel").objectReferenceValue = howToPlayPanel;
            so.FindProperty("howToPlayCloseButton").objectReferenceValue = btnCloseHow.GetComponent<Button>();

            so.FindProperty("resumePanel").objectReferenceValue = resumePanel;
            so.FindProperty("levelCodeInput").objectReferenceValue = codeInput;
            so.FindProperty("resumeFeedbackText").objectReferenceValue = feedbackTxt;
            so.FindProperty("resumeConfirmButton").objectReferenceValue = btnValidate.GetComponent<Button>();
            so.FindProperty("resumeCloseButton").objectReferenceValue = btnCloseResume.GetComponent<Button>();

            so.FindProperty("creditsPanel").objectReferenceValue = creditsPanel;
            so.FindProperty("creditsBodyText").objectReferenceValue = creditsBody;
            so.FindProperty("creditsCloseButton").objectReferenceValue = btnCloseCredits.GetComponent<Button>();
            so.FindProperty("creditsData").objectReferenceValue = creditsData;

            so.FindProperty("checkUpdateButton").objectReferenceValue = btnCheckUpdate.GetComponent<Button>();
            so.FindProperty("versionStatusText").objectReferenceValue = versionStatusTxt;
            so.FindProperty("updatePanel").objectReferenceValue = updatePanel;
            so.FindProperty("updateTitleText").objectReferenceValue = updateTitle;
            so.FindProperty("updateBodyText").objectReferenceValue = updateBody;
            so.FindProperty("updateDownloadButton").objectReferenceValue = btnDownloadUpdate.GetComponent<Button>();
            so.FindProperty("updateCloseButton").objectReferenceValue = btnCloseUpdate.GetComponent<Button>();

            SerializedProperty langBtnProp = so.FindProperty("languageButtons");
            langBtnProp.arraySize = langButtons.Length;
            SerializedProperty langBgProp = so.FindProperty("languageButtonBackgrounds");
            langBgProp.arraySize = langBgs.Length;
            for (int i = 0; i < langButtons.Length; i++)
            {
                langBtnProp.GetArrayElementAtIndex(i).objectReferenceValue = langButtons[i];
                langBgProp.GetArrayElementAtIndex(i).objectReferenceValue = langBgs[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            resumePanel.SetActive(false);
            howToPlayPanel.SetActive(false);
            creditsPanel.SetActive(false);
            updatePanel.SetActive(false);
        }

        private static void BuildLevel1Scene(
            TMP_FontAsset font,
            GameObject gameManagerPrefab,
            TumbleweedController tumbleweedPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PrefabUtility.InstantiatePrefab(gameManagerPrefab);
            CreateEventSystem();

            // --- 1. WESTERN ENVIRONMENT & LIGHTING (REUSES MAIN MENU REALISTIC DESERT TOWN) ---
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_WesternGoldenSky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.43f, 0.44f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.46f, 0.30f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.21f, 0.14f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.94f, 0.72f, 0.48f, 1f);
            RenderSettings.fogDensity = 0.0028f;

            var sunGo = new GameObject("WesternSunsetSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.82f, 0.56f, 1f);
            sun.intensity = 2.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sunGo.transform.rotation = Quaternion.Euler(15.5f, 114f, 0f);
            RenderSettings.sun = sun;

            var bounceGo = new GameObject("DesertSkyBounceLight");
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.52f, 0.62f, 0.80f, 1f);
            bounce.intensity = 0.32f;
            bounce.shadows = LightShadows.None;
            bounceGo.transform.rotation = Quaternion.Euler(35f, -45f, 0f);

            BuildWesternPostProcessingVolume();

            var envRoot = new GameObject("WesternEnvironment");
            Terrain terrain = BuildWesternDesertTerrain(envRoot.transform);
            BuildWesternMountainRanges(envRoot.transform);
            BuildDesertRocksAndVegetation(envRoot.transform, terrain);
            BuildWesternTownAndCacti(envRoot.transform, terrain);
            BuildLevel1CoverProps(envRoot.transform, terrain);
            // --- 2. PLAYER RIG (180° GYRO AIM + FIRST-PERSON COLT 1) ---
            var playerRig = new GameObject("PlayerRig");
            float startGroundY = terrain.SampleHeight(new Vector3(0f, 0f, -4.5f)) + terrain.transform.position.y;
            playerRig.transform.position = new Vector3(0f, startGroundY + 1.75f, -4.5f);

            BuildExpandedFrontierRanchAndAnimals(envRoot.transform, terrain, playerRig.transform);
            BuildDressedRailwayAndSteamTrain(envRoot.transform, terrain);
            BuildVolumetricCloudLayers(envRoot.transform);
            BuildDesertDustParticles(envRoot.transform);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerRig.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 700f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // 3D Cowboy Hero (heros.glb) used during the Wanted poster intro, then hidden for First-Person gameplay
            Transform heroCharTransform = SpawnHeroForIntro(envRoot.transform, terrain, new Vector3(-2.3f, 0f, -9.2f), "Hero_IntroCharacter");
            // Separate fallen cowboy body revealed on the dusty ground during the cinematic death pull-back
            Transform fallenHeroBody = SpawnHeroForIntro(envRoot.transform, terrain, Vector3.zero, "Hero_FallenBody");
            if (fallenHeroBody != null) fallenHeroBody.gameObject.SetActive(false);

            // First-Person Colt 1 Revolver Rig (hidden during Wanted intro, drawn when Level 1 begins!)
            FirstPersonColtController coltCtrl = BuildFirstPersonColtRig(camGo.transform);

            // --- 3. 3D WOODEN WANTED BOARD (BOSS 1 — $500) ---
            Transform posterTransform = BuildWantedBoard(envRoot.transform, terrain, new Vector3(-1.35f, 0f, -4.65f));

            // --- 4. WAVE-BASED TACTICAL OUTLAWS (NO BOSS IN LEVEL 1 — OPEN ALLEY PATHS, ZERO WALL CLIPPING!) ---
            var enemiesRoot = new GameObject("Level1_Outlaws");

            // Wave 1 (Saloon & Alley at stopZ = 6.5): route cleanly AROUND Decor_Fence_Right & Decor_Fence_Left (zero fence clipping!)
            OutlawTarget z1a = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W1_Saloon",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 10, runSpeed: 4.1f,
                behindBuilding: new Vector3(11.8f, 0f, 14.8f),
                alleyExit: new Vector3(7.6f, 0f, 15.2f),
                coverSpot: new Vector3(5.2f, 0f, 15.8f),
                flankSpot: new Vector3(3.4f, 0f, 16.4f),
                delaySec: 0.0f,
                sidePeek: -0.95f
            );
            OutlawTarget z1b = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W1_Alley",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj", ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png", MaterialsDir + "/Mat_Enemy2.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 10, runSpeed: 4.0f,
                behindBuilding: new Vector3(-11.8f, 0f, 16.2f),
                alleyExit: new Vector3(-7.6f, 0f, 17.0f),
                coverSpot: new Vector3(-4.6f, 0f, 18.8f),
                flankSpot: new Vector3(-2.8f, 0f, 19.2f),
                delaySec: 0.6f,
                sidePeek: 0.95f
            );

            Vector3 r1Behind = SampleBuildingRoofPoint("Saloon", 13.0f, 18.0f, 6.7f);
            Vector3 r1Alley = SampleBuildingRoofPoint("Saloon", 12.0f, 17.2f, 6.7f);
            Vector3 r1Cover = SampleBuildingRoofPoint("Saloon", 11.0f, 16.4f, 6.7f);
            Vector3 r1Flank = SampleBuildingRoofPoint("Saloon", 11.4f, 18.0f, 6.7f);
            float saloonBalconyY = SampleSaloonBalconyY("Saloon", 9.4f, 15.8f, 2.75f);
            OutlawTarget z1Roof = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W1_SaloonRoof",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 10, runSpeed: 3.5f,
                behindBuilding: r1Behind,
                alleyExit: r1Alley,
                coverSpot: r1Cover,
                flankSpot: r1Flank,
                delaySec: 0.35f,
                sidePeek: 0f,
                rooftop: true,
                roofOutwardDir: new Vector3(-0.85f, 0f, -0.52f),
                balconyY: saloonBalconyY
            );

            // Wave 2 (Main Street Wagon Shootout at stopZ = 22.0): 2 street + 1 General Store rooftop sniper!
            OutlawTarget z2a = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W2_Wagon",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj", ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png", MaterialsDir + "/Mat_Enemy2.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 12, runSpeed: 4.2f,
                behindBuilding: new Vector3(12.2f, 0f, 27.2f),
                alleyExit: new Vector3(7.4f, 0f, 28.8f),
                coverSpot: new Vector3(4.6f, 0f, 32.8f),
                flankSpot: new Vector3(2.4f, 0f, 33.4f),
                delaySec: 0.0f,
                sidePeek: -1.1f
            );
            OutlawTarget z2b = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W2_Grange",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 12, runSpeed: 4.1f,
                behindBuilding: new Vector3(-12.5f, 0f, 33.0f),
                alleyExit: new Vector3(-8.2f, 0f, 33.6f),
                coverSpot: new Vector3(-5.0f, 0f, 35.0f),
                flankSpot: new Vector3(-3.0f, 0f, 35.6f),
                delaySec: 0.65f,
                sidePeek: 0.95f
            );

            Vector3 r2Behind = SampleBuildingRoofPoint("GeneralStore", 14.8f, 36.8f, 6.5f);
            Vector3 r2Alley = SampleBuildingRoofPoint("GeneralStore", 13.3f, 36.2f, 6.5f);
            Vector3 r2Cover = SampleBuildingRoofPoint("GeneralStore", 11.8f, 35.6f, 6.5f);
            Vector3 r2Flank = SampleBuildingRoofPoint("GeneralStore", 12.0f, 37.6f, 6.5f);
            OutlawTarget z2Roof = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W2_StoreRoof",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj", ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png", MaterialsDir + "/Mat_Enemy2.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 12, runSpeed: 3.5f,
                behindBuilding: r2Behind,
                alleyExit: r2Alley,
                coverSpot: r2Cover,
                flankSpot: r2Flank,
                delaySec: 0.45f,
                sidePeek: 0f,
                rooftop: true,
                roofOutwardDir: new Vector3(-0.92f, 0f, -0.38f)
            );

            // Wave 3 (Final Town Outlaws at stopZ = 35.0 — positioned on road shoulders, ZERO path clipping!)
            OutlawTarget z3a = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W3_Right",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.05f, hp: 3, isBoss: false, damage: 12, runSpeed: 4.2f,
                behindBuilding: new Vector3(13.5f, 0f, 44.0f),
                alleyExit: new Vector3(10.0f, 0f, 44.5f),
                coverSpot: new Vector3(8.4f, 0f, 45.2f),
                flankSpot: new Vector3(6.8f, 0f, 44.2f),
                delaySec: 0.2f,
                sidePeek: -0.95f
            );
            OutlawTarget z3b = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W3_Left",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj", ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png", MaterialsDir + "/Mat_Enemy2.mat",
                scale: 2.05f, hp: 3, isBoss: false, damage: 12, runSpeed: 4.2f,
                behindBuilding: new Vector3(-11.5f, 0f, 51.5f),
                alleyExit: new Vector3(-8.2f, 0f, 48.0f),
                coverSpot: new Vector3(-5.2f, 0f, 46.8f),
                flankSpot: new Vector3(-3.2f, 0f, 47.4f),
                delaySec: 0.8f,
                sidePeek: 0.95f
            );

            // Wave 3 rooftop sniper placed on Bergerie's street-facing front roof edge (-29° left of Wave 3 stop point -> 100% visible!)
            Vector3 r3Behind = SampleBuildingRoofPoint("Bergerie", -12.5f, 55.2f, 6.8f);
            Vector3 r3Alley = SampleBuildingRoofPoint("Bergerie", -11.0f, 54.0f, 6.8f);
            Vector3 r3Cover = SampleBuildingRoofPoint("Bergerie", -9.6f, 52.6f, 6.8f);
            Vector3 r3Flank = SampleBuildingRoofPoint("Bergerie", -9.6f, 54.6f, 6.8f);
            OutlawTarget z3Roof = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W3_BergerieRoof",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.05f, hp: 2, isBoss: false, damage: 12, runSpeed: 3.5f,
                behindBuilding: r3Behind,
                alleyExit: r3Alley,
                coverSpot: r3Cover,
                flankSpot: r3Flank,
                delaySec: 0.45f,
                sidePeek: 0f,
                rooftop: true,
                roofOutwardDir: new Vector3(0.65f, 0f, -0.76f)
            );

            // Wave 4 (Curved Ranch & Pigsty at waypoint 4 -> (12.5, 56.5))
            OutlawTarget z4a = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W4_RanchLeft",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 12, runSpeed: 4.2f,
                behindBuilding: new Vector3(2.0f, 0f, 67.5f),
                alleyExit: new Vector3(6.5f, 0f, 65.5f),
                coverSpot: new Vector3(10.2f, 0f, 65.2f),
                flankSpot: new Vector3(12.2f, 0f, 65.8f),
                delaySec: 0.0f,
                sidePeek: 0.95f
            );
            OutlawTarget z4b = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W4_RanchRight",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj", ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png", MaterialsDir + "/Mat_Enemy2.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 12, runSpeed: 4.3f,
                behindBuilding: new Vector3(26.5f, 0f, 50.0f),
                alleyExit: new Vector3(23.5f, 0f, 54.5f),
                coverSpot: new Vector3(21.5f, 0f, 58.6f),
                flankSpot: new Vector3(19.8f, 0f, 60.2f),
                delaySec: 0.65f,
                sidePeek: -0.95f
            );

            // Add permanent MeshColliders to all rooftop buildings so NO rooftop sniper can EVER shoot through a roof or wall!
            foreach (string bName in new[] { "Saloon", "GeneralStore", "Grange", "Bergerie", "GrandeGrange", "CabaneAnimaux" })
            {
                AddBuildingMeshColliders(bName);
            }

            // Wave 4 rooftop sniper on GrandeGrange front-right eave facing Wave 4 (12.5, 56.5) -> clearly visible when peeking, blocked behind ridge!
            Vector3 r4Behind = SampleBuildingRoofPoint("GrandeGrange", -4.8f, 68.5f, 8.0f);
            Vector3 r4Alley = SampleBuildingRoofPoint("GrandeGrange", -3.4f, 67.6f, 8.0f);
            Vector3 r4Cover = SampleBuildingRoofPoint("GrandeGrange", -2.2f, 66.8f, 7.6f);
            Vector3 r4Flank = SampleBuildingRoofPoint("GrandeGrange", -1.8f, 68.2f, 7.2f);
            OutlawTarget z4Roof = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W4_GrandeGrangeRoof",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj", ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png", MaterialsDir + "/Mat_Enemy2.mat",
                scale: 2.0f, hp: 2, isBoss: false, damage: 12, runSpeed: 3.5f,
                behindBuilding: r4Behind,
                alleyExit: r4Alley,
                coverSpot: r4Cover,
                flankSpot: r4Flank,
                delaySec: 0.45f,
                sidePeek: 0f,
                rooftop: true,
                roofOutwardDir: new Vector3(0.82f, 0f, -0.57f)
            );

            // Wave 5 (Sawmill & Steam Railway Overlook at waypoint 5 -> (22.5, 65.5))
            OutlawTarget z5a = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W5_Sawmill",
                ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj", ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png", MaterialsDir + "/Mat_Enemy2.mat",
                scale: 2.05f, hp: 3, isBoss: false, damage: 12, runSpeed: 4.3f,
                behindBuilding: new Vector3(36.0f, 0f, 67.5f),
                alleyExit: new Vector3(32.5f, 0f, 69.5f),
                coverSpot: new Vector3(30.5f, 0f, 71.5f),
                flankSpot: new Vector3(28.5f, 0f, 72.5f),
                delaySec: 0.15f,
                sidePeek: -0.95f
            );
            OutlawTarget z5b = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W5_Cabin",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.05f, hp: 3, isBoss: false, damage: 12, runSpeed: 4.2f,
                behindBuilding: new Vector3(18.5f, 0f, 80.5f),
                alleyExit: new Vector3(22.5f, 0f, 77.0f),
                coverSpot: new Vector3(24.5f, 0f, 74.5f),
                flankSpot: new Vector3(26.5f, 0f, 73.5f),
                delaySec: 0.75f,
                sidePeek: 0.95f
            );

            Vector3 r5Behind = SampleBuildingRoofPoint("CabaneAnimaux", 32.5f, 79.8f, 7.5f);
            Vector3 r5Alley = SampleBuildingRoofPoint("CabaneAnimaux", 31.8f, 78.6f, 7.5f);
            Vector3 r5Cover = SampleBuildingRoofPoint("CabaneAnimaux", 31.2f, 77.4f, 7.5f);
            Vector3 r5Flank = SampleBuildingRoofPoint("CabaneAnimaux", 32.8f, 77.6f, 7.5f);
            OutlawTarget z5Roof = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Outlaw_W5_CabaneRoof",
                ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj", ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png", MaterialsDir + "/Mat_Enemy1.mat",
                scale: 2.05f, hp: 3, isBoss: false, damage: 12, runSpeed: 3.5f,
                behindBuilding: r5Behind,
                alleyExit: r5Alley,
                coverSpot: r5Cover,
                flankSpot: r5Flank,
                delaySec: 0.50f,
                sidePeek: 0f,
                rooftop: true,
                roofOutwardDir: new Vector3(-0.48f, 0f, -0.88f)
            );

            // End-of-Level Boss (BLACK JACK) — arrives after Wave 5 for the signature READY - STEADY - GO duel!
            OutlawTarget level1Boss = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Boss1_BlackJack",
                ProjectRoot + "/Art/Characters/Boss1/Boss1.obj", ProjectRoot + "/Art/Characters/Boss1/Boss1_Albedo.png", MaterialsDir + "/Mat_Boss1.mat",
                scale: 2.18f, hp: 1, isBoss: true, damage: 999, runSpeed: 3.4f,
                behindBuilding: new Vector3(36.0f, 0f, 74.5f),
                alleyExit: new Vector3(32.5f, 0f, 73.0f),
                coverSpot: new Vector3(28.5f, 0f, 71.8f),
                flankSpot: new Vector3(28.5f, 0f, 71.8f),
                delaySec: 0f,
                sidePeek: 0f,
                rooftop: false
            );

            // --- 5. LEVEL 1 HUD ---
            Canvas hudCanvas = CreateScreenCanvas("Level1HudCanvas");
            var hudRoot = new GameObject("GameplayHud");
            hudRoot.transform.SetParent(hudCanvas.transform, false);
            StretchFull(hudRoot.AddComponent<RectTransform>());
            hudRoot.AddComponent<SafeAreaFitter>();

            Sprite btnNorm = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonNormal.png");
            Sprite btnHover = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonHover.png");
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_PanelFrame.png");

            // Center Brass Crosshair + Red X Hitmarker directly under hudCanvas (OUTSIDE SafeAreaFitter so it is 100% dead-center!)
            var crossGo = new GameObject("Crosshair");
            crossGo.transform.SetParent(hudCanvas.transform, false);
            var crossRt = crossGo.AddComponent<RectTransform>();
            crossRt.anchorMin = new Vector2(0.5f, 0.5f);
            crossRt.anchorMax = new Vector2(0.5f, 0.5f);
            crossRt.anchoredPosition = Vector2.zero;
            crossRt.sizeDelta = new Vector2(46, 46);
            CreateCrosshairBar(crossGo.transform, new Vector2(30, 4), new Color(0.98f, 0.82f, 0.44f, 0.90f), 0f);
            CreateCrosshairBar(crossGo.transform, new Vector2(4, 30), new Color(0.98f, 0.82f, 0.44f, 0.90f), 0f);

            var hitMarkerGo = new GameObject("HitMarker");
            hitMarkerGo.transform.SetParent(hudCanvas.transform, false);
            var hmRt = hitMarkerGo.AddComponent<RectTransform>();
            hmRt.anchorMin = new Vector2(0.5f, 0.5f);
            hmRt.anchorMax = new Vector2(0.5f, 0.5f);
            hmRt.anchoredPosition = Vector2.zero;
            hmRt.sizeDelta = new Vector2(64, 64);
            CreateCrosshairBar(hitMarkerGo.transform, new Vector2(42, 6), new Color(1.0f, 0.22f, 0.16f, 0.98f), 45f);
            CreateCrosshairBar(hitMarkerGo.transform, new Vector2(42, 6), new Color(1.0f, 0.22f, 0.16f, 0.98f), -45f);
            hitMarkerGo.SetActive(false);

            // Top-center Status Banner + Headshot Gold Banner
            TMP_Text statusTxt = CreateText(hudRoot.transform, "StatusText", "LEVEL 1 — DUSTLAND", font, 28, new Color(0.99f, 0.90f, 0.68f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(statusTxt.rectTransform, 0, -24, 640, 46);

            TMP_Text headshotTxt = CreateText(hudRoot.transform, "HeadshotBanner", "HEADSHOT!", font, 44, new Color(1.0f, 0.82f, 0.24f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(headshotTxt.rectTransform, 0, -108, 420, 60);
            headshotTxt.gameObject.SetActive(false);

            TMP_Text chewFeedbackTxt = CreateText(hudRoot.transform, "ChewTobaccoFeedback", "Vous chiquez du tabac  +30 PV", font, 34, new Color(0.76f, 0.98f, 0.56f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(chewFeedbackTxt.rectTransform, 0, -172, 760, 56);
            chewFeedbackTxt.gameObject.SetActive(false);

            // Center Boss Duel Signal Banner (READY / STEADY / GO! / TROP TÔT !)
            TMP_Text duelSignalTxt = CreateText(hudCanvas.transform, "DuelSignalText", "READY", font, 96, new Color(1.0f, 0.86f, 0.42f, 1f), TextAlignmentOptions.Center);
            var dsRt = duelSignalTxt.rectTransform;
            dsRt.anchorMin = new Vector2(0.5f, 0.5f);
            dsRt.anchorMax = new Vector2(0.5f, 0.5f);
            dsRt.anchoredPosition = new Vector2(0, 72);
            dsRt.sizeDelta = new Vector2(960, 140);
            duelSignalTxt.gameObject.SetActive(false);

            // Top-right Ammo Display (6 / 6)
            TMP_Text ammoTxt = CreateText(hudRoot.transform, "AmmoText", "6 / 6", font, 38, new Color(0.99f, 0.92f, 0.76f, 1f), TextAlignmentOptions.Right);
            var ammoRt = ammoTxt.rectTransform;
            ammoRt.anchorMin = new Vector2(1, 1);
            ammoRt.anchorMax = new Vector2(1, 1);
            ammoRt.pivot = new Vector2(1, 1);
            ammoRt.anchoredPosition = new Vector2(-42, -24);
            ammoRt.sizeDelta = new Vector2(360, 56);

            // Fullscreen Red Damage Flash Overlay (non-raycast)
            var dmgFlashGo = new GameObject("DamageFlashOverlay");
            dmgFlashGo.transform.SetParent(hudCanvas.transform, false);
            var dmgFlashImg = dmgFlashGo.AddComponent<Image>();
            dmgFlashImg.color = new Color(0.75f, 0.06f, 0.04f, 0f);
            dmgFlashImg.raycastTarget = false;
            StretchFull(dmgFlashImg.rectTransform);

            // Top-left Menu Button
            GameObject backBtn = CreateWesternButton(hudRoot.transform, "Btn_Menu", "btn_back", "MENU", font, btnNorm, btnHover, new Vector2(240, 68), 24);
            PositionTopLeft(backBtn.GetComponent<RectTransform>(), 30, -24);

            // Top-left Player Health Bar (clearly visible right below Menu button)
            var hpBarBg = new GameObject("HealthBarBg");
            hpBarBg.transform.SetParent(hudRoot.transform, false);
            var hpBgImg = hpBarBg.AddComponent<Image>();
            hpBgImg.sprite = btnNorm;
            hpBgImg.type = Image.Type.Sliced;
            var hpBgRt = hpBgImg.rectTransform;
            hpBgRt.anchorMin = new Vector2(0, 1);
            hpBgRt.anchorMax = new Vector2(0, 1);
            hpBgRt.pivot = new Vector2(0, 1);
            hpBgRt.anchoredPosition = new Vector2(30, -106);
            hpBgRt.sizeDelta = new Vector2(330, 44);

            var hpFillGo = new GameObject("HealthBarFill");
            hpFillGo.transform.SetParent(hpBarBg.transform, false);
            var hpFillImg = hpFillGo.AddComponent<Image>();
            hpFillImg.color = new Color(0.76f, 0.20f, 0.14f, 1f);
            hpFillImg.type = Image.Type.Filled;
            hpFillImg.fillMethod = Image.FillMethod.Horizontal;
            hpFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            hpFillImg.fillAmount = 1f;
            var hpFillRt = hpFillImg.rectTransform;
            StretchFull(hpFillRt);
            hpFillRt.offsetMin = new Vector2(8, 7);
            hpFillRt.offsetMax = new Vector2(-8, -7);

            TMP_Text hpLabelTxt = CreateText(hpBarBg.transform, "HealthLabel", "100 / 100", font, 22, new Color(0.99f, 0.95f, 0.88f, 1f), TextAlignmentOptions.Center);
            StretchFull(hpLabelTxt.rectTransform);

            // Bottom-left Recenter 180° Button
            GameObject recenterBtn = CreateWesternButton(hudRoot.transform, "Btn_Recenter", "btn_recenter", "RECENTRER", font, btnNorm, btnHover, new Vector2(260, 78), 26);
            var recRt = recenterBtn.GetComponent<RectTransform>();
            recRt.anchorMin = new Vector2(0, 0);
            recRt.anchorMax = new Vector2(0, 0);
            recRt.pivot = new Vector2(0, 0);
            recRt.anchoredPosition = new Vector2(36, 32);

            // Bottom-left Chewing Tobacco Heal Button (circular tin icon + x3 counter badge, +30 HP each) right above Recenter
            Sprite tobaccoSprite = LoadOrImportUiSprite(UiArtDir + "/UI_ChewTobaccoIcon.png");
            GameObject tobaccoBtn = CreateWesternButton(hudRoot.transform, "Btn_ChewTobacco", "", "", font, btnNorm, btnHover, new Vector2(148, 148), 26);
            var tobRt = tobaccoBtn.GetComponent<RectTransform>();
            tobRt.anchorMin = new Vector2(0, 0);
            tobRt.anchorMax = new Vector2(0, 0);
            tobRt.pivot = new Vector2(0, 0);
            tobRt.anchoredPosition = new Vector2(36, 132);

            // Tobacco Tin Icon centered inside the button
            var tobIconGo = new GameObject("TobaccoIcon");
            tobIconGo.transform.SetParent(tobaccoBtn.transform, false);
            var tobIconImg = tobIconGo.AddComponent<Image>();
            tobIconImg.sprite = tobaccoSprite;
            tobIconImg.preserveAspect = true;
            tobIconImg.raycastTarget = false;
            var tobIconRt = tobIconImg.rectTransform;
            tobIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            tobIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            tobIconRt.anchoredPosition = Vector2.zero;
            tobIconRt.sizeDelta = new Vector2(118, 118);

            // Bold counter badge (x3) in bottom-right corner of the tobacco button
            TMP_Text tobaccoLabel = CreateText(tobaccoBtn.transform, "CountBadge", "x3", font, 32, new Color(0.99f, 0.90f, 0.52f, 1f), TextAlignmentOptions.Right);
            var badgeRt = tobaccoLabel.rectTransform;
            badgeRt.anchorMin = new Vector2(1, 0);
            badgeRt.anchorMax = new Vector2(1, 0);
            badgeRt.pivot = new Vector2(1, 0);
            badgeRt.anchoredPosition = new Vector2(-12, 8);
            badgeRt.sizeDelta = new Vector2(76, 40);

            // Bottom-right Reload Button (well clear above the large square Fire button!)
            GameObject reloadBtn = CreateWesternButton(hudRoot.transform, "Btn_Reload", "btn_reload", "RECHARGER", font, btnNorm, btnHover, new Vector2(236, 74), 24);
            var relRt = reloadBtn.GetComponent<RectTransform>();
            relRt.anchorMin = new Vector2(1, 0);
            relRt.anchorMax = new Vector2(1, 0);
            relRt.pivot = new Vector2(1, 0);
            relRt.anchoredPosition = new Vector2(-42, 294);

            // Bottom-right Large Square Fire Button (236x236 so player never accidentally hits Reload!)
            GameObject fireBtn = CreateWesternButton(hudRoot.transform, "Btn_Fire", "btn_fire", "TIRER", font, btnNorm, btnHover, new Vector2(236, 236), 42);
            var fireRt = fireBtn.GetComponent<RectTransform>();
            fireRt.anchorMin = new Vector2(1, 0);
            fireRt.anchorMax = new Vector2(1, 0);
            fireRt.pivot = new Vector2(1, 0);
            fireRt.anchoredPosition = new Vector2(-42, 30);

            // Victory Modal (shows Next Level Access Code + direct "NIVEAU 2" & "RETOUR AU MENU" buttons!)
            GameObject victoryPanel = CreateModalBackdrop(hudCanvas.transform, "VictoryModal", panelSprite, new Vector2(980, 480), out RectTransform vicCard);
            TMP_Text vicTitle = CreateText(vicCard, "Title", "NIVEAU 1 TERMINÉ !", font, 42, new Color(0.98f, 0.84f, 0.50f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicTitle.rectTransform, 0, -38, 880, 60);
            TMP_Text vicBody = CreateText(vicCard, "Body", "Black Jack est vaincu. La ville est libre !", font, 26, new Color(0.95f, 0.89f, 0.78f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicBody.rectTransform, 0, -112, 860, 64);
            TMP_Text vicCodeTxt = CreateText(vicCard, "VictoryCodeText", "CODE NIVEAU 2 :  R9X3Q8", font, 38, new Color(1.0f, 0.86f, 0.36f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicCodeTxt.rectTransform, 0, -196, 860, 72);
            GameObject vicNextBtn = CreateWesternButton(vicCard, "Btn_VictoryNextLevel", "", "NIVEAU 2 →", font, btnNorm, btnHover, new Vector2(380, 82), 28);
            ForceSingleLineButtonLabel(vicNextBtn, 20, 28);
            AnchorBottomCenter(vicNextBtn.GetComponent<RectTransform>(), -210, 40, 380, 82);
            GameObject vicMenuBtn = CreateWesternButton(vicCard, "Btn_VictoryMenu", "btn_back", "RETOUR AU MENU", font, btnNorm, btnHover, new Vector2(380, 82), 26);
            ForceSingleLineButtonLabel(vicMenuBtn, 20, 26);
            AnchorBottomCenter(vicMenuBtn.GetComponent<RectTransform>(), 210, 40, 380, 82);
            victoryPanel.SetActive(false);

            // Game Over Modal (wider 980x440 dialog + wide 390px single-line buttons!)
            GameObject gameOverPanel = CreateModalBackdrop(hudCanvas.transform, "GameOverModal", panelSprite, new Vector2(980, 440), out RectTransform goCard);
            TMP_Text goTitle = CreateText(goCard, "Title", "VOUS ÊTES MORT", font, 44, new Color(0.95f, 0.28f, 0.20f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(goTitle.gameObject, "gameover_title", true);
            AnchorTopCenter(goTitle.rectTransform, 0, -42, 880, 64);
            TMP_Text goBody = CreateText(goCard, "Body", "Les hors-la-loi ont eu raison de vous cette fois.", font, 25, new Color(0.95f, 0.89f, 0.78f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(goBody.gameObject, "gameover_body", false);
            AnchorTopCenter(goBody.rectTransform, 0, -136, 860, 100);
            GameObject retryBtn = CreateWesternButton(goCard, "Btn_Retry", "btn_retry", "RECOMMENCER", font, btnNorm, btnHover, new Vector2(390, 82), 26);
            ForceSingleLineButtonLabel(retryBtn, 20, 26);
            AnchorBottomCenter(retryBtn.GetComponent<RectTransform>(), -215, 40, 390, 82);
            GameObject goMenuBtn = CreateWesternButton(goCard, "Btn_GameOverMenu", "btn_back", "RETOUR AU MENU", font, btnNorm, btnHover, new Vector2(390, 82), 26);
            ForceSingleLineButtonLabel(goMenuBtn, 20, 26);
            AnchorBottomCenter(goMenuBtn.GetComponent<RectTransform>(), 215, 40, 390, 82);
            gameOverPanel.SetActive(false);

            // --- 6. WIRE CONTROLLERS ---
            AudioClip step1 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CowboyStep_1.wav");
            AudioClip step2 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CowboyStep_2.wav");
            AudioClip tapSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_WantedTap.wav");
            AudioClip shotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_RevolverShot.wav");
            AudioClip reloadSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_RevolverReload.wav");
            AudioClip enemyShotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_EnemyShot.wav");
            AudioClip hitSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HitConfirm.wav");
            AudioClip headshotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HeadshotDing.wav");
            AudioClip hurtSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_PlayerHurt.wav");
            AudioClip bodyFallSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_BodyFall.wav");
            AudioClip chewTobaccoSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_ChewTobacco.wav");
            AudioClip wantedIntroMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/WantedIntro_7s.mp3");
            AudioClip lvl1Music = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/Dusty Trail Waltz_1.mp3");

            // Boss 1 Duel Config (800-900ms reaction + Dusty Frontier Ambience.mp3 + READY/STEADY/GO cues)
            BossDuelConfigSO boss1DuelConfig = BuildBoss1DuelConfig(enemyShotSfx);

            // Wire PlayerHealthController & PlayerDeathSequence
            var healthCtrl = playerRig.AddComponent<PlayerHealthController>();
            SerializedObject hso = new SerializedObject(healthCtrl);
            hso.FindProperty("maxHealth").intValue = 100;
            hso.FindProperty("healthFillImage").objectReferenceValue = hpFillImg;
            hso.FindProperty("healthLabelText").objectReferenceValue = hpLabelTxt;
            hso.FindProperty("damageFlashOverlay").objectReferenceValue = dmgFlashImg;
            hso.FindProperty("playerHurtClip").objectReferenceValue = hurtSfx;
            hso.ApplyModifiedPropertiesWithoutUndo();

            var deathSeq = playerRig.AddComponent<PlayerDeathSequence>();
            SerializedObject dso = new SerializedObject(deathSeq);
            dso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            dso.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            dso.FindProperty("fallenHeroBody").objectReferenceValue = fallenHeroBody;
            dso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            dso.FindProperty("gameplayHudRoot").objectReferenceValue = hudRoot;
            dso.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
            dso.FindProperty("bodyFallImpactClip").objectReferenceValue = bodyFallSfx;
            dso.ApplyModifiedPropertiesWithoutUndo();

            // Create / update modular WeaponConfigSO for 6-shot Colt 1
            WeaponConfigSO coltConfig = BuildColtWeaponConfig(shotSfx, reloadSfx);
            if (coltCtrl != null)
            {
                SerializedObject cso = new SerializedObject(coltCtrl);
                cso.FindProperty("weaponConfig").objectReferenceValue = coltConfig;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            var gyroCtrl = playerRig.AddComponent<Level1GyroAimController>();
            SerializedObject gso = new SerializedObject(gyroCtrl);
            gso.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            gso.ApplyModifiedPropertiesWithoutUndo();

            var bossDuelCtrl = playerRig.AddComponent<BossDuelController>();
            SerializedObject bdso = new SerializedObject(bossDuelCtrl);
            bdso.FindProperty("duelConfig").objectReferenceValue = boss1DuelConfig;
            bdso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            bdso.FindProperty("mainCamera").objectReferenceValue = cam;
            bdso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            bdso.FindProperty("playerWeapon").objectReferenceValue = coltCtrl;
            bdso.FindProperty("gyroAim").objectReferenceValue = gyroCtrl;
            bdso.FindProperty("playerHealth").objectReferenceValue = healthCtrl;
            bdso.FindProperty("duelSignalText").objectReferenceValue = duelSignalTxt;
            bdso.FindProperty("playerDrawShotClip").objectReferenceValue = shotSfx;
            bdso.ApplyModifiedPropertiesWithoutUndo();

            var wantedCtrl = playerRig.AddComponent<WantedIntroController>();
            SerializedObject wso = new SerializedObject(wantedCtrl);
            wso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            wso.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            wso.FindProperty("heroCharacterTransform").objectReferenceValue = heroCharTransform;
            wso.FindProperty("wantedPosterTransform").objectReferenceValue = posterTransform;
            wso.FindProperty("heroStartPosition").vector3Value = new Vector3(-2.3f, startGroundY, -9.2f);
            wso.FindProperty("heroEndPosition").vector3Value = new Vector3(-1.55f, startGroundY, -5.65f);
            wso.FindProperty("gameplayStartPosition").vector3Value = new Vector3(0f, startGroundY + 1.75f, -4.5f);
            wso.FindProperty("footstepClipA").objectReferenceValue = step1;
            wso.FindProperty("footstepClipB").objectReferenceValue = step2;
            wso.FindProperty("footstepVolume").floatValue = 0.015f;
            wso.FindProperty("wantedTapClip").objectReferenceValue = tapSfx;
            wso.FindProperty("wantedTapVolume").floatValue = 0.10f;
            wso.FindProperty("wantedIntroMusicClip").objectReferenceValue = wantedIntroMusic;
            wso.FindProperty("wantedIntroMusicVolume").floatValue = 0.78f;
            wso.FindProperty("level1MusicClip").objectReferenceValue = lvl1Music;
            wso.ApplyModifiedPropertiesWithoutUndo();

            var railCtrl = playerRig.AddComponent<Level1RailController>();
            SerializedObject rso = new SerializedObject(railCtrl);
            rso.FindProperty("wantedIntro").objectReferenceValue = wantedCtrl;
            rso.FindProperty("gyroAim").objectReferenceValue = gyroCtrl;
            rso.FindProperty("firstPersonColt").objectReferenceValue = coltCtrl;
            rso.FindProperty("playerHealth").objectReferenceValue = healthCtrl;
            rso.FindProperty("deathSequence").objectReferenceValue = deathSeq;
            rso.FindProperty("bossDuelController").objectReferenceValue = bossDuelCtrl;
            rso.FindProperty("levelBossTarget").objectReferenceValue = level1Boss;
            rso.FindProperty("bossDuelStandPosition").vector3Value = new Vector3(28.5f, 0f, 71.8f);
            rso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            rso.FindProperty("mainCamera").objectReferenceValue = cam;
            rso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            rso.FindProperty("footstepVolume").floatValue = 0.015f;
            rso.FindProperty("hudRoot").objectReferenceValue = hudRoot;
            rso.FindProperty("crosshairRect").objectReferenceValue = crossRt;
            rso.FindProperty("fireButton").objectReferenceValue = fireBtn.GetComponent<Button>();
            rso.FindProperty("reloadButton").objectReferenceValue = reloadBtn.GetComponent<Button>();
            rso.FindProperty("recenterButton").objectReferenceValue = recenterBtn.GetComponent<Button>();
            rso.FindProperty("chewTobaccoButton").objectReferenceValue = tobaccoBtn.GetComponent<Button>();
            rso.FindProperty("chewTobaccoLabel").objectReferenceValue = tobaccoLabel;
            rso.FindProperty("chewFeedbackText").objectReferenceValue = chewFeedbackTxt;
            // Level 1 consumable balance: 2 chewing tobacco (Level 2 = 3, Level 3 = 2 + 1 camp, Level 4 = 3 + 1 camp)
            rso.FindProperty("chewTobaccoMaxCharges").intValue = 2;
            rso.FindProperty("chewTobaccoHealAmount").intValue = 30;
            rso.FindProperty("chewTobaccoClip").objectReferenceValue = chewTobaccoSfx;
            rso.FindProperty("backToMenuButton").objectReferenceValue = backBtn.GetComponent<Button>();
            rso.FindProperty("statusText").objectReferenceValue = statusTxt;
            rso.FindProperty("ammoText").objectReferenceValue = ammoTxt;
            rso.FindProperty("hitMarkerObject").objectReferenceValue = hitMarkerGo;
            rso.FindProperty("headshotBannerText").objectReferenceValue = headshotTxt;
            rso.FindProperty("victoryPanel").objectReferenceValue = victoryPanel;
            rso.FindProperty("victoryCodeText").objectReferenceValue = vicCodeTxt;
            rso.FindProperty("victoryNextLevelButton").objectReferenceValue = vicNextBtn.GetComponent<Button>();
            rso.FindProperty("victoryMenuButton").objectReferenceValue = vicMenuBtn.GetComponent<Button>();
            rso.FindProperty("currentLevelNumber").intValue = 1;
            rso.FindProperty("levelDisplayTitle").stringValue = "LEVEL 1 — DUSTLAND";
            rso.FindProperty("randomizeWaveEnemyCount").boolValue = false;
            rso.FindProperty("retryButton").objectReferenceValue = retryBtn.GetComponent<Button>();
            rso.FindProperty("gameOverMenuButton").objectReferenceValue = goMenuBtn.GetComponent<Button>();
            rso.FindProperty("footstepA").objectReferenceValue = step1;
            rso.FindProperty("footstepB").objectReferenceValue = step2;
            rso.FindProperty("revolverShotClip").objectReferenceValue = shotSfx;
            rso.FindProperty("revolverReloadClip").objectReferenceValue = reloadSfx;
            rso.FindProperty("enemyShotClip").objectReferenceValue = enemyShotSfx;
            rso.FindProperty("hitConfirmClip").objectReferenceValue = hitSfx;
            rso.FindProperty("headshotClip").objectReferenceValue = headshotSfx;
            SerializedProperty railGrunts = rso.FindProperty("enemyHurtGruntClips");
            if (railGrunts != null)
            {
                railGrunts.arraySize = 8;
                for (int g = 0; g < 8; g++)
                {
                    railGrunts.GetArrayElementAtIndex(g).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + $"/Audio/SFX/SFX_EnemyHurt_{g + 1}.wav");
                }
            }

            // Curved multi-waypoint Frontier Path: Main Street (+Z) -> gentle right turn toward Ranch, Sawmill & Railway!
            SerializedProperty wpProp = rso.FindProperty("railWaypoints");
            Vector3[] waypoints =
            {
                new Vector3(0f, 0f, 6.5f),    // 0: Wave 1 — Saloon
                new Vector3(0f, 0f, 22.0f),   // 1: Wave 2 — Main Street Wagon
                new Vector3(0f, 0f, 35.0f),   // 2: Wave 3 — Town Edge
                new Vector3(5.2f, 0f, 46.8f), // 3: Gentle right bend past Doghouse & Pig Pen
                new Vector3(12.5f, 0f, 56.5f),// 4: Wave 4 — Ranch & Pig Pen
                new Vector3(22.5f, 0f, 65.5f) // 5: Wave 5 — Sawmill & Steam Railway Overlook
            };
            wpProp.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                wpProp.GetArrayElementAtIndex(i).vector3Value = waypoints[i];
            }

            SerializedProperty zonesProp = rso.FindProperty("stopZones");
            zonesProp.arraySize = 5;
            SetStopZone(zonesProp.GetArrayElementAtIndex(0), "WAVE 1 — SALOON", 6.5f, 0, new[] { z1a, z1b, z1Roof });
            SetStopZone(zonesProp.GetArrayElementAtIndex(1), "WAVE 2 — MAIN STREET", 22.0f, 1, new[] { z2a, z2b, z2Roof });
            SetStopZone(zonesProp.GetArrayElementAtIndex(2), "WAVE 3 — OUTLAW SQUAD", 35.0f, 2, new[] { z3a, z3b, z3Roof });
            SetStopZone(zonesProp.GetArrayElementAtIndex(3), "WAVE 4 — PIGSTY RANCH", 56.5f, 4, new[] { z4a, z4b, z4Roof });
            SetStopZone(zonesProp.GetArrayElementAtIndex(4), "WAVE 5 — FRONTIER OUTPOST", 65.5f, 5, new[] { z5a, z5b, z5Roof });
            rso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenesDir + "/02_Level1.unity");
        }

        private static void SetStopZone(SerializedProperty zoneProp, string id, float stopZ, int waypointIdx, OutlawTarget[] targets)
        {
            zoneProp.FindPropertyRelative("zoneId").stringValue = id;
            zoneProp.FindPropertyRelative("stopZ").floatValue = stopZ;
            zoneProp.FindPropertyRelative("stopWaypointIndex").intValue = waypointIdx;
            SerializedProperty tProp = zoneProp.FindPropertyRelative("targets");
            tProp.arraySize = targets.Length;
            for (int i = 0; i < targets.Length; i++)
            {
                tProp.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
            }
        }

        private static Transform BuildWantedBoard(
            Transform parent, Terrain terrain, Vector3 pos,
            string posterTexPath = null, string posterMatPath = null, string boardName = "WantedBoard_Boss1")
        {
            float groundY = terrain.SampleHeight(pos) + terrain.transform.position.y;
            var boardRoot = new GameObject(boardName);
            boardRoot.transform.SetParent(parent, false);
            boardRoot.transform.position = new Vector3(pos.x, groundY, pos.z);

            string mwDir = ProjectRoot + "/Art/Props/MurWanted";
            GameObject murModel = AssetDatabase.LoadAssetAtPath<GameObject>(mwDir + "/MurWanted.obj");
            if (murModel != null)
            {
                Texture2D mwAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(mwDir + "/MurWanted_Albedo.png");
                Material mwMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_MurWanted.mat", mwAlbedo, null, new Color(0.95f, 0.90f, 0.84f, 1f), smoothness: 0.05f, doubleSided: true);
                mwMat.SetTexture("_BumpMap", null);
                mwMat.DisableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(mwMat);

                GameObject murGo = (GameObject)PrefabUtility.InstantiatePrefab(murModel);
                murGo.name = "MurWanted_3D";
                murGo.transform.SetParent(boardRoot.transform, false);
                murGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                murGo.transform.localRotation = Quaternion.identity;
                murGo.transform.localScale = Vector3.one * 3.4f;
                foreach (MeshRenderer mr in murGo.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterial = mwMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
            }
            else
            {
                Material woodMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_WantedWood.mat", null, null, new Color(0.28f, 0.17f, 0.10f, 1f), smoothness: 0.05f);
                CreateWoodBox(boardRoot.transform, "BackBoard", new Vector3(0f, 1.55f, 0.02f), new Vector3(1.6f, 1.6f, 0.08f), woodMat);
            }

            // Wanted Poster Quad mounted flush on the front face of MurWanted (-Z facing approaching hero)
            string texPath = string.IsNullOrEmpty(posterTexPath) ? (UiArtDir + "/Wanted_Boss1.png") : posterTexPath;
            string matPath = string.IsNullOrEmpty(posterMatPath) ? (MaterialsDir + "/Mat_WantedPoster_Boss1.mat") : posterMatPath;
            Texture2D wantedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            Material posterMat = CreateUrpLitMaterial(matPath, wantedTex, null, Color.white, smoothness: 0.02f);

            GameObject poster = GameObject.CreatePrimitive(PrimitiveType.Quad);
            poster.name = "WantedPoster_Quad";
            poster.transform.SetParent(boardRoot.transform, false);
            poster.transform.localPosition = new Vector3(0f, 1.62f, -0.185f);
            poster.transform.localRotation = Quaternion.identity;
            poster.transform.localScale = new Vector3(0.84f, 1.15f, 1f);
            UnityEngine.Object.DestroyImmediate(poster.GetComponent<Collider>());
            poster.GetComponent<MeshRenderer>().sharedMaterial = posterMat;

            return poster.transform;
        }

        private static Transform BuildCowboyHandRig(Transform cameraTransform)
        {
            var pivot = new GameObject("HeroHandPivot");
            pivot.transform.SetParent(cameraTransform, false);
            pivot.transform.localPosition = new Vector3(0.42f, -0.58f, 0.35f);

            Material coatMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_CowboyCoat.mat", null, null, new Color(0.26f, 0.15f, 0.09f, 1f), smoothness: 0.08f);
            Material gloveMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_CowboyGlove.mat", null, null, new Color(0.36f, 0.22f, 0.12f, 1f), smoothness: 0.14f);

            // Forearm coat sleeve
            CreateWoodBox(pivot.transform, "ForearmSleeve", new Vector3(0.05f, -0.18f, -0.22f), new Vector3(0.11f, 0.11f, 0.42f), coatMat);
            // Gloved palm
            CreateWoodBox(pivot.transform, "GlovedPalm", new Vector3(0.02f, -0.08f, 0.02f), new Vector3(0.095f, 0.055f, 0.12f), gloveMat);
            // Extended index & middle fingers for tapping the Wanted poster
            CreateWoodBox(pivot.transform, "TappingFingers", new Vector3(0.01f, -0.07f, 0.11f), new Vector3(0.06f, 0.032f, 0.10f), gloveMat);

            return pivot.transform;
        }

        private static FirstPersonColtController BuildFirstPersonColtRig(Transform cameraTransform)
        {
            var rigRoot = new GameObject("FirstPersonColtRig");
            rigRoot.transform.SetParent(cameraTransform, false);
            var ctrl = rigRoot.AddComponent<FirstPersonColtController>();

            string coltDir = ProjectRoot + "/Art/Weapons/Colt1";
            GameObject coltModel = AssetDatabase.LoadAssetAtPath<GameObject>(coltDir + "/Colt1.obj");
            if (coltModel != null)
            {
                Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(coltDir + "/Colt1_Albedo.png");
                Material coltMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_Colt1.mat", albedo, null, Color.white, smoothness: 0.42f);
                coltMat.SetFloat("_Metallic", 0.35f);
                coltMat.SetFloat("_SpecularHighlights", 1f);
                coltMat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                EditorUtility.SetDirty(coltMat);

                GameObject gun = (GameObject)PrefabUtility.InstantiatePrefab(coltModel);
                gun.name = "Colt1_Model";
                gun.transform.SetParent(rigRoot.transform, false);
                // Rotate -90° Y so the Colt barrel (+X in Unity OBJ) aims straight forward along +Z
                gun.transform.localPosition = Vector3.zero;
                gun.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                gun.transform.localScale = Vector3.one * 0.44f;

                foreach (MeshRenderer mr in gun.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterial = coltMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            // Golden muzzle flash quad right at barrel tip
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flash.name = "MuzzleFlash";
            flash.transform.SetParent(rigRoot.transform, false);
            flash.transform.localPosition = new Vector3(0f, 0.105f, 0.27f);
            flash.transform.localScale = Vector3.one * 0.18f;
            UnityEngine.Object.DestroyImmediate(flash.GetComponent<Collider>());

            Texture2D moteTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/DustMote_Alpha.png");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            string flashMatPath = MaterialsDir + "/Mat_MuzzleFlash.mat";
            Material flashMat = AssetDatabase.LoadAssetAtPath<Material>(flashMatPath);
            if (flashMat == null)
            {
                flashMat = new Material(unlit);
                AssetDatabase.CreateAsset(flashMat, flashMatPath);
            }
            flashMat.SetTexture("_BaseMap", moteTex);
            flashMat.SetColor("_BaseColor", new Color(1.0f, 0.85f, 0.35f, 1f));
            flashMat.SetFloat("_Surface", 1f);
            flashMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            flashMat.SetInt("_DstBlend", (int)BlendMode.One);
            flashMat.SetFloat("_ZWrite", 0f);
            flashMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            flashMat.renderQueue = 3100;
            EditorUtility.SetDirty(flashMat);

            flash.GetComponent<MeshRenderer>().sharedMaterial = flashMat;
            flash.SetActive(false);

            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("muzzleFlashObject").objectReferenceValue = flash;
            so.FindProperty("bulletInsertClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_RevolverBulletLoad.wav");
            so.ApplyModifiedPropertiesWithoutUndo();

            return ctrl;
        }

        private static void CreateWoodBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPos;
            cube.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static WeaponConfigSO BuildColtWeaponConfig(AudioClip shotClip, AudioClip reloadClip)
        {
            string path = SettingsDir + "/WeaponConfig_Colt1.asset";
            WeaponConfigSO cfg = AssetDatabase.LoadAssetAtPath<WeaponConfigSO>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<WeaponConfigSO>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            cfg.weaponId = "colt_1";
            cfg.displayName = "Colt .45";
            cfg.magazineCapacity = 6;
            cfg.reloadDurationSeconds = 1.55f;
            cfg.fireCooldownSeconds = 0.28f;
            cfg.damagePerShot = 1;
            cfg.fireClip = shotClip;
            cfg.reloadClip = reloadClip;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static BossDuelConfigSO BuildBoss1DuelConfig(AudioClip bossShotClip)
        {
            string path = SettingsDir + "/BossDuelConfig_Boss1.asset";
            BossDuelConfigSO cfg = AssetDatabase.LoadAssetAtPath<BossDuelConfigSO>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<BossDuelConfigSO>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            cfg.bossName = "BLACK JACK";
            cfg.readyDurationSeconds = 1.25f;
            cfg.steadyMinWaitSeconds = 0.25f;
            cfg.steadyMaxWaitSeconds = 3.6f;
            cfg.minReactionMs = 620;
            cfg.maxReactionMs = 720;
            string duelMp3Path = ProjectRoot + "/Audio/Ambience/duel.mp3";
            AudioImporter duelImp = AssetImporter.GetAtPath(duelMp3Path) as AudioImporter;
            if (duelImp != null)
            {
                var ss = duelImp.defaultSampleSettings;
                if (ss.loadType != AudioClipLoadType.Streaming)
                {
                    ss.loadType = AudioClipLoadType.Streaming;
                    duelImp.defaultSampleSettings = ss;
                    duelImp.SaveAndReimport();
                }
            }
            cfg.duelAmbienceClip = AssetDatabase.LoadAssetAtPath<AudioClip>(duelMp3Path);
            cfg.readyCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelReady.wav");
            cfg.steadyCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelSteady.wav");
            cfg.goCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelGo.wav");
            cfg.bossShotClip = bossShotClip;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static void BuildExpandedFrontierRanchAndAnimals(Transform parent, Terrain terrain, Transform playerRig)
        {
            var ranchRoot = new GameObject("ExpandedFrontierRanch");
            ranchRoot.transform.SetParent(parent, false);

            string bRoot = ProjectRoot + "/Art/Props/Buildings";
            string rRoot = ProjectRoot + "/Art/Props/Ranch";
            string aRoot = ProjectRoot + "/Art/Characters/Animals";
            string cRoot = ProjectRoot + "/Art/Props/Cover";

            // --- RICH FRONTIER BUILDINGS ALONG MAIN STREET & EXTENDED CURVED TRAIL ---
            // Dense Main Street Hero Buildings (Sheriff Office, Bank, Hotel with Balcony, Train Station)
            PlaceImportedProp(ranchRoot.transform, terrain, "SheriffOffice", bRoot + "/SheriffOffice/SheriffOffice.obj", bRoot + "/SheriffOffice/SheriffOffice_Albedo.png", null, MaterialsDir + "/Mat_SheriffOffice.mat", -14.2f, 10.5f, 90f, 13.8f, 0.10f, doubleSided: true);
            PlaceImportedProp(ranchRoot.transform, terrain, "HotelBalcon", bRoot + "/HotelBalcon/HotelBalcon.obj", bRoot + "/HotelBalcon/HotelBalcon_Albedo.png", null, MaterialsDir + "/Mat_HotelBalcon.mat", 14.8f, 27.0f, -90f, 14.2f, 0.10f, doubleSided: true);
            PlaceImportedProp(ranchRoot.transform, terrain, "Bank", bRoot + "/Bank/Bank.obj", bRoot + "/Bank/Bank_Albedo.png", null, MaterialsDir + "/Mat_Bank.mat", -13.8f, 32.5f, 90f, 15.5f, 0.10f, doubleSided: true);
            PlaceImportedProp(ranchRoot.transform, terrain, "TrainStation", bRoot + "/TrainStation/TrainStation.obj", bRoot + "/TrainStation/TrainStation_Albedo.png", null, MaterialsDir + "/Mat_TrainStation.mat", 24.0f, 84.0f, 175f, 15.0f, 0.10f, doubleSided: true);

            // Hay bales (Foin), extra Hitching Posts, Troughs & Dead Trees dressing the Ranch & Town
            string tpRoot = ProjectRoot + "/Art/Props/TownProps";
            PlaceImportedProp(ranchRoot.transform, terrain, "HitchingPost_Sheriff", tpRoot + "/HitchingPost/HitchingPost.obj", tpRoot + "/HitchingPost/HitchingPost_Albedo.png", null, MaterialsDir + "/Mat_HitchingPost.mat", -7.2f, 10.5f, 90f, 2.65f, 0.04f);
            PlaceImportedProp(ranchRoot.transform, terrain, "Abreuvoir_Hotel", tpRoot + "/Abreuvoir/Abreuvoir.obj", tpRoot + "/Abreuvoir/Abreuvoir_Albedo.png", null, MaterialsDir + "/Mat_Abreuvoir.mat", 7.8f, 26.5f, -90f, 2.35f, 0.04f);
            PlaceImportedProp(ranchRoot.transform, terrain, "Foin_Ranch1", tpRoot + "/Foin/Foin.obj", tpRoot + "/Foin/Foin_Albedo.png", null, MaterialsDir + "/Mat_Foin.mat", 26.5f, 52.8f, 18f, 2.2f, 0.04f);
            PlaceImportedProp(ranchRoot.transform, terrain, "Foin_Ranch2", tpRoot + "/Foin/Foin.obj", tpRoot + "/Foin/Foin_Albedo.png", null, MaterialsDir + "/Mat_Foin.mat", -6.8f, 59.5f, -32f, 2.4f, 0.04f);
            PlaceImportedProp(ranchRoot.transform, terrain, "ArbreMort_Ranch", tpRoot + "/ArbreMort1/ArbreMort1.obj", tpRoot + "/ArbreMort1/ArbreMort1_Albedo.png", null, MaterialsDir + "/Mat_ArbreMort1.mat", 20.5f, 47.5f, 64f, 5.8f, 0.08f);

            PlaceImportedProp(ranchRoot.transform, terrain, "GrandeGrange", bRoot + "/GrandeGrange/GrandeGrange.obj", bRoot + "/GrandeGrange/GrandeGrange_Albedo.png", null, MaterialsDir + "/Mat_GrandeGrange.mat", -6.5f, 69.5f, 125f, 16.0f, 0.12f, doubleSided: true);
            PlaceImportedProp(ranchRoot.transform, terrain, "PetiteCabane", bRoot + "/PetiteCabane/PetiteCabane.obj", bRoot + "/PetiteCabane/PetiteCabane_Albedo.png", null, MaterialsDir + "/Mat_PetiteCabane.mat", 14.5f, 80.5f, 165f, 11.5f, 0.10f, doubleSided: true);
            // Extra Western Buildings added for a richer frontier town!
            PlaceImportedProp(ranchRoot.transform, terrain, "Bergerie", bRoot + "/Bergerie/Bergerie.obj", bRoot + "/Bergerie/Bergerie_Albedo.png", null, MaterialsDir + "/Mat_Bergerie.mat", -12.5f, 55.5f, 102f, 14.5f, 0.10f, doubleSided: true);
            PlaceImportedProp(ranchRoot.transform, terrain, "VieilleCabane", bRoot + "/VieilleCabane/VieilleCabane.obj", bRoot + "/VieilleCabane/VieilleCabane_Albedo.png", null, MaterialsDir + "/Mat_VieilleCabane.mat", 23.5f, 44.5f, -72f, 11.8f, 0.10f, doubleSided: true);
            PlaceImportedProp(ranchRoot.transform, terrain, "Grange2", bRoot + "/Grange2/Grange2.obj", bRoot + "/Grange2/Grange2_Albedo.png", null, MaterialsDir + "/Mat_Grange2.mat", 42.5f, 69.5f, -135f, 15.5f, 0.12f, doubleSided: true);
            PlaceImportedProp(ranchRoot.transform, terrain, "CabaneAnimaux", bRoot + "/CabaneAnimaux/CabaneAnimaux.obj", bRoot + "/CabaneAnimaux/CabaneAnimaux_Albedo.png", null, MaterialsDir + "/Mat_CabaneAnimaux.mat", 32.5f, 79.5f, -162f, 12.2f, 0.10f, doubleSided: true);
            // Sawmill relocated cleanly to the far left outskirts near the railway
            PlaceImportedProp(ranchRoot.transform, terrain, "Scirie_Outskirts", bRoot + "/Scirie/Scirie.obj", bRoot + "/Scirie/Scirie_Albedo.png", null, MaterialsDir + "/Mat_Scirie.mat", -24.0f, 75.0f, 85f, 16.0f, 0.12f, doubleSided: true);

            // --- PIGSTY (ENCLOS A COCHONS) REPLACING THE SAWMILL ON THE RIGHT + 9 ANIMATED WANDERING PIGS! ---
            Vector3 pigstyCenter = new Vector3(31.5f, 0f, 57.5f);
            PlaceImportedProp(ranchRoot.transform, terrain, "EnclosCochons_Main", rRoot + "/EnclosCochons/EnclosCochons.obj", rRoot + "/EnclosCochons/EnclosCochons_Albedo.png", null, MaterialsDir + "/Mat_EnclosCochons.mat", pigstyCenter.x, pigstyCenter.z, -24f, 12.0f, 0.06f);

            (float dx, float dz, float yaw, float sc)[] pigOffsets =
            {
                (-2.6f, -2.2f,  45f, 1.42f),
                (-0.8f, -2.6f, 120f, 1.35f),
                ( 1.4f, -2.1f, -55f, 1.48f),
                (-2.8f,  0.2f,  80f, 1.32f),
                ( 0.0f,  0.0f, 165f, 1.45f),
                ( 2.4f,  0.4f, -95f, 1.38f),
                (-2.2f,  2.4f,  15f, 1.40f),
                ( 0.4f,  2.5f, -140f, 1.36f),
                ( 2.2f,  2.1f, -25f, 1.44f)
            };
            for (int i = 0; i < pigOffsets.Length; i++)
            {
                bool usePorc1 = (i % 2 == 0);
                string pObj = usePorc1 ? aRoot + "/Porc1/Porc1.obj" : aRoot + "/Porc2/Porc2.obj";
                string pAlb = usePorc1 ? aRoot + "/Porc1/Porc1_Albedo.png" : aRoot + "/Porc2/Porc2_Albedo.png";
                string pMat = usePorc1 ? MaterialsDir + "/Mat_Porc1.mat" : MaterialsDir + "/Mat_Porc2.mat";
                var po = pigOffsets[i];
                GameObject pig = PlaceImportedProp(ranchRoot.transform, terrain, $"Pig_{i + 1:00}", pObj, pAlb, null, pMat, pigstyCenter.x + po.dx, pigstyCenter.z + po.dz, po.yaw, po.sc, 0.02f);
                if (pig != null)
                {
                    var pw = pig.AddComponent<PigWanderAmbient>();
                    pw.Configure(pigstyCenter, new Vector2(3.1f, 3.1f), terrain);
                }
            }

            // Doghouse + Dog (Chien1) near the bend
            PlaceImportedProp(ranchRoot.transform, terrain, "NicheChien", rRoot + "/NicheChien/NicheChien.obj", rRoot + "/NicheChien/NicheChien_Albedo.png", null, MaterialsDir + "/Mat_NicheChien.mat", 11.2f, 43.2f, -65f, 1.75f, 0.03f);
            GameObject dog = PlaceImportedProp(ranchRoot.transform, terrain, "Animal_Chien1", aRoot + "/Chien1/Chien1.obj", aRoot + "/Chien1/Chien1_Albedo.png", null, MaterialsDir + "/Mat_Chien1.mat", 9.8f, 43.8f, -110f, 1.15f, 0.02f);
            if (dog != null) dog.AddComponent<AnimalIdleAmbient>();

            // Donkey (Ane) near the Bergerie on the left
            GameObject donkey = PlaceImportedProp(ranchRoot.transform, terrain, "Animal_Ane", aRoot + "/Ane/Ane.obj", aRoot + "/Ane/Ane_Albedo.png", null, MaterialsDir + "/Mat_Ane.mat", -4.2f, 56.5f, 118f, 1.65f, 0.02f);
            if (donkey != null) donkey.AddComponent<AnimalIdleAmbient>();

            // --- FLEEING HORSES (BEHIND FENCE -> REAR UP ON 2 HIND LEGS + NEIGH -> TURN 180° -> GALLOP WITH HOOFBEATS!) ---
            AudioClip horseNeigh = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HorseNeigh.wav");
            AudioClip horseGallop = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HorseGallop.wav");

            // Horse 1 stands BEHIND Decor_Fence_Right (x=10.6, z=9.8), facing the road (-90°), rears up, turns away from fence & gallops into open right plain!
            SpawnFleeingHorse(
                ranchRoot.transform, terrain, playerRig, "FleeingHorse_1_Town",
                ProjectRoot + "/Art/Characters/Cheval_1/cheval_1.obj", ProjectRoot + "/Art/Characters/Cheval_1/Cheval_1_Albedo.png", MaterialsDir + "/Mat_Cheval1_Flee.mat",
                startPos: new Vector3(10.6f, 0f, 9.8f), startYaw: -90f, scale: 1.15f,
                escapePath: new[] { new Vector3(16.0f, 0f, 7.5f), new Vector3(28.0f, 0f, 2.5f), new Vector3(52.0f, 0f, -8.0f) },
                neighClip: horseNeigh, gallopClip: horseGallop
            );
            SpawnFleeingHorse(
                ranchRoot.transform, terrain, playerRig, "FleeingHorse_2_Ranch",
                aRoot + "/Cheval2/Cheval2.obj", aRoot + "/Cheval2/Cheval2_Albedo.png", MaterialsDir + "/Mat_Cheval2.mat",
                startPos: new Vector3(-2.5f, 0f, 49.5f), startYaw: 135f, scale: 2.15f,
                escapePath: new[] { new Vector3(-4.5f, 0f, 52.0f), new Vector3(-16.0f, 0f, 62.0f), new Vector3(-48.0f, 0f, 70.0f) },
                neighClip: horseNeigh, gallopClip: horseGallop
            );
            SpawnFleeingHorse(
                ranchRoot.transform, terrain, playerRig, "FleeingHorse_3_Outpost",
                aRoot + "/Cheval2/Cheval2.obj", aRoot + "/Cheval2/Cheval2_Albedo.png", MaterialsDir + "/Mat_Cheval2.mat",
                startPos: new Vector3(26.5f, 0f, 73.5f), startYaw: -155f, scale: 2.15f,
                escapePath: new[] { new Vector3(34.0f, 0f, 74.5f), new Vector3(52.0f, 0f, 76.0f), new Vector3(82.0f, 0f, 74.0f) },
                neighClip: horseNeigh, gallopClip: horseGallop
            );

            // Wagon Wheel decor + Wave 4 & Wave 5 tactical cover (ALL strictly clear of the curved walking lane!)
            PlaceImportedProp(ranchRoot.transform, terrain, "Decor_Wheel_1", rRoot + "/Wheel/Wheel.obj", rRoot + "/Wheel/Wheel_Albedo.png", null, MaterialsDir + "/Mat_Wheel.mat", 2.8f, 56.5f, 18f, 1.55f, 0.03f);
            AddCoverCollider(PlaceImportedProp(ranchRoot.transform, terrain, "Cover_W4_Crates", cRoot + "/CratesSacks/CratesSacks.obj", cRoot + "/CratesSacks/CratesSacks_Albedo.png", null, MaterialsDir + "/Mat_CratesSacks.mat", 10.2f, 64.0f, 22f, 2.35f, 0.04f), new Vector3(0.95f, 0.58f, 0.72f));
            AddCoverCollider(PlaceImportedProp(ranchRoot.transform, terrain, "Cover_W4_Barrels", cRoot + "/BarrelsCrates/BarrelsCrates.obj", cRoot + "/BarrelsCrates/BarrelsCrates_Albedo.png", null, MaterialsDir + "/Mat_BarrelsCrates.mat", 21.8f, 57.6f, -35f, 2.35f, 0.04f), new Vector3(0.95f, 0.58f, 0.90f));
            AddCoverCollider(PlaceImportedProp(ranchRoot.transform, terrain, "Cover_W5_Wagon", cRoot + "/Wagon/Wagon.obj", cRoot + "/Wagon/Wagon_Albedo.png", null, MaterialsDir + "/Mat_Wagon.mat", 30.2f, 70.0f, -45f, 4.4f, 0.06f), new Vector3(0.95f, 0.42f, 0.44f));
            AddCoverCollider(PlaceImportedProp(ranchRoot.transform, terrain, "Cover_W5_Crates", cRoot + "/CratesSacks/CratesSacks.obj", cRoot + "/CratesSacks/CratesSacks_Albedo.png", null, MaterialsDir + "/Mat_CratesSacks.mat", 24.5f, 73.6f, 15f, 2.35f, 0.04f), new Vector3(0.95f, 0.58f, 0.72f));
        }

        private static void SpawnFleeingHorse(
            Transform parent, Terrain terrain, Transform playerRig, string name,
            string objPath, string albedoPath, string matPath,
            Vector3 startPos, float startYaw, float scale, Vector3[] escapePath,
            AudioClip neighClip, AudioClip gallopClip)
        {
            GameObject horse = PlaceImportedProp(parent, terrain, name, objPath, albedoPath, null, matPath, startPos.x, startPos.z, startYaw, scale, 0.02f);
            if (horse == null) return;
            horse.isStatic = false;
            var ctrl = horse.AddComponent<FleeingHorseController>();
            ctrl.Configure(escapePath, terrain, playerRig, neighClip, gallopClip, gunshotRadius: 28f, playerDist: 12.0f);
        }

        private static void BuildDressedRailwayAndSteamTrain(Transform parent, Terrain terrain)
        {
            var railRoot = new GameObject("WesternRailwayAndSteamTrain");
            railRoot.transform.SetParent(parent, false);

            // Railway runs gracefully across the valley foothills in the background (clearly visible from Main Street & Sawmill curve!)
            Vector3 trackStart = new Vector3(-115f, 0f, 98f);
            Vector3 trackEnd = new Vector3(135f, 0f, 82f);
            Vector3 trackMid = (trackStart + trackEnd) * 0.5f;
            Vector3 trackDir = (trackEnd - trackStart).normalized;
            float trackLen = Vector3.Distance(trackStart, trackEnd);
            Quaternion trackRot = Quaternion.LookRotation(trackDir, Vector3.up);
            float baseGroundY = terrain.SampleHeight(trackMid) + terrain.transform.position.y;

            // 1. Crushed Gravel Ballast Embankment
            Texture2D gravelAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/RailwayGravel_Albedo.png");
            Texture2D gravelNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/RailwayGravel_Normal.png");
            Material gravelMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_RailwayGravel.mat", gravelAlb, gravelNorm, new Color(0.88f, 0.80f, 0.70f, 1f), smoothness: 0.04f, tiling: new Vector2(4f, 65f));

            GameObject ballast = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ballast.name = "Railway_GravelBallast";
            ballast.transform.SetParent(railRoot.transform, false);
            ballast.transform.position = new Vector3(trackMid.x, baseGroundY + 0.15f, trackMid.z);
            ballast.transform.rotation = trackRot;
            ballast.transform.localScale = new Vector3(5.4f, 0.65f, trackLen);
            UnityEngine.Object.DestroyImmediate(ballast.GetComponent<Collider>());
            ballast.GetComponent<MeshRenderer>().sharedMaterial = gravelMat;

            // 2. Twin Iron Rails + Wooden Sleepers (Ties)
            Material ironMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_RailwayIron.mat", null, null, new Color(0.24f, 0.21f, 0.19f, 1f), smoothness: 0.45f);
            ironMat.SetFloat("_Metallic", 0.72f);
            Material tieMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_RailwayTimber.mat", null, null, new Color(0.24f, 0.15f, 0.09f, 1f), smoothness: 0.04f);

            foreach (float railOffsetX in new[] { -0.92f, 0.92f })
            {
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = railOffsetX < 0 ? "IronRail_Left" : "IronRail_Right";
                rail.transform.SetParent(railRoot.transform, false);
                rail.transform.position = new Vector3(trackMid.x, baseGroundY + 0.60f, trackMid.z) + (trackRot * Vector3.right) * railOffsetX;
                rail.transform.rotation = trackRot;
                rail.transform.localScale = new Vector3(0.14f, 0.16f, trackLen);
                UnityEngine.Object.DestroyImmediate(rail.GetComponent<Collider>());
                rail.GetComponent<MeshRenderer>().sharedMaterial = ironMat;
            }

            // Wooden Sleepers spaced cleanly along the visible valley section
            int tieCount = 95;
            for (int i = 0; i < tieCount; i++)
            {
                float u = i / (float)(tieCount - 1);
                Vector3 tp = Vector3.Lerp(trackStart, trackEnd, u);
                GameObject tie = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tie.name = $"Tie_{i:00}";
                tie.transform.SetParent(railRoot.transform, false);
                tie.transform.position = new Vector3(tp.x, baseGroundY + 0.50f, tp.z);
                tie.transform.rotation = trackRot;
                tie.transform.localScale = new Vector3(2.9f, 0.12f, 0.28f);
                UnityEngine.Object.DestroyImmediate(tie.GetComponent<Collider>());
                tie.GetComponent<MeshRenderer>().sharedMaterial = tieMat;
                tie.isStatic = true;
            }

            // 3. Natural Prairie Grass Tufts & Rocks dressing both edges of the gravel ballast!
            Mesh grassMesh = AssetDatabase.LoadAssetAtPath<Mesh>(EnvArtDir + "/Mesh_Sagebrush.asset");
            Texture2D grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/PrairieGrass_Alpha.png");
            Material grassMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_PrairieGrass.mat", grassTex, null, new Color(0.74f, 0.68f, 0.48f, 1f), smoothness: 0.02f, alphaClip: true, doubleSided: true);
            Mesh rockMesh = AssetDatabase.LoadAssetAtPath<Mesh>(EnvArtDir + "/Mesh_DesertRock.asset");
            Material rockMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_DesertBoulder.mat");

            System.Random rng = new System.Random(1891);
            Vector3 rightVec = trackRot * Vector3.right;
            for (int i = 0; i < 64; i++)
            {
                float u = Mathf.Lerp(0.12f, 0.88f, (float)rng.NextDouble());
                float side = (i % 2 == 0) ? -1f : 1f;
                float lat = side * Mathf.Lerp(2.7f, 5.2f, (float)rng.NextDouble());
                Vector3 wp = Vector3.Lerp(trackStart, trackEnd, u) + rightVec * lat;
                wp.y = terrain.SampleHeight(wp) + terrain.transform.position.y - 0.04f;

                var g = new GameObject($"RailGrass_{i:00}");
                g.transform.SetParent(railRoot.transform, false);
                g.transform.position = wp;
                g.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float s = Mathf.Lerp(0.75f, 1.45f, (float)rng.NextDouble());
                g.transform.localScale = new Vector3(s, s * 0.85f, s);
                g.isStatic = true;
                g.AddComponent<MeshFilter>().sharedMesh = grassMesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = grassMat;

                if (i % 3 == 0 && rockMesh != null && rockMat != null)
                {
                    var rk = new GameObject($"RailStone_{i:00}");
                    rk.transform.SetParent(railRoot.transform, false);
                    rk.transform.position = wp + rightVec * (side * 0.6f) + Vector3.up * 0.14f;
                    rk.transform.localScale = Vector3.one * Mathf.Lerp(0.28f, 0.65f, (float)rng.NextDouble());
                    rk.isStatic = true;
                    rk.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                    rk.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
                }
            }

            // 4. Animated Steam Train + Billowing Chimney Smoke Plume!
            var trainContainer = new GameObject("SteamTrain_MovingRoot");
            trainContainer.transform.SetParent(railRoot.transform, false);

            string trainDir = ProjectRoot + "/Art/Props/Train";
            GameObject trainModel = AssetDatabase.LoadAssetAtPath<GameObject>(trainDir + "/Train.obj");
            if (trainModel != null)
            {
                Texture2D trainAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(trainDir + "/Train_Albedo.png");
                Material trainMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_SteamTrain.mat", trainAlb, null, new Color(0.95f, 0.90f, 0.85f, 1f), smoothness: 0.18f, doubleSided: true);
                trainMat.SetTexture("_BumpMap", null);
                trainMat.DisableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(trainMat);

                GameObject trainVisual = (GameObject)PrefabUtility.InstantiatePrefab(trainModel);
                trainVisual.name = "Train_3DModel";
                trainVisual.transform.SetParent(trainContainer.transform, false);
                trainVisual.transform.localPosition = new Vector3(0f, 0.66f, 0f);
                // Flipped 180° (-90° Y) so the STEAM LOCOMOTIVE leads at the front and pulls the wagons!
                trainVisual.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                trainVisual.transform.localScale = Vector3.one * 44f;
                foreach (MeshRenderer mr in trainVisual.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterial = trainMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                }
            }

            // Billowing Locomotive Chimney Smoke ParticleSystem
            var smokeGo = new GameObject("LocomotiveSmokePlume");
            smokeGo.transform.SetParent(trainContainer.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 5.4f, 15.5f); // Front locomotive smokestack
            ParticleSystem smokePs = smokeGo.AddComponent<ParticleSystem>();
            var smMain = smokePs.main;
            smMain.loop = true;
            smMain.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 6.5f);
            smMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            smMain.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            smMain.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.88f, 0.82f, 0.65f), new Color(0.72f, 0.68f, 0.64f, 0.45f));
            smMain.maxParticles = 140;
            smMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var smEm = smokePs.emission;
            smEm.rateOverTime = 24f;
            var smShape = smokePs.shape;
            smShape.shapeType = ParticleSystemShapeType.Cone;
            smShape.angle = 18f;
            smShape.radius = 0.35f;
            smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var smSize = smokePs.sizeOverLifetime;
            smSize.enabled = true;
            smSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 2.6f)));

            Material dustMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_DustMote.mat");
            smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMat;

            var trainCtrl = railRoot.AddComponent<SteamTrainController>();
            SerializedObject tcSo = new SerializedObject(trainCtrl);
            tcSo.FindProperty("trainRoot").objectReferenceValue = trainContainer.transform;
            tcSo.FindProperty("startPoint").vector3Value = new Vector3(trackStart.x, baseGroundY, trackStart.z);
            tcSo.FindProperty("endPoint").vector3Value = new Vector3(trackEnd.x, baseGroundY, trackEnd.z);
            tcSo.FindProperty("speedMetersPerSec").floatValue = 14.5f;
            tcSo.FindProperty("initialDelaySeconds").floatValue = 14f;
            tcSo.FindProperty("smokeParticles").objectReferenceValue = smokePs;
            tcSo.FindProperty("distantWhistleClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_TrainWhistle.wav");
            tcSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildLevel1CoverProps(Transform parent, Terrain terrain)
        {
            var coverRoot = new GameObject("Level1_TacticalCoverProps");
            coverRoot.transform.SetParent(parent, false);
            string cRoot = ProjectRoot + "/Art/Props/Cover";

            // Wave 1 cover (solid BoxColliders block bullets when enemies duck behind them!)
            AddCoverCollider(PlaceImportedProp(coverRoot.transform, terrain, "Cover_W1_Barrels", cRoot + "/BarrelsCrates/BarrelsCrates.obj", cRoot + "/BarrelsCrates/BarrelsCrates_Albedo.png", null, MaterialsDir + "/Mat_BarrelsCrates.mat", 5.2f, 14.3f, -22f, 2.35f, 0.04f), new Vector3(0.95f, 0.58f, 0.90f));
            AddCoverCollider(PlaceImportedProp(coverRoot.transform, terrain, "Cover_W1_Crates", cRoot + "/CratesSacks/CratesSacks.obj", cRoot + "/CratesSacks/CratesSacks_Albedo.png", null, MaterialsDir + "/Mat_CratesSacks.mat", -4.6f, 17.3f, 18f, 2.25f, 0.04f), new Vector3(0.95f, 0.58f, 0.72f));
            PlaceImportedProp(coverRoot.transform, terrain, "Decor_Fence_Left", cRoot + "/Fence/Fence.obj", cRoot + "/Fence/Fence_Albedo.png", null, MaterialsDir + "/Mat_Fence.mat", -7.8f, 11.5f, 88f, 4.2f, 0.04f);
            PlaceImportedProp(coverRoot.transform, terrain, "Decor_Fence_Right", cRoot + "/Fence/Fence.obj", cRoot + "/Fence/Fence_Albedo.png", null, MaterialsDir + "/Mat_Fence.mat", 7.8f, 10.5f, -86f, 4.2f, 0.04f);

            // Wave 2 cover (solid Wagon & Barrels block line-of-sight!)
            AddCoverCollider(PlaceImportedProp(coverRoot.transform, terrain, "Cover_W2_Wagon", cRoot + "/Wagon/Wagon.obj", cRoot + "/Wagon/Wagon_Albedo.png", null, MaterialsDir + "/Mat_Wagon.mat", 4.6f, 31.0f, -34f, 4.6f, 0.06f), new Vector3(0.95f, 0.42f, 0.44f));
            AddCoverCollider(PlaceImportedProp(coverRoot.transform, terrain, "Cover_W2_Barrels", cRoot + "/BarrelsCrates/BarrelsCrates.obj", cRoot + "/BarrelsCrates/BarrelsCrates_Albedo.png", null, MaterialsDir + "/Mat_BarrelsCrates.mat", -5.0f, 33.4f, 28f, 2.35f, 0.04f), new Vector3(0.95f, 0.58f, 0.90f));
            PlaceImportedProp(coverRoot.transform, terrain, "Decor_W2_Firewood", cRoot + "/Firewood/Firewood.obj", cRoot + "/Firewood/Firewood_Albedo.png", null, MaterialsDir + "/Mat_Firewood.mat", -8.4f, 36.2f, 12f, 2.2f, 0.04f);

            // Wave 3 cover (pushed cleanly onto the road shoulders so the hero NEVER clips crates when turning!)
            AddCoverCollider(PlaceImportedProp(coverRoot.transform, terrain, "Cover_W3_CratesRight", cRoot + "/CratesSacks/CratesSacks.obj", cRoot + "/CratesSacks/CratesSacks_Albedo.png", null, MaterialsDir + "/Mat_CratesSacks.mat", 8.2f, 44.2f, -25f, 2.35f, 0.04f), new Vector3(0.95f, 0.58f, 0.72f));
            AddCoverCollider(PlaceImportedProp(coverRoot.transform, terrain, "Cover_W3_BarrelsLeft", cRoot + "/BarrelsCrates/BarrelsCrates.obj", cRoot + "/BarrelsCrates/BarrelsCrates_Albedo.png", null, MaterialsDir + "/Mat_BarrelsCrates.mat", -5.2f, 45.6f, 20f, 2.35f, 0.04f), new Vector3(0.95f, 0.58f, 0.90f));
        }

        private static void AddCoverCollider(GameObject go, Vector3 normalizedSize)
        {
            if (go == null) return;
            var bc = go.AddComponent<BoxCollider>();
            // Waist-high cover collider so crouched enemies are protected while standing/peeking enemies are clearly shootable!
            Vector3 coverBox = new Vector3(normalizedSize.x * 0.85f, normalizedSize.y * 0.72f, normalizedSize.z * 0.85f);
            bc.size = coverBox;
            bc.center = new Vector3(0f, coverBox.y * 0.5f, 0f);
        }

        private static Material CreateAnimatedCharacterMaterial(string matPath, Texture2D albedo)
        {
            Shader charShader = Shader.Find("Dustland/WesternCharacterAnimated");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(charShader != null ? charShader : Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (charShader != null)
            {
                mat.shader = charShader;
            }
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", new Color(0.95f, 0.90f, 0.85f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Transform SpawnHeroForIntro(Transform parent, Terrain terrain, Vector3 pos, string objName)
        {
            string heroDir = ProjectRoot + "/Art/Characters/Hero";
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(heroDir + "/Hero.obj");
            if (model == null) return null;

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(heroDir + "/Hero_Albedo.png");
            Material mat = CreateAnimatedCharacterMaterial(MaterialsDir + "/Mat_Hero.mat", albedo);

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = objName;
            go.transform.SetParent(parent, false);
            float y = terrain.SampleHeight(pos) + terrain.transform.position.y;
            go.transform.position = new Vector3(pos.x, y - 0.02f, pos.z);
            go.transform.localScale = Vector3.one * 1.88f;

            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
            return go.transform;
        }

        private static void AddBuildingMeshColliders(string buildingName)
        {
            GameObject b = GameObject.Find(buildingName);
            if (b == null) return;
            foreach (MeshFilter mf in b.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                if (mf.gameObject.GetComponent<MeshCollider>() == null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
        }

        private static float SampleSaloonBalconyY(string buildingName, float wx, float wz, float fallbackY)
        {
            GameObject b = GameObject.Find(buildingName);
            if (b == null) return fallbackY;
            var tempCols = new List<MeshCollider>();
            foreach (MeshFilter mf in b.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh != null && mf.gameObject.GetComponent<MeshCollider>() == null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    tempCols.Add(mc);
                }
            }
            Physics.SyncTransforms();

            float foundY = fallbackY;
            MeshCollider[] cols = b.GetComponentsInChildren<MeshCollider>();
            // Raycast downward from below the roof (y=5.1m) to find the exact 2nd-floor wooden balcony deck!
            Ray ray = new Ray(new Vector3(wx, 5.1f, wz), Vector3.down);
            float best = -999f;
            foreach (MeshCollider mc in cols)
            {
                if (mc.Raycast(ray, out RaycastHit hit, 5.0f) && hit.point.y > 1.8f && hit.point.y < 4.5f && hit.point.y > best)
                {
                    best = hit.point.y;
                }
            }
            if (best > 1.8f) foundY = best;

            for (int i = 0; i < tempCols.Count; i++) UnityEngine.Object.DestroyImmediate(tempCols[i]);
            Physics.SyncTransforms();
            Debug.Log($"[DustlandProjectBuilder] SampleSaloonBalconyY '{buildingName}' -> {foundY:F2}m");
            return foundY;
        }

        private static Vector3 SampleBuildingRoofPoint(string buildingName, float targetX, float targetZ, float fallbackY)
        {
            GameObject b = GameObject.Find(buildingName);
            if (b == null)
            {
                Debug.LogWarning($"[DustlandProjectBuilder] Roof sampling: building '{buildingName}' not found; using fallback Y={fallbackY}");
                return new Vector3(targetX, fallbackY, targetZ);
            }

            var tempCols = new List<MeshCollider>();
            foreach (MeshFilter mf in b.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var existingMc = mf.gameObject.GetComponent<MeshCollider>();
                if (existingMc == null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    tempCols.Add(mc);
                }
            }
            Physics.SyncTransforms();

            Vector3 bCenter = b.transform.position;
            Vector3 result = new Vector3(targetX, fallbackY, targetZ);
            bool found = false;

            MeshCollider[] allCols = b.GetComponentsInChildren<MeshCollider>();
            // Try target (x,z) first; if slightly off the roof edge, step inward toward building center until hitting solid roof (> 3.5m high)
            for (int step = 0; step <= 12; step++)
            {
                float t = step / 12f;
                float sx = Mathf.Lerp(targetX, bCenter.x, t);
                float sz = Mathf.Lerp(targetZ, bCenter.z, t);
                Ray ray = new Ray(new Vector3(sx, 35f, sz), Vector3.down);
                float bestY = -999f;
                foreach (MeshCollider mc in allCols)
                {
                    if (mc.Raycast(ray, out RaycastHit hit, 40f) && hit.point.y > bestY)
                    {
                        bestY = hit.point.y;
                    }
                }
                if (bestY > 3.5f)
                {
                    // Sink 0.08m so cowboy boots sit 100% firmly planted on roof shingles (zero floating!)
                    result = new Vector3(sx, bestY - 0.08f, sz);
                    found = true;
                    break;
                }
            }

            for (int i = 0; i < tempCols.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(tempCols[i]);
            }
            Physics.SyncTransforms();

            Debug.Log($"[DustlandProjectBuilder] Roof sample '{buildingName}' req=({targetX:F1},{targetZ:F1}) -> placed={result} (hit={found})");
            return result;
        }

        private static OutlawTarget SpawnOutlaw(
            Transform parent, Terrain terrain, string objName,
            string objPath, string albedoPath, string matPath,
            float scale, int hp, bool isBoss, int damage, float runSpeed,
            Vector3 behindBuilding, Vector3 alleyExit, Vector3 coverSpot, Vector3 flankSpot, float delaySec,
            float sidePeek = 0f, bool rooftop = false, Vector3? roofOutwardDir = null, float balconyY = -1f)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
            if (model == null) return null;

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            Material mat = CreateAnimatedCharacterMaterial(matPath, albedo);

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = objName;
            go.transform.SetParent(parent, false);
            float y = rooftop
                ? behindBuilding.y
                : terrain.SampleHeight(behindBuilding) + terrain.transform.position.y - 0.02f;
            go.transform.position = new Vector3(behindBuilding.x, y, behindBuilding.z);
            go.transform.localScale = Vector3.one * scale;

            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }

            // Visible 3D Revolver + Muzzle Flash under EnemyWeaponPivot so rooftop snipers pitch their aim DOWN toward the player!
            var weaponPivot = new GameObject("EnemyWeaponPivot");
            weaponPivot.transform.SetParent(go.transform, false);
            weaponPivot.transform.localPosition = new Vector3(0.22f, 0.71f, 0.14f);

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flash.name = "EnemyMuzzleFlash";
            flash.transform.SetParent(weaponPivot.transform, false);
            flash.transform.localPosition = new Vector3(0f, 0.01f, 0.28f);
            flash.transform.localScale = Vector3.one * 0.24f;
            UnityEngine.Object.DestroyImmediate(flash.GetComponent<Collider>());
            Material flashMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_MuzzleFlash.mat");
            if (flashMat != null) flash.GetComponent<MeshRenderer>().sharedMaterial = flashMat;
            flash.SetActive(false);

            GameObject coltModel = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectRoot + "/Art/Weapons/Colt1/Colt1.obj");
            Material coltMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_Colt1.mat");
            if (coltModel != null)
            {
                GameObject gun = (GameObject)PrefabUtility.InstantiatePrefab(coltModel);
                gun.name = "EnemyRevolver";
                gun.transform.SetParent(weaponPivot.transform, false);
                gun.transform.localPosition = new Vector3(0f, -0.01f, 0.10f);
                gun.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                gun.transform.localScale = Vector3.one * 0.28f;
                if (coltMat != null)
                {
                    foreach (MeshRenderer gmr in gun.GetComponentsInChildren<MeshRenderer>())
                        gmr.sharedMaterial = coltMat;
                }
            }

            var target = go.AddComponent<OutlawTarget>();

            // Generous, fair two-zone hitboxes for responsive 180° mobile gyro shooting:
            // Body (torso/legs) + Head (instant headshot kill!)
            var bodyHbGo = new GameObject("BodyHitbox");
            bodyHbGo.transform.SetParent(go.transform, false);
            bodyHbGo.transform.localPosition = new Vector3(0f, 0.44f, 0f);
            var bodyCol = bodyHbGo.AddComponent<CapsuleCollider>();
            bodyCol.radius = 0.34f;
            bodyCol.height = 0.82f;
            bodyHbGo.AddComponent<OutlawHitbox>().Configure(target, head: false);

            var headHbGo = new GameObject("HeadHitbox");
            headHbGo.transform.SetParent(go.transform, false);
            headHbGo.transform.localPosition = new Vector3(0f, 0.90f, 0f);
            var headCol = headHbGo.AddComponent<SphereCollider>();
            headCol.radius = 0.22f;
            headHbGo.AddComponent<OutlawHitbox>().Configure(target, head: true);

            target.ConfigureTactical(hp, isBoss, damage, runSpeed, behindBuilding, alleyExit, coverSpot, flankSpot, delaySec, sidePeek, rooftop);
            AudioClip bodyFallSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_BodyFall.wav");
            SerializedObject tso = new SerializedObject(target);
            tso.FindProperty("muzzleFlashObject").objectReferenceValue = flash;
            tso.FindProperty("weaponPivotTransform").objectReferenceValue = weaponPivot.transform;
            tso.FindProperty("bodyHitboxTransform").objectReferenceValue = bodyHbGo.transform;
            tso.FindProperty("headHitboxTransform").objectReferenceValue = headHbGo.transform;
            tso.FindProperty("bodyFallClip").objectReferenceValue = bodyFallSfx;
            SerializedProperty gruntProp = tso.FindProperty("hurtGruntClips");
            if (gruntProp != null)
            {
                gruntProp.arraySize = 0; // Handled cleanly in 2D with anti-repeat & silent quick-kill logic in Level1RailController
            }
            if (roofOutwardDir.HasValue)
            {
                tso.FindProperty("roofFallOutwardDir").vector3Value = roofOutwardDir.Value;
            }
            tso.FindProperty("balconyLandingY").floatValue = balconyY;
            tso.ApplyModifiedPropertiesWithoutUndo();

            return target;
        }

        private static void CreateCrosshairBar(Transform parent, Vector2 size, Color color, float rotZ)
        {
            var bar = new GameObject("Bar");
            bar.transform.SetParent(parent, false);
            var img = bar.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        }

        // =========================================================================
        // 6B. SCENE 03: LEVEL 2 — PLAINES DE L'OUEST (2X LONGER, 2-4 RANDOM ENEMIES/WAVE)
        // =========================================================================
        private static void BuildLevel2PlainsScene(
            TMP_FontAsset font,
            GameObject gameManagerPrefab,
            TumbleweedController tumbleweedPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PrefabUtility.InstantiatePrefab(gameManagerPrefab);
            CreateEventSystem();

            // --- 1. SUN-DRENCHED WESTERN PLAINS LIGHTING & SKY (Call of Juarez Plains atmosphere) ---
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_WesternGoldenSky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.62f, 0.72f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.76f, 0.62f, 0.44f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.28f, 0.18f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.86f, 0.74f, 0.56f, 1f);
            RenderSettings.fogDensity = 0.0020f;

            var sunGo = new GameObject("WesternPlainsSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.90f, 0.72f, 1f);
            sun.intensity = 2.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.76f;
            sunGo.transform.rotation = Quaternion.Euler(32f, 132f, 0f);
            RenderSettings.sun = sun;

            var bounceGo = new GameObject("PlainsSkyBounceLight");
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.60f, 0.72f, 0.88f, 1f);
            bounce.intensity = 0.40f;
            bounce.shadows = LightShadows.None;
            bounceGo.transform.rotation = Quaternion.Euler(42f, -40f, 0f);

            BuildWesternPostProcessingVolume();

            // Winding ~210m Plains & Open Rocky Canyon Trail Waypoints (11 waves!)
            Vector3[] waypoints =
            {
                new Vector3(  0.0f, 0f,  12.0f), // 0: Wave 1 — Canyon Entry & Windmill Ridge
                new Vector3( -5.5f, 0f,  29.0f), // 1: Wave 2 — Boulder Bend
                new Vector3(  2.5f, 0f,  46.5f), // 2: Wave 3 — Gnarled Tree Crossing
                new Vector3( 11.5f, 0f,  63.0f), // 3: Wave 4 — Sandstone Overhangs
                new Vector3(  7.0f, 0f,  81.0f), // 4: Wave 5 — Abandoned Wagon Ambush
                new Vector3( -4.0f, 0f,  98.5f), // 5: Wave 6 — Prairie Fence Hollow
                new Vector3(-13.5f, 0f, 116.5f), // 6: Wave 7 — Entrée du Canyon
                new Vector3( -8.5f, 0f, 135.0f), // 7: Wave 8 — Gorge Rocailleuse
                new Vector3( -3.0f, 0f, 154.0f), // 8: Wave 9 — Défilé des Blocs
                new Vector3( -1.0f, 0f, 173.0f), // 9: Wave 10 — Corniches du Canyon
                new Vector3(  0.0f, 0f, 192.0f)  // 10: Wave 11 — Sortie du Canyon (+ Duel El Diablo!)
            };

            var envRoot = new GameObject("WesternPlainsEnvironment");
            Terrain terrain = BuildLevel2PlainsTerrain(envRoot.transform, waypoints);
            BuildWesternMountainRanges(envRoot.transform, 210f);
            BuildVolumetricCloudLayers(envRoot.transform);
            BuildDesertDustParticles(envRoot.transform);

            // --- 2. PLAYER RIG (180° GYRO AIM + FIRST-PERSON COLT 1) ---
            var playerRig = new GameObject("PlayerRig");
            Vector3 startPos = new Vector3(0f, 0f, -6.0f);
            float startGroundY = terrain.SampleHeight(startPos) + terrain.transform.position.y;
            playerRig.transform.position = new Vector3(startPos.x, startGroundY + 1.75f, startPos.z);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerRig.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 750f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            Transform heroIntroL2 = SpawnHeroForIntro(envRoot.transform, terrain, new Vector3(-2.3f, 0f, -10.5f), "Hero_IntroCharacter_L2");
            Transform fallenHeroBody = SpawnHeroForIntro(envRoot.transform, terrain, new Vector3(0f, 0f, -18f), "Hero_FallenDeathBody");
            if (fallenHeroBody != null) fallenHeroBody.gameObject.SetActive(false);

            FirstPersonColtController coltCtrl = BuildFirstPersonColtRig(camGo.transform);

            // 3D Wooden WANTED Board for Boss 2 (EL DIABLO — $1500) at the start of Level 2!
            Transform posterTransformL2 = BuildWantedBoard(
                envRoot.transform, terrain, new Vector3(-1.35f, 0f, -6.2f),
                UiArtDir + "/Wanted_Boss2.png", MaterialsDir + "/Mat_WantedPoster_Boss2.mat", "WantedBoard_Boss2"
            );

            // --- 3. LEVEL 2 WESTERN PLAINS PROPS (SANDSTONE LEDGES, WINDMILL, TREES, FENCES, GRASS, HORSES) ---
            BuildLevel2PlainsProps(envRoot.transform, terrain, waypoints, playerRig.transform);

            // Tumbleweeds drifting across the open Western plains
            if (tumbleweedPrefab != null)
            {
                var spawnerGo = new GameObject("TumbleweedSpawner");
                spawnerGo.transform.SetParent(envRoot.transform, false);
                var spawner = spawnerGo.AddComponent<TumbleweedSpawner>();
                SerializedObject sso = new SerializedObject(spawner);
                sso.FindProperty("tumbleweedPrefab").objectReferenceValue = tumbleweedPrefab;
                sso.FindProperty("terrain").objectReferenceValue = terrain;
                sso.ApplyModifiedPropertiesWithoutUndo();
            }

            // --- 4. 9 RANDOMIZED WAVES (EACH WITH 4 TACTICAL SLOTS -> SPAWNS 2 TO 4 RANDOMLY!) + BOSS 2 ---
            var enemiesRoot = new GameObject("Level2_PlainsEnemies");
            string e1Obj = ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj";
            string e1Alb = ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png";
            string e1Mat = MaterialsDir + "/Mat_Enemy1.mat";
            string e2Obj = ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj";
            string e2Alb = ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png";
            string e2Mat = MaterialsDir + "/Mat_Enemy2.mat";

            string[] waveTitles =
            {
                "VAGUE 1 — ENTRÉE DES PLAINES",
                "VAGUE 2 — DÉFILÉ DES ROCHERS",
                "VAGUE 3 — ARBRE MORT",
                "VAGUE 4 — FALAISES DE GRÈS",
                "VAGUE 5 — CHARIOT ABANDONNÉ",
                "VAGUE 6 — CLÔTURE DE LA PRAIRIE",
                "VAGUE 7 — ENTRÉE DU CANYON",
                "VAGUE 8 — GORGE ROCAILLEUSE",
                "VAGUE 9 — DÉFILÉ DES BLOCS",
                "VAGUE 10 — CORNICHES DU CANYON",
                "VAGUE 11 — SORTIE DU CANYON"
            };

            Mesh rockMesh = AssetDatabase.LoadAssetAtPath<Mesh>(EnvArtDir + "/Mesh_DesertRock.asset");
            Material rockMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_DesertBoulder.mat");
            var waveTargets = new OutlawTarget[waypoints.Length][];

            for (int w = 0; w < waypoints.Length; w++)
            {
                Vector3 wp = waypoints[w];
                Vector3 fwd = (w + 1 < waypoints.Length)
                    ? (waypoints[w + 1] - wp).normalized
                    : Vector3.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                // 4 distinct tactical ambush slots per wave along the ROAD SHOULDERS (never inside canyon walls!)
                // Random wave spawner picks 2 to 4 of these every run!
                bool inCanyonWave = (wp.z >= 115f);
                float baseLat = inCanyonWave ? 3.8f : 6.4f;
                float farLat = inCanyonWave ? 3.2f : 5.6f;
                (float fwdDist, float latDist, float peek, float delay, bool useE2)[] slots =
                {
                    (12.0f, -baseLat,  0.95f, 0.00f, (w % 2 == 0)),
                    (13.2f,  baseLat, -0.95f, 0.35f, (w % 2 != 0)),
                    (16.8f, -farLat,   0.85f, 0.70f, true),
                    (17.5f,  farLat,  -0.85f, 1.05f, false)
                };

                // ONLY classic natural boulders for roadside cover (ZERO 4-column Sandstone2 on the road!)
                string drRoot = ProjectRoot + "/Art/Props/DesertRocks";
                (string obj, string alb, string mat, float sc)[] coverRockPool =
                {
                    (drRoot + "/Sandstone1/Sandstone1.obj", drRoot + "/Sandstone1/Sandstone1_Albedo.png", MaterialsDir + "/Mat_Sandstone1.mat", 2.6f),
                    (drRoot + "/DesertStone/DesertStone.obj", drRoot + "/DesertStone/DesertStone_Albedo.png", MaterialsDir + "/Mat_DesertStone.mat", 2.5f),
                    (drRoot + "/DesertStones/DesertStones.obj", drRoot + "/DesertStones/DesertStones_Albedo.png", MaterialsDir + "/Mat_DesertStones.mat", 2.7f)
                };

                waveTargets[w] = new OutlawTarget[slots.Length];
                for (int s = 0; s < slots.Length; s++)
                {
                    var sl = slots[s];
                    float sideSign = Mathf.Sign(sl.latDist);
                    float spawnOffset = inCanyonWave ? 2.0f : 6.0f;
                    Vector3 coverPos = wp + fwd * sl.fwdDist + right * sl.latDist;
                    Vector3 flankPos = coverPos - right * (sideSign * 1.6f) + fwd * 0.8f;
                    Vector3 behindPos = coverPos + right * (sideSign * spawnOffset) + fwd * 2.0f;
                    Vector3 alleyPos = coverPos + right * (sideSign * (spawnOffset * 0.5f)) + fwd * 1.0f;

                    // In Canyon waves (Waves 8-11), slot 3 perches on a grounded solid Sandstone1 ROCK BLOCK and falls when killed!
                    if (w >= 7 && s == 3)
                    {
                        float sniperSide = (w % 2 == 0) ? -1f : 1f;
                        var ledgeRk = coverRockPool[0]; // Solid chunky Sandstone1 block
                        Vector3 ledgePos = wp + fwd * 15.6f + right * (sniperSide * 5.4f);
                        GameObject rockLedge = PlaceImportedProp(
                            envRoot.transform, terrain, $"CanyonSniperRock_W{w + 1}",
                            ledgeRk.obj, ledgeRk.alb, null, ledgeRk.mat,
                            ledgePos.x, ledgePos.z, (w * 53f) % 360f, 5.4f, 0.95f
                        );
                        float ledgeTopY = terrain.SampleHeight(ledgePos) + terrain.transform.position.y + 2.5f;
                        if (rockLedge != null)
                        {
                            var mrs = rockLedge.GetComponentsInChildren<MeshRenderer>();
                            if (mrs != null && mrs.Length > 0)
                            {
                                Bounds b = mrs[0].bounds;
                                for (int m = 1; m < mrs.Length; m++) b.Encapsulate(mrs[m].bounds);
                                ledgeTopY = b.max.y - 0.18f;
                            }
                            // NO invisible BoxCollider on sniper pedestal so bullets NEVER get blocked in front of the sniper!
                        }
                        Vector3 perchPos = new Vector3(ledgePos.x, ledgeTopY, ledgePos.z);
                        Vector3 fallDir = (-right * sniperSide * 0.82f - fwd * 0.56f).normalized;
                        waveTargets[w][s] = SpawnOutlaw(
                            enemiesRoot.transform, terrain, $"CanyonRockSniper_W{w + 1}",
                            (w % 2 == 0) ? e2Obj : e1Obj,
                            (w % 2 == 0) ? e2Alb : e1Alb,
                            (w % 2 == 0) ? e2Mat : e1Mat,
                            scale: 2.02f,
                            hp: 2,
                            isBoss: false,
                            damage: 12,
                            runSpeed: 3.4f,
                            behindBuilding: perchPos,
                            alleyExit: perchPos,
                            coverSpot: perchPos,
                            flankSpot: perchPos,
                            delaySec: 0.45f,
                            sidePeek: 0f,
                            rooftop: true,
                            roofOutwardDir: fallDir
                        );
                        continue;
                    }

                    // Place varied classic natural desert boulders on the shoulders & inside the canyon for real rock cover!
                    if (s < 2 || (inCanyonWave && s == 2))
                    {
                        var rk = coverRockPool[(w + s) % coverRockPool.Length];
                        Vector3 boulderPos = coverPos - fwd * 1.65f;
                        float rkScale = inCanyonWave ? rk.sc * 1.15f : rk.sc;
                        GameObject rockCover = PlaceImportedProp(envRoot.transform, terrain, $"DesertCoverRock_W{w + 1}_{s + 1}", rk.obj, rk.alb, null, rk.mat, boulderPos.x, boulderPos.z, (w * 67f + s * 113f) % 360f, rkScale, 0.35f);
                        AddCoverCollider(rockCover, new Vector3(0.75f, 0.42f, 0.70f));
                    }

                    waveTargets[w][s] = SpawnOutlaw(
                        enemiesRoot.transform, terrain, $"PlainsOutlaw_W{w + 1}_{s + 1}",
                        sl.useE2 ? e2Obj : e1Obj,
                        sl.useE2 ? e2Alb : e1Alb,
                        sl.useE2 ? e2Mat : e1Mat,
                        scale: 2.02f,
                        hp: (w >= 5 && s >= 2) ? 3 : 2,
                        isBoss: false,
                        damage: 12,
                        runSpeed: 4.35f,
                        behindBuilding: behindPos,
                        alleyExit: alleyPos,
                        coverSpot: coverPos,
                        flankSpot: flankPos,
                        delaySec: sl.delay,
                        sidePeek: sl.peek
                    );
                }
            }

            // End-of-Level 2 Boss (EL DIABLO) rides in ON HORSEBACK from deep inside the Canyon, jumps off, pats horse away!
            Vector3 finalWp = waypoints[waypoints.Length - 1];
            Vector3 boss2Stand = finalWp + new Vector3(0.5f, 0f, 11.5f);
            Vector3 boss2MountSpawn = finalWp + new Vector3(1.5f, 0f, 38.0f);
            Vector3 boss2MountEscape = finalWp + new Vector3(14.5f, 0f, 34.0f);

            GameObject boss2HorseGo = PlaceImportedProp(
                envRoot.transform, terrain, "Boss2_CanyonHorse",
                ProjectRoot + "/Art/Characters/Cheval_1/cheval_1.obj",
                ProjectRoot + "/Art/Characters/Cheval_1/Cheval_1_Albedo.png",
                null, MaterialsDir + "/Mat_Cheval1_Flee.mat",
                boss2MountSpawn.x, boss2MountSpawn.z, 180f, 1.22f, 0.02f
            );
            if (boss2HorseGo != null)
            {
                boss2HorseGo.isStatic = false;
                boss2HorseGo.SetActive(false);
            }

            OutlawTarget level2Boss = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Boss2_ElDiablo",
                ProjectRoot + "/Art/Characters/Boss1/Boss1.obj", ProjectRoot + "/Art/Characters/Boss1/Boss1_Albedo.png", MaterialsDir + "/Mat_Boss1.mat",
                scale: 2.22f, hp: 1, isBoss: true, damage: 999, runSpeed: 3.6f,
                behindBuilding: boss2MountSpawn,
                alleyExit: Vector3.Lerp(boss2MountSpawn, boss2Stand, 0.5f),
                coverSpot: boss2Stand,
                flankSpot: boss2Stand,
                delaySec: 0f,
                sidePeek: 0f,
                rooftop: false
            );

            // --- 5. LEVEL 2 HUD (IDENTICAL POLISHED CONTROLS: SQUARE FIRE, TOBACCO ICON, DUEL BANNER, CODE MODAL) ---
            Canvas hudCanvas = CreateScreenCanvas("Level2HudCanvas");
            var hudRoot = new GameObject("GameplayHud");
            hudRoot.transform.SetParent(hudCanvas.transform, false);
            StretchFull(hudRoot.AddComponent<RectTransform>());
            hudRoot.AddComponent<SafeAreaFitter>();

            Sprite btnNorm = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonNormal.png");
            Sprite btnHover = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonHover.png");
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_PanelFrame.png");

            var crossGo = new GameObject("Crosshair");
            crossGo.transform.SetParent(hudCanvas.transform, false);
            var crossRt = crossGo.AddComponent<RectTransform>();
            crossRt.anchorMin = new Vector2(0.5f, 0.5f);
            crossRt.anchorMax = new Vector2(0.5f, 0.5f);
            crossRt.anchoredPosition = Vector2.zero;
            crossRt.sizeDelta = new Vector2(46, 46);
            CreateCrosshairBar(crossGo.transform, new Vector2(30, 4), new Color(0.98f, 0.82f, 0.44f, 0.90f), 0f);
            CreateCrosshairBar(crossGo.transform, new Vector2(4, 30), new Color(0.98f, 0.82f, 0.44f, 0.90f), 0f);

            var hitMarkerGo = new GameObject("HitMarker");
            hitMarkerGo.transform.SetParent(hudCanvas.transform, false);
            var hmRt = hitMarkerGo.AddComponent<RectTransform>();
            hmRt.anchorMin = new Vector2(0.5f, 0.5f);
            hmRt.anchorMax = new Vector2(0.5f, 0.5f);
            hmRt.anchoredPosition = Vector2.zero;
            hmRt.sizeDelta = new Vector2(64, 64);
            CreateCrosshairBar(hitMarkerGo.transform, new Vector2(42, 6), new Color(1.0f, 0.22f, 0.16f, 0.98f), 45f);
            CreateCrosshairBar(hitMarkerGo.transform, new Vector2(42, 6), new Color(1.0f, 0.22f, 0.16f, 0.98f), -45f);
            hitMarkerGo.SetActive(false);

            TMP_Text statusTxt = CreateText(hudRoot.transform, "StatusText", "NIVEAU 2 — PLAINES DE L'OUEST", font, 28, new Color(0.99f, 0.90f, 0.68f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(statusTxt.rectTransform, 0, -24, 720, 46);

            TMP_Text headshotTxt = CreateText(hudRoot.transform, "HeadshotBanner", "HEADSHOT!", font, 44, new Color(1.0f, 0.82f, 0.24f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(headshotTxt.rectTransform, 0, -108, 420, 60);
            headshotTxt.gameObject.SetActive(false);

            TMP_Text chewFeedbackTxt = CreateText(hudRoot.transform, "ChewTobaccoFeedback", "Vous chiquez du tabac  +30 PV", font, 34, new Color(0.76f, 0.98f, 0.56f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(chewFeedbackTxt.rectTransform, 0, -172, 760, 56);
            chewFeedbackTxt.gameObject.SetActive(false);

            TMP_Text duelSignalTxt = CreateText(hudCanvas.transform, "DuelSignalText", "READY", font, 96, new Color(1.0f, 0.86f, 0.42f, 1f), TextAlignmentOptions.Center);
            var dsRt = duelSignalTxt.rectTransform;
            dsRt.anchorMin = new Vector2(0.5f, 0.5f);
            dsRt.anchorMax = new Vector2(0.5f, 0.5f);
            dsRt.anchoredPosition = new Vector2(0, 72);
            dsRt.sizeDelta = new Vector2(960, 140);
            duelSignalTxt.gameObject.SetActive(false);

            TMP_Text ammoTxt = CreateText(hudRoot.transform, "AmmoText", "6 / 6", font, 38, new Color(0.99f, 0.92f, 0.76f, 1f), TextAlignmentOptions.Right);
            var ammoRt = ammoTxt.rectTransform;
            ammoRt.anchorMin = new Vector2(1, 1);
            ammoRt.anchorMax = new Vector2(1, 1);
            ammoRt.pivot = new Vector2(1, 1);
            ammoRt.anchoredPosition = new Vector2(-42, -24);
            ammoRt.sizeDelta = new Vector2(360, 56);

            var dmgFlashGo = new GameObject("DamageFlashOverlay");
            dmgFlashGo.transform.SetParent(hudCanvas.transform, false);
            var dmgFlashImg = dmgFlashGo.AddComponent<Image>();
            dmgFlashImg.color = new Color(0.75f, 0.06f, 0.04f, 0f);
            dmgFlashImg.raycastTarget = false;
            StretchFull(dmgFlashImg.rectTransform);

            GameObject backBtn = CreateWesternButton(hudRoot.transform, "Btn_Menu", "btn_back", "MENU", font, btnNorm, btnHover, new Vector2(240, 68), 24);
            PositionTopLeft(backBtn.GetComponent<RectTransform>(), 30, -24);

            var hpBarBg = new GameObject("HealthBarBg");
            hpBarBg.transform.SetParent(hudRoot.transform, false);
            var hpBgImg = hpBarBg.AddComponent<Image>();
            hpBgImg.sprite = btnNorm;
            hpBgImg.type = Image.Type.Sliced;
            var hpBgRt = hpBgImg.rectTransform;
            hpBgRt.anchorMin = new Vector2(0, 1);
            hpBgRt.anchorMax = new Vector2(0, 1);
            hpBgRt.pivot = new Vector2(0, 1);
            hpBgRt.anchoredPosition = new Vector2(30, -106);
            hpBgRt.sizeDelta = new Vector2(330, 44);

            var hpFillGo = new GameObject("HealthBarFill");
            hpFillGo.transform.SetParent(hpBarBg.transform, false);
            var hpFillImg = hpFillGo.AddComponent<Image>();
            hpFillImg.color = new Color(0.76f, 0.20f, 0.14f, 1f);
            hpFillImg.type = Image.Type.Filled;
            hpFillImg.fillMethod = Image.FillMethod.Horizontal;
            hpFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            hpFillImg.fillAmount = 1f;
            var hpFillRt = hpFillImg.rectTransform;
            StretchFull(hpFillRt);
            hpFillRt.offsetMin = new Vector2(8, 7);
            hpFillRt.offsetMax = new Vector2(-8, -7);

            TMP_Text hpLabelTxt = CreateText(hpBarBg.transform, "HealthLabel", "100 / 100", font, 22, new Color(0.99f, 0.95f, 0.88f, 1f), TextAlignmentOptions.Center);
            StretchFull(hpLabelTxt.rectTransform);

            GameObject recenterBtn = CreateWesternButton(hudRoot.transform, "Btn_Recenter", "btn_recenter", "RECENTRER", font, btnNorm, btnHover, new Vector2(260, 78), 26);
            var recRt = recenterBtn.GetComponent<RectTransform>();
            recRt.anchorMin = new Vector2(0, 0);
            recRt.anchorMax = new Vector2(0, 0);
            recRt.pivot = new Vector2(0, 0);
            recRt.anchoredPosition = new Vector2(36, 32);

            Sprite tobaccoSprite = LoadOrImportUiSprite(UiArtDir + "/UI_ChewTobaccoIcon.png");
            GameObject tobaccoBtn = CreateWesternButton(hudRoot.transform, "Btn_ChewTobacco", "", "", font, btnNorm, btnHover, new Vector2(148, 148), 26);
            var tobRt = tobaccoBtn.GetComponent<RectTransform>();
            tobRt.anchorMin = new Vector2(0, 0);
            tobRt.anchorMax = new Vector2(0, 0);
            tobRt.pivot = new Vector2(0, 0);
            tobRt.anchoredPosition = new Vector2(36, 132);

            var tobIconGo = new GameObject("TobaccoIcon");
            tobIconGo.transform.SetParent(tobaccoBtn.transform, false);
            var tobIconImg = tobIconGo.AddComponent<Image>();
            tobIconImg.sprite = tobaccoSprite;
            tobIconImg.preserveAspect = true;
            tobIconImg.raycastTarget = false;
            var tobIconRt = tobIconImg.rectTransform;
            tobIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            tobIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            tobIconRt.anchoredPosition = Vector2.zero;
            tobIconRt.sizeDelta = new Vector2(118, 118);

            TMP_Text tobaccoLabel = CreateText(tobaccoBtn.transform, "CountBadge", "x3", font, 32, new Color(0.99f, 0.90f, 0.52f, 1f), TextAlignmentOptions.Right);
            var badgeRt = tobaccoLabel.rectTransform;
            badgeRt.anchorMin = new Vector2(1, 0);
            badgeRt.anchorMax = new Vector2(1, 0);
            badgeRt.pivot = new Vector2(1, 0);
            badgeRt.anchoredPosition = new Vector2(-12, 8);
            badgeRt.sizeDelta = new Vector2(76, 40);

            GameObject reloadBtn = CreateWesternButton(hudRoot.transform, "Btn_Reload", "btn_reload", "RECHARGER", font, btnNorm, btnHover, new Vector2(236, 74), 24);
            var relRt = reloadBtn.GetComponent<RectTransform>();
            relRt.anchorMin = new Vector2(1, 0);
            relRt.anchorMax = new Vector2(1, 0);
            relRt.pivot = new Vector2(1, 0);
            relRt.anchoredPosition = new Vector2(-42, 294);

            GameObject fireBtn = CreateWesternButton(hudRoot.transform, "Btn_Fire", "btn_fire", "TIRER", font, btnNorm, btnHover, new Vector2(236, 236), 42);
            var fireRt = fireBtn.GetComponent<RectTransform>();
            fireRt.anchorMin = new Vector2(1, 0);
            fireRt.anchorMax = new Vector2(1, 0);
            fireRt.pivot = new Vector2(1, 0);
            fireRt.anchoredPosition = new Vector2(-42, 30);

            // Victory Modal for Level 2 (displays Level 3 Code: V4N8W6 + direct "NIVEAU 3 →" button!)
            GameObject victoryPanel = CreateModalBackdrop(hudCanvas.transform, "VictoryModal", panelSprite, new Vector2(980, 480), out RectTransform vicCard);
            TMP_Text vicTitle = CreateText(vicCard, "Title", "NIVEAU 2 TERMINÉ !", font, 42, new Color(0.98f, 0.84f, 0.50f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicTitle.rectTransform, 0, -38, 860, 60);
            TMP_Text vicBody = CreateText(vicCard, "Body", "El Diablo est vaincu dans le canyon !", font, 26, new Color(0.95f, 0.89f, 0.78f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicBody.rectTransform, 0, -112, 840, 64);
            TMP_Text vicCodeTxt = CreateText(vicCard, "VictoryCodeText", "CODE NIVEAU 3 :  V4N8W6", font, 38, new Color(1.0f, 0.86f, 0.36f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicCodeTxt.rectTransform, 0, -196, 840, 72);
            GameObject vicNextBtn = CreateWesternButton(vicCard, "Btn_VictoryNextLevel", "", "NIVEAU 3 →", font, btnNorm, btnHover, new Vector2(380, 82), 28);
            ForceSingleLineButtonLabel(vicNextBtn, 20, 28);
            AnchorBottomCenter(vicNextBtn.GetComponent<RectTransform>(), -210, 40, 380, 82);
            GameObject vicMenuBtn = CreateWesternButton(vicCard, "Btn_VictoryMenu", "btn_back", "RETOUR AU MENU", font, btnNorm, btnHover, new Vector2(380, 82), 26);
            ForceSingleLineButtonLabel(vicMenuBtn, 20, 26);
            AnchorBottomCenter(vicMenuBtn.GetComponent<RectTransform>(), 210, 40, 380, 82);
            victoryPanel.SetActive(false);

            GameObject gameOverPanel = CreateModalBackdrop(hudCanvas.transform, "GameOverModal", panelSprite, new Vector2(980, 440), out RectTransform goCard);
            TMP_Text goTitle = CreateText(goCard, "Title", "VOUS ÊTES MORT", font, 44, new Color(0.95f, 0.28f, 0.20f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(goTitle.gameObject, "gameover_title", true);
            AnchorTopCenter(goTitle.rectTransform, 0, -42, 880, 64);
            TMP_Text goBody = CreateText(goCard, "Body", "Les hors-la-loi des plaines ont eu raison de vous.", font, 25, new Color(0.95f, 0.89f, 0.78f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(goBody.rectTransform, 0, -136, 860, 100);
            GameObject retryBtn = CreateWesternButton(goCard, "Btn_Retry", "btn_retry", "RECOMMENCER", font, btnNorm, btnHover, new Vector2(390, 82), 26);
            ForceSingleLineButtonLabel(retryBtn, 20, 26);
            AnchorBottomCenter(retryBtn.GetComponent<RectTransform>(), -215, 40, 390, 82);
            GameObject goMenuBtn = CreateWesternButton(goCard, "Btn_GameOverMenu", "btn_back", "RETOUR AU MENU", font, btnNorm, btnHover, new Vector2(390, 82), 26);
            ForceSingleLineButtonLabel(goMenuBtn, 20, 26);
            AnchorBottomCenter(goMenuBtn.GetComponent<RectTransform>(), 215, 40, 390, 82);
            gameOverPanel.SetActive(false);

            // --- 6. WIRE CONTROLLERS ---
            AudioClip step1 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CowboyStep_1.wav");
            AudioClip step2 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CowboyStep_2.wav");
            AudioClip shotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_RevolverShot.wav");
            AudioClip reloadSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_RevolverReload.wav");
            AudioClip enemyShotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_EnemyShot.wav");
            AudioClip hitSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HitConfirm.wav");
            AudioClip headshotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HeadshotDing.wav");
            AudioClip hurtSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_PlayerHurt.wav");
            AudioClip bodyFallSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_BodyFall.wav");
            AudioClip chewTobaccoSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_ChewTobacco.wav");
            AudioClip tapSfxL2 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_WantedTap.wav");
            AudioClip wantedIntroMusicL2 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/WantedIntro_7s.mp3");
            AudioClip lvl2Music = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/Dusty Trail Waltz_1.mp3");

            BossDuelConfigSO boss2DuelConfig = BuildBoss2DuelConfig(enemyShotSfx);

            var healthCtrl = playerRig.AddComponent<PlayerHealthController>();
            SerializedObject hso = new SerializedObject(healthCtrl);
            hso.FindProperty("maxHealth").intValue = 100;
            hso.FindProperty("healthFillImage").objectReferenceValue = hpFillImg;
            hso.FindProperty("healthLabelText").objectReferenceValue = hpLabelTxt;
            hso.FindProperty("damageFlashOverlay").objectReferenceValue = dmgFlashImg;
            hso.FindProperty("playerHurtClip").objectReferenceValue = hurtSfx;
            hso.ApplyModifiedPropertiesWithoutUndo();

            var deathSeq = playerRig.AddComponent<PlayerDeathSequence>();
            SerializedObject dso = new SerializedObject(deathSeq);
            dso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            dso.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            dso.FindProperty("fallenHeroBody").objectReferenceValue = fallenHeroBody;
            dso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            dso.FindProperty("gameplayHudRoot").objectReferenceValue = hudRoot;
            dso.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
            dso.FindProperty("bodyFallImpactClip").objectReferenceValue = bodyFallSfx;
            dso.ApplyModifiedPropertiesWithoutUndo();

            WeaponConfigSO coltConfig = BuildColtWeaponConfig(shotSfx, reloadSfx);
            if (coltCtrl != null)
            {
                SerializedObject cso = new SerializedObject(coltCtrl);
                cso.FindProperty("weaponConfig").objectReferenceValue = coltConfig;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            var gyroCtrl = playerRig.AddComponent<Level1GyroAimController>();
            SerializedObject gso = new SerializedObject(gyroCtrl);
            gso.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            gso.ApplyModifiedPropertiesWithoutUndo();

            var wantedCtrlL2 = playerRig.AddComponent<WantedIntroController>();
            SerializedObject wso2 = new SerializedObject(wantedCtrlL2);
            wso2.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            wso2.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            wso2.FindProperty("heroCharacterTransform").objectReferenceValue = heroIntroL2;
            wso2.FindProperty("wantedPosterTransform").objectReferenceValue = posterTransformL2;
            wso2.FindProperty("heroStartPosition").vector3Value = new Vector3(-2.3f, startGroundY, -10.5f);
            wso2.FindProperty("heroEndPosition").vector3Value = new Vector3(-1.55f, startGroundY, -7.2f);
            wso2.FindProperty("gameplayStartPosition").vector3Value = new Vector3(0f, startGroundY + 1.75f, -6.0f);
            wso2.FindProperty("footstepClipA").objectReferenceValue = step1;
            wso2.FindProperty("footstepClipB").objectReferenceValue = step2;
            wso2.FindProperty("footstepVolume").floatValue = 0.015f;
            wso2.FindProperty("wantedTapClip").objectReferenceValue = tapSfxL2;
            wso2.FindProperty("wantedTapVolume").floatValue = 0.10f;
            wso2.FindProperty("wantedIntroMusicClip").objectReferenceValue = wantedIntroMusicL2;
            wso2.FindProperty("wantedIntroMusicVolume").floatValue = 0.78f;
            wso2.FindProperty("level1MusicClip").objectReferenceValue = lvl2Music;
            wso2.ApplyModifiedPropertiesWithoutUndo();

            var bossDuelCtrl = playerRig.AddComponent<BossDuelController>();
            SerializedObject bdso = new SerializedObject(bossDuelCtrl);
            bdso.FindProperty("duelConfig").objectReferenceValue = boss2DuelConfig;
            bdso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            bdso.FindProperty("mainCamera").objectReferenceValue = cam;
            bdso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            bdso.FindProperty("playerWeapon").objectReferenceValue = coltCtrl;
            bdso.FindProperty("gyroAim").objectReferenceValue = gyroCtrl;
            bdso.FindProperty("playerHealth").objectReferenceValue = healthCtrl;
            bdso.FindProperty("duelSignalText").objectReferenceValue = duelSignalTxt;
            bdso.FindProperty("playerDrawShotClip").objectReferenceValue = shotSfx;
            if (boss2HorseGo != null)
            {
                bdso.FindProperty("bossMountTransform").objectReferenceValue = boss2HorseGo.transform;
                bdso.FindProperty("bossMountSpawnPos").vector3Value = boss2MountSpawn;
                bdso.FindProperty("bossMountEscapePos").vector3Value = boss2MountEscape;
                bdso.FindProperty("horseNeighClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HorseNeigh.wav");
                bdso.FindProperty("horseGallopClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HorseGallop.wav");
                bdso.FindProperty("horsePatClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_WantedTap.wav");
            }
            bdso.ApplyModifiedPropertiesWithoutUndo();

            var railCtrl = playerRig.AddComponent<Level1RailController>();
            SerializedObject rso = new SerializedObject(railCtrl);
            rso.FindProperty("currentLevelNumber").intValue = 2;
            rso.FindProperty("levelDisplayTitle").stringValue = "NIVEAU 2 — PLAINES DE L'OUEST";
            rso.FindProperty("levelMusicClip").objectReferenceValue = lvl2Music;
            rso.FindProperty("randomizeWaveEnemyCount").boolValue = true;
            rso.FindProperty("minRandomEnemiesPerWave").intValue = 2;
            rso.FindProperty("maxRandomEnemiesPerWave").intValue = 4;
            rso.FindProperty("wantedIntro").objectReferenceValue = wantedCtrlL2;
            rso.FindProperty("gyroAim").objectReferenceValue = gyroCtrl;
            rso.FindProperty("firstPersonColt").objectReferenceValue = coltCtrl;
            rso.FindProperty("playerHealth").objectReferenceValue = healthCtrl;
            rso.FindProperty("deathSequence").objectReferenceValue = deathSeq;
            rso.FindProperty("bossDuelController").objectReferenceValue = bossDuelCtrl;
            rso.FindProperty("levelBossTarget").objectReferenceValue = level2Boss;
            rso.FindProperty("bossDuelStandPosition").vector3Value = boss2Stand;
            rso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            rso.FindProperty("mainCamera").objectReferenceValue = cam;
            rso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            rso.FindProperty("walkSpeed").floatValue = 3.1f;
            rso.FindProperty("footstepVolume").floatValue = 0.015f;
            rso.FindProperty("hudRoot").objectReferenceValue = hudRoot;
            rso.FindProperty("crosshairRect").objectReferenceValue = crossRt;
            rso.FindProperty("fireButton").objectReferenceValue = fireBtn.GetComponent<Button>();
            rso.FindProperty("reloadButton").objectReferenceValue = reloadBtn.GetComponent<Button>();
            rso.FindProperty("recenterButton").objectReferenceValue = recenterBtn.GetComponent<Button>();
            rso.FindProperty("chewTobaccoButton").objectReferenceValue = tobaccoBtn.GetComponent<Button>();
            rso.FindProperty("chewTobaccoLabel").objectReferenceValue = tobaccoLabel;
            rso.FindProperty("chewFeedbackText").objectReferenceValue = chewFeedbackTxt;
            rso.FindProperty("chewTobaccoMaxCharges").intValue = 3;
            rso.FindProperty("chewTobaccoHealAmount").intValue = 30;
            rso.FindProperty("chewTobaccoClip").objectReferenceValue = chewTobaccoSfx;
            rso.FindProperty("backToMenuButton").objectReferenceValue = backBtn.GetComponent<Button>();
            rso.FindProperty("statusText").objectReferenceValue = statusTxt;
            rso.FindProperty("ammoText").objectReferenceValue = ammoTxt;
            rso.FindProperty("hitMarkerObject").objectReferenceValue = hitMarkerGo;
            rso.FindProperty("headshotBannerText").objectReferenceValue = headshotTxt;
            rso.FindProperty("victoryPanel").objectReferenceValue = victoryPanel;
            rso.FindProperty("victoryCodeText").objectReferenceValue = vicCodeTxt;
            rso.FindProperty("victoryNextLevelButton").objectReferenceValue = vicNextBtn.GetComponent<Button>();
            rso.FindProperty("victoryMenuButton").objectReferenceValue = vicMenuBtn.GetComponent<Button>();
            rso.FindProperty("retryButton").objectReferenceValue = retryBtn.GetComponent<Button>();
            rso.FindProperty("gameOverMenuButton").objectReferenceValue = goMenuBtn.GetComponent<Button>();
            rso.FindProperty("footstepA").objectReferenceValue = step1;
            rso.FindProperty("footstepB").objectReferenceValue = step2;
            rso.FindProperty("revolverShotClip").objectReferenceValue = shotSfx;
            rso.FindProperty("revolverReloadClip").objectReferenceValue = reloadSfx;
            rso.FindProperty("enemyShotClip").objectReferenceValue = enemyShotSfx;
            rso.FindProperty("hitConfirmClip").objectReferenceValue = hitSfx;
            rso.FindProperty("headshotClip").objectReferenceValue = headshotSfx;
            SerializedProperty railGrunts = rso.FindProperty("enemyHurtGruntClips");
            if (railGrunts != null)
            {
                railGrunts.arraySize = 8;
                for (int g = 0; g < 8; g++)
                {
                    railGrunts.GetArrayElementAtIndex(g).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + $"/Audio/SFX/SFX_EnemyHurt_{g + 1}.wav");
                }
            }

            SerializedProperty wpProp = rso.FindProperty("railWaypoints");
            wpProp.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                wpProp.GetArrayElementAtIndex(i).vector3Value = waypoints[i];
            }

            SerializedProperty zonesProp = rso.FindProperty("stopZones");
            zonesProp.arraySize = waypoints.Length;
            for (int w = 0; w < waypoints.Length; w++)
            {
                SetStopZone(zonesProp.GetArrayElementAtIndex(w), waveTitles[w], waypoints[w].z, w, waveTargets[w]);
            }
            rso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenesDir + "/03_Level2.unity");
        }

        private static Terrain BuildLevel2PlainsTerrain(Transform parent, Vector3[] trailWaypoints)
        {
            string tdPath = EnvArtDir + "/WesternPlains_Level2_TerrainData.asset";
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, tdPath);
            }

            const int hmRes = 257;
            const float sizeX = 320f;
            const float sizeZ = 420f;
            const float maxHeight = 46f;
            const float originX = -160f;
            const float originZ = -60f;

            td.heightmapResolution = hmRes;
            td.size = new Vector3(sizeX, maxHeight, sizeZ);

            float[,] heights = new float[hmRes, hmRes];
            for (int y = 0; y < hmRes; y++)
            {
                float nz = y / (float)(hmRes - 1);
                float wz = originZ + nz * sizeZ;
                for (int x = 0; x < hmRes; x++)
                {
                    float nx = x / (float)(hmRes - 1);
                    float wx = originX + nx * sizeX;

                    // Distance to the winding plains & OPEN canyon corridor polyline (stays open all the way to z=360!)
                    float minDist = 999f;
                    Vector3 p = new Vector3(wx, 0f, wz);
                    for (int i = 0; i < trailWaypoints.Length - 1; i++)
                    {
                        Vector3 a = trailWaypoints[i];
                        Vector3 b = trailWaypoints[i + 1];
                        Vector3 ab = b - a;
                        float lenSq = Mathf.Max(0.001f, ab.sqrMagnitude);
                        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
                        float d = Vector3.Distance(p, a + ab * t);
                        if (d < minDist) minDist = d;
                    }
                    float dStart = Vector3.Distance(p, new Vector3(0f, 0f, Mathf.Clamp(wz, -15f, 12f)));
                    if (dStart < minDist) minDist = dStart;
                    Vector3 lastWp = trailWaypoints[trailWaypoints.Length - 1];
                    float dCanyonDeep = Vector3.Distance(p, new Vector3(lastWp.x, 0f, Mathf.Clamp(wz, lastWp.z, 360f)));
                    if (dCanyonDeep < minDist) minDist = dCanyonDeep;

                    // Sharp stepped rocky canyon walls from z=104..228, then flare OPEN into sunlit distant mountain valley!
                    float canyonEnter = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(102f, 126f, wz));
                    float canyonExitOpen = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(226f, 278f, wz));
                    float canyonFactor = canyonEnter * canyonExitOpen;
                    float plainsHill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10.0f, 40f, minDist));
                    // Steep, crisp rocky cliff rise (10m -> 16.5m) instead of soft rounded hills!
                    float steepCanyonWall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10.0f, 16.5f, minDist)) * canyonFactor;

                    float n1 = Mathf.PerlinNoise(wx * 0.022f + 11.4f, wz * 0.022f + 5.7f);
                    float n2 = Mathf.PerlinNoise(wx * 0.075f + 3.2f, wz * 0.075f + 17.9f);
                    float crag = Mathf.Abs(Mathf.PerlinNoise(wx * 0.14f + 7.1f, wz * 0.14f + 2.9f) - 0.5f) * 2.0f;
                    float trailGentleSlope = Mathf.Sin(wz * 0.020f) * 0.40f + 0.85f;

                    // Crisp multi-tiered rocky sandstone strata cliffs (32m-43m high)
                    float rawWallH = (31.0f + n1 * 9.5f + crag * 3.8f) * steepCanyonWall;
                    float steppedWallH = rawWallH - Mathf.Sin(rawWallH * 0.85f) * 1.45f * steepCanyonWall;
                    float hillH = (n1 * 10.5f + n2 * 2.6f) * plainsHill * (1f - canyonFactor * 0.72f) + steppedWallH;

                    float hMeters = Mathf.Clamp(trailGentleSlope + hillH, 0.2f, maxHeight - 0.5f);
                    heights[y, x] = hMeters / maxHeight;
                }
            }
            td.SetHeights(0, 0, heights);

            // Rich Red-Orange Navajo Sandstone Rock + Terracotta Canyon Dirt Trail (NO pale sand!)
            TerrainLayer redRockLayer = CreateTerrainLayer(
                EnvArtDir + "/Layer_CanyonRedRock.terrainlayer",
                TexturesDir + "/CanyonRedRock_Albedo.png",
                TexturesDir + "/WesternRock_Normal.png",
                new Vector2(14f, 14f)
            );
            TerrainLayer redDirtLayer = CreateTerrainLayer(
                EnvArtDir + "/Layer_CanyonRedDirt.terrainlayer",
                TexturesDir + "/CanyonRedDirt_Albedo.png",
                TexturesDir + "/DesertTrail_Normal.png",
                new Vector2(11f, 11f)
            );
            td.terrainLayers = new[] { redRockLayer, redDirtLayer };

            // Paint the 170m winding terracotta dirt floor vs towering red-orange sandstone mountain walls!
            const int alphaRes = 256;
            td.alphamapResolution = alphaRes;
            float[,,] splat = new float[alphaRes, alphaRes, 2];
            for (int y = 0; y < alphaRes; y++)
            {
                float nz = y / (float)(alphaRes - 1);
                float wz = originZ + nz * sizeZ;
                for (int x = 0; x < alphaRes; x++)
                {
                    float nx = x / (float)(alphaRes - 1);
                    float wx = originX + nx * sizeX;

                    float minDist = 999f;
                    Vector3 p = new Vector3(wx, 0f, wz);
                    for (int i = 0; i < trailWaypoints.Length - 1; i++)
                    {
                        Vector3 a = trailWaypoints[i];
                        Vector3 b = trailWaypoints[i + 1];
                        Vector3 ab = b - a;
                        float lenSq = Mathf.Max(0.001f, ab.sqrMagnitude);
                        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
                        float d = Vector3.Distance(p, a + ab * t);
                        if (d < minDist) minDist = d;
                    }
                    float dStart = Vector3.Distance(p, new Vector3(0f, 0f, Mathf.Clamp(wz, -15f, 12f)));
                    if (dStart < minDist) minDist = dStart;
                    Vector3 lastWp = trailWaypoints[trailWaypoints.Length - 1];
                    float dCanyonDeep = Vector3.Distance(p, new Vector3(lastWp.x, 0f, Mathf.Clamp(wz, lastWp.z, 360f)));
                    if (dCanyonDeep < minDist) minDist = dCanyonDeep;

                    float noiseEdge = (Mathf.PerlinNoise(wx * 0.12f + 2.3f, wz * 0.12f + 7.1f) - 0.5f) * 2.4f;
                    float trailW = 1f - Mathf.SmoothStep(4.5f, 9.2f, minDist + noiseEdge);
                    splat[y, x, 0] = 1f - trailW;
                    splat[y, x, 1] = trailW;
                }
            }
            td.SetAlphamaps(0, 0, splat);

            EditorUtility.SetDirty(td);
            GameObject terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "WesternPlainsTerrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(originX, 0f, originZ);
            Terrain tComp = terrainGo.GetComponent<Terrain>();
            tComp.heightmapPixelError = 4f;
            tComp.basemapDistance = 420f;
            tComp.shadowCastingMode = ShadowCastingMode.TwoSided;
            return tComp;
        }

        private static void BuildLevel2PlainsProps(Transform parent, Terrain terrain, Vector3[] waypoints, Transform playerRig)
        {
            var propsRoot = new GameObject("PlainsPropsAndLandmarks");
            propsRoot.transform.SetParent(parent, false);

            Mesh rockMesh = AssetDatabase.LoadAssetAtPath<Mesh>(EnvArtDir + "/Mesh_DesertRock.asset");
            Material rockMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_DesertBoulder.mat");
            Mesh grassMesh = AssetDatabase.LoadAssetAtPath<Mesh>(EnvArtDir + "/Mesh_Sagebrush.asset");
            Material grassMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_PrairieGrass.mat");
            Material bushMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_Sagebrush.mat");

            string tpRoot = ProjectRoot + "/Art/Props/TownProps";
            string cRoot = ProjectRoot + "/Art/Props/Cover";
            string bRoot = ProjectRoot + "/Art/Props/Buildings";
            string aRoot = ProjectRoot + "/Art/Characters/Animals";

            // 1. Iconic Hillside Windmill on the left ridge overlooking the opening plains trail (just like reference image!)
            PlaceImportedProp(propsRoot.transform, terrain, "Plains_Windmill_Ridge1", tpRoot + "/Eolienne/Eolienne.obj", tpRoot + "/Eolienne/Eolienne_Albedo.png", null, MaterialsDir + "/Mat_Eolienne.mat", -22.5f, 22.0f, 34f, 17.5f, 0.10f);
            PlaceImportedProp(propsRoot.transform, terrain, "Plains_Windmill_Ridge2", tpRoot + "/Eolienne/Eolienne.obj", tpRoot + "/Eolienne/Eolienne_Albedo.png", null, MaterialsDir + "/Mat_Eolienne.mat", 22.0f, 68.0f, -45f, 17.0f, 0.10f);

            // 2. Gnarled Dead Trees framing & arching beside the OPEN prairie road ONLY (ZERO trees up on canyon cliffs!)
            (float x, float z, float rot, float sc, bool type1)[] treeSpots =
            {
                ( 11.2f,  15.5f,  25f, 7.6f, true),
                (-14.5f,  34.0f, -62f, 8.2f, false),
                ( 14.0f,  52.0f, 118f, 7.8f, true),
                ( 21.5f,  72.0f, -35f, 8.4f, false),
                (-12.5f,  92.0f,  48f, 7.4f, true)
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                var ts = treeSpots[i];
                string obj = ts.type1 ? tpRoot + "/ArbreMort1/ArbreMort1.obj" : tpRoot + "/ArbreMort2/ArbreMort2.obj";
                string alb = ts.type1 ? tpRoot + "/ArbreMort1/ArbreMort1_Albedo.png" : tpRoot + "/ArbreMort2/ArbreMort2_Albedo.png";
                string mat = ts.type1 ? MaterialsDir + "/Mat_ArbreMort1.mat" : MaterialsDir + "/Mat_ArbreMort2.mat";
                PlaceImportedProp(propsRoot.transform, terrain, $"Plains_DeadTree_{i + 1:00}", obj, alb, null, mat, ts.x, ts.z, ts.rot, ts.sc, 0.10f);
            }

            // 3. Classic Natural Desert Rocks & Canyon Cliffs (sunk deep into slopes -> ZERO floating, clear of combat lane!)
            //    4-column Sandstone2 & tall SandstoneDesertRock appear ONLY ONCE each as distant landmarks!
            string drRoot = ProjectRoot + "/Art/Props/DesertRocks";
            string cactusRoot = ProjectRoot + "/Art/Props/Cactus_1";
            (string obj, string alb, string mat, float minSc, float maxSc)[] classicCliffs =
            {
                (drRoot + "/Sandstone1/Sandstone1.obj", drRoot + "/Sandstone1/Sandstone1_Albedo.png", MaterialsDir + "/Mat_Sandstone1.mat", 9.0f, 14.5f),
                (drRoot + "/DesertStone/DesertStone.obj", drRoot + "/DesertStone/DesertStone_Albedo.png", MaterialsDir + "/Mat_DesertStone.mat", 8.5f, 13.0f),
                (drRoot + "/DesertStones/DesertStones.obj", drRoot + "/DesertStones/DesertStones_Albedo.png", MaterialsDir + "/Mat_DesertStones.mat", 8.0f, 12.5f)
            };

            // Place the distinctive 4-column Sandstone2 ONLY ONCE far away on a distant left ridge in the open plains!
            PlaceImportedProp(
                propsRoot.transform, terrain, "DistantLandmark_4Columns",
                drRoot + "/Sandstone2/Sandstone2.obj",
                drRoot + "/Sandstone2/Sandstone2_Albedo.png",
                null, MaterialsDir + "/Mat_Sandstone2.mat",
                -36.0f, 78.0f, 28f, 15.0f, 1.8f
            );

            System.Random rng = new System.Random(1894);
            // Place natural sandstone formations in the open plains (z < 105) AND grounded rocky talus blocks lining the base of the canyon walls (z >= 105)!
            for (int w = 0; w < waypoints.Length; w++)
            {
                Vector3 wp = waypoints[w];
                bool inCanyon = (wp.z >= 105f);
                if (!inCanyon)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var oc = classicCliffs[(w * 2 + (side > 0 ? 1 : 0)) % classicCliffs.Length];
                        float distOut = Mathf.Lerp(17.5f, 26.0f, (float)rng.NextDouble());
                        float ox = wp.x + side * distOut;
                        float oz = wp.z + Mathf.Lerp(-4f, 6f, (float)rng.NextDouble());
                        float sc = Mathf.Lerp(oc.minSc, oc.maxSc, (float)rng.NextDouble());

                        GameObject cliff = PlaceImportedProp(propsRoot.transform, terrain, $"SandstoneCliff_{w}_{side}", oc.obj, oc.alb, null, oc.mat, ox, oz, (float)rng.NextDouble() * 360f, sc, 1.8f);
                        if (cliff != null)
                        {
                            cliff.transform.localScale = new Vector3(
                                sc * Mathf.Lerp(0.85f, 1.20f, (float)rng.NextDouble()),
                                sc * Mathf.Lerp(0.85f, 1.25f, (float)rng.NextDouble()),
                                sc * Mathf.Lerp(0.85f, 1.20f, (float)rng.NextDouble())
                            );
                        }
                    }

                    // Scatter natural Saguaro Cacti along open desert shoulders (before the canyon)
                    float cSide = (w % 2 == 0) ? -1f : 1f;
                    float cx = wp.x + cSide * Mathf.Lerp(9.5f, 15.0f, (float)rng.NextDouble());
                    float cz = wp.z + Mathf.Lerp(-4f, 6f, (float)rng.NextDouble());
                    PlaceImportedProp(propsRoot.transform, terrain, $"PlainsCactus_{w:00}", cactusRoot + "/Cactus_1.obj", cactusRoot + "/Cactus_1_Albedo.png", null, MaterialsDir + "/Mat_Cactus_1.mat", cx, cz, (float)rng.NextDouble() * 360f, Mathf.Lerp(2.6f, 3.8f, (float)rng.NextDouble()), 0.18f);
                }
            }

            // Perched Waiting Vultures (Vautour.obj is a perched pose!) sitting naturally on roadside fence, rocks & dead trees!
            string vultureDir = ProjectRoot + "/Art/Characters/Animals/Vautour";
            (float vx, float vz, float yLift, float yaw, float sc)[] perchedVultures =
            {
                (-11.4f,  19.5f, 1.52f,  110f, 1.15f), // Perched on Plains_Fence_1 overlooking the trail
                ( 11.2f,  15.5f, 4.10f, -135f, 1.25f), // Perched high in Dead Tree 1
                (-10.8f,  99.0f, 1.62f,   95f, 1.15f)  // Perched on Plains_Fence_2
            };
            for (int v = 0; v < perchedVultures.Length; v++)
            {
                var pv = perchedVultures[v];
                GameObject vGo = PlaceImportedProp(propsRoot.transform, terrain, $"PerchedVulture_{v + 1}", vultureDir + "/Vautour.obj", vultureDir + "/Vautour_Albedo.png", null, MaterialsDir + "/Mat_Vautour.mat", pv.vx, pv.vz, pv.yaw, pv.sc, -pv.yLift);
                if (vGo != null)
                {
                    vGo.isStatic = false;
                    vGo.AddComponent<AnimalIdleAmbient>();
                }
            }

            // 4. Rustic Broken Wooden Fences, Abandoned Wagons, Outlaw Camp Cabins & Hay Bales
            PlaceImportedProp(propsRoot.transform, terrain, "Plains_Fence_1", cRoot + "/Fence/Fence.obj", cRoot + "/Fence/Fence_Albedo.png", null, MaterialsDir + "/Mat_Fence.mat", -11.5f, 19.5f, 74f, 4.8f, 0.04f);
            PlaceImportedProp(propsRoot.transform, terrain, "Plains_Fence_2", cRoot + "/Fence/Fence.obj", cRoot + "/Fence/Fence_Albedo.png", null, MaterialsDir + "/Mat_Fence.mat", -11.0f, 99.0f, 82f, 5.2f, 0.04f);

            AddCoverCollider(PlaceImportedProp(propsRoot.transform, terrain, "Plains_Wagon_1", cRoot + "/Wagon/Wagon.obj", cRoot + "/Wagon/Wagon_Albedo.png", null, MaterialsDir + "/Mat_Wagon.mat", 14.5f, 86.0f, -38f, 4.6f, 0.06f), new Vector3(0.95f, 0.42f, 0.44f));
            AddCoverCollider(PlaceImportedProp(propsRoot.transform, terrain, "Plains_Wagon_2", cRoot + "/Wagon/Wagon.obj", cRoot + "/Wagon/Wagon_Albedo.png", null, MaterialsDir + "/Mat_Wagon.mat", -10.5f, 102.0f, 42f, 4.6f, 0.06f), new Vector3(0.95f, 0.42f, 0.44f));

            // Keep Outlaw Cabin cleanly grounded on flat open ground BEFORE the steep canyon walls (NO floating cabin in canyon!)
            PlaceImportedProp(propsRoot.transform, terrain, "Plains_OutlawCabin_1", bRoot + "/VieilleCabane/VieilleCabane.obj", bRoot + "/VieilleCabane/VieilleCabane_Albedo.png", null, MaterialsDir + "/Mat_VieilleCabane.mat", -12.5f, 94.0f, 78f, 11.2f, 0.55f, doubleSided: true);

            PlaceImportedProp(propsRoot.transform, terrain, "Plains_Foin_1", tpRoot + "/Foin/Foin.obj", tpRoot + "/Foin/Foin_Albedo.png", null, MaterialsDir + "/Mat_Foin.mat", -8.8f, 96.5f, 22f, 2.2f, 0.12f);
            PlaceImportedProp(propsRoot.transform, terrain, "Plains_Hitching_1", tpRoot + "/HitchingPost/HitchingPost.obj", tpRoot + "/HitchingPost/HitchingPost_Albedo.png", null, MaterialsDir + "/Mat_HitchingPost.mat", -8.2f, 92.0f, 75f, 2.65f, 0.10f);

            // 5. Dense Golden Prairie Grass & Dry Sagebrush lining the winding dirt track
            if (grassMesh != null && grassMat != null)
            {
                for (int i = 0; i < 160; i++)
                {
                    int seg = i % (waypoints.Length - 1);
                    float u = (float)rng.NextDouble();
                    Vector3 center = Vector3.Lerp(waypoints[seg], waypoints[seg + 1], u);
                    float side = (i % 2 == 0) ? -1f : 1f;
                    float maxLat = (center.z >= 102f) ? 7.8f : 20.0f;
                    float lat = side * Mathf.Lerp(4.2f, maxLat, (float)rng.NextDouble());
                    Vector3 gp = new Vector3(center.x + lat, 0f, center.z + Mathf.Lerp(-3f, 3f, (float)rng.NextDouble()));
                    gp.y = terrain.SampleHeight(gp) + terrain.transform.position.y - 0.05f;

                    var g = new GameObject($"PlainsGrass_{i:000}");
                    g.transform.SetParent(propsRoot.transform, false);
                    g.transform.position = gp;
                    g.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    float s = Mathf.Lerp(0.85f, 1.85f, (float)rng.NextDouble());
                    g.transform.localScale = new Vector3(s, s * 0.90f, s);
                    g.isStatic = true;
                    g.AddComponent<MeshFilter>().sharedMesh = grassMesh;
                    g.AddComponent<MeshRenderer>().sharedMaterial = (i % 3 == 0 && bushMat != null) ? bushMat : grassMat;
                }
            }

            // 5b. Detailed Level 2 Desert Plants (Plante_1 & Plante_2) grounded along trail shoulders & canyon floor edges
            string l2PropsRoot = ProjectRoot + "/Art/Props/Level2";
            for (int p = 0; p < 28; p++)
            {
                int seg = p % (waypoints.Length - 1);
                float u = ((p * 0.37f) % 1f);
                Vector3 center = Vector3.Lerp(waypoints[seg], waypoints[seg + 1], u);
                float side = (p % 2 == 0) ? -1f : 1f;
                bool inCanyonZone = (center.z >= 102f);
                float lat = side * Mathf.Lerp(4.6f, inCanyonZone ? 7.6f : 13.5f, (float)rng.NextDouble());
                float px = center.x + lat;
                float pz = center.z + Mathf.Lerp(-2.5f, 2.5f, (float)rng.NextDouble());
                bool isP1 = (p % 2 == 0);
                string pObj = isP1 ? l2PropsRoot + "/Plante_1/Plante_1.obj" : l2PropsRoot + "/Plante_2/Plante_2.obj";
                string pAlb = isP1 ? l2PropsRoot + "/Plante_1/Plante_1_Albedo.png" : l2PropsRoot + "/Plante_2/Plante_2_Albedo.png";
                string pMat = isP1 ? MaterialsDir + "/Mat_Plante_1.mat" : MaterialsDir + "/Mat_Plante_2.mat";
                float pScale = Mathf.Lerp(1.25f, 2.15f, (float)rng.NextDouble());
                PlaceImportedProp(propsRoot.transform, terrain, $"Level2_Plante_{(isP1 ? "1" : "2")}_{p + 1:00}", pObj, pAlb, null, pMat, px, pz, (float)rng.NextDouble() * 360f, pScale, 0.08f, doubleSided: true);
            }

            // 5c. Animated Western Crows soaring & flapping coherently across the Plains & Canyon sky with crow caw SFX!
            string crowDir = ProjectRoot + "/Art/Characters/Animals/Corbeau";
            GameObject crowModel = AssetDatabase.LoadAssetAtPath<GameObject>(crowDir + "/Corbeau.obj");
            AudioClip crowCawClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CrowCaw.wav");
            if (crowModel != null)
            {
                Texture2D crowAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(crowDir + "/Corbeau_Albedo.png");
                Material crowMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_Corbeau.mat", crowAlb, null, Color.white, smoothness: 0.12f, doubleSided: true);
                (Vector3 center, float rx, float rz, float speed, float phase, float sc)[] crowFlock =
                {
                    (new Vector3(  0f, 16.5f,  36f), 22f, 16f,  0.34f, 0.0f, 1.65f),
                    (new Vector3(  5f, 19.0f,  58f), 25f, 18f, -0.29f, 2.1f, 1.55f),
                    (new Vector3( -4f, 17.5f,  92f), 24f, 19f,  0.31f, 4.2f, 1.70f),
                    (new Vector3( -8f, 21.5f, 132f), 14f, 20f,  0.36f, 1.3f, 1.65f),
                    (new Vector3( -2f, 23.0f, 164f), 13f, 18f, -0.33f, 3.5f, 1.75f),
                    (new Vector3(  1f, 20.5f, 196f), 16f, 22f,  0.30f, 5.1f, 1.70f)
                };
                for (int c = 0; c < crowFlock.Length; c++)
                {
                    var cf = crowFlock[c];
                    GameObject crowGo = (GameObject)PrefabUtility.InstantiatePrefab(crowModel);
                    crowGo.name = $"FlyingCrow_{c + 1}";
                    crowGo.transform.SetParent(propsRoot.transform, false);
                    crowGo.transform.position = cf.center;
                    crowGo.transform.localScale = Vector3.one * cf.sc;
                    crowGo.isStatic = false;
                    foreach (MeshRenderer mr in crowGo.GetComponentsInChildren<MeshRenderer>())
                    {
                        mr.sharedMaterial = crowMat;
                        mr.shadowCastingMode = ShadowCastingMode.On;
                    }
                    var crowCtrl = crowGo.AddComponent<FlyingCrowController>();
                    SerializedObject cso = new SerializedObject(crowCtrl);
                    cso.FindProperty("orbitCenter").vector3Value = cf.center;
                    cso.FindProperty("radiusX").floatValue = cf.rx;
                    cso.FindProperty("radiusZ").floatValue = cf.rz;
                    cso.FindProperty("angularSpeed").floatValue = cf.speed;
                    cso.FindProperty("phaseOffset").floatValue = cf.phase;
                    cso.FindProperty("crowCawClip").objectReferenceValue = crowCawClip;
                    cso.FindProperty("minCawInterval").floatValue = 7.5f + c * 1.1f;
                    cso.FindProperty("maxCawInterval").floatValue = 16.0f + c * 1.5f;
                    cso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 6. Wild Plains Horses grazing by the trail that rear up and gallop away!
            AudioClip horseNeigh = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HorseNeigh.wav");
            AudioClip horseGallop = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HorseGallop.wav");
            SpawnFleeingHorse(
                propsRoot.transform, terrain, playerRig, "PlainsHorse_1",
                ProjectRoot + "/Art/Characters/Cheval_1/cheval_1.obj", ProjectRoot + "/Art/Characters/Cheval_1/Cheval_1_Albedo.png", MaterialsDir + "/Mat_Cheval1_Flee.mat",
                startPos: new Vector3(8.2f, 0f, 24.5f), startYaw: -115f, scale: 1.18f,
                escapePath: new[] { new Vector3(18.0f, 0f, 22.0f), new Vector3(36.0f, 0f, 16.0f), new Vector3(68.0f, 0f, 10.0f) },
                neighClip: horseNeigh, gallopClip: horseGallop
            );
            SpawnFleeingHorse(
                propsRoot.transform, terrain, playerRig, "PlainsHorse_2",
                aRoot + "/Cheval2/Cheval2.obj", aRoot + "/Cheval2/Cheval2_Albedo.png", MaterialsDir + "/Mat_Cheval2.mat",
                startPos: new Vector3(-11.5f, 0f, 88.0f), startYaw: 120f, scale: 2.15f,
                escapePath: new[] { new Vector3(-22.0f, 0f, 86.0f), new Vector3(-44.0f, 0f, 80.0f), new Vector3(-78.0f, 0f, 74.0f) },
                neighClip: horseNeigh, gallopClip: horseGallop
            );
        }

        private static CampfireRestController BuildCampSiteController(
            Transform envRoot, GameObject playerRig, Transform camTransform, Terrain terrain, Light sunLight,
            Image sleepFadeImg, TMP_Text campBannerTxt)
        {
            var campRoot = new GameObject("CampSite_DynamicRoot");
            campRoot.transform.SetParent(envRoot, false);

            string campArt = ProjectRoot + "/Art/Props/Camp";
            // 1. 3D Campfire at center
            GameObject fireModel = AssetDatabase.LoadAssetAtPath<GameObject>(campArt + "/Campfire/Campfire.obj");
            if (fireModel != null)
            {
                Texture2D fAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(campArt + "/Campfire/Campfire_Albedo.png");
                Material fMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_Campfire.mat", fAlb, null, Color.white, smoothness: 0.08f, doubleSided: true);
                GameObject fGo = (GameObject)PrefabUtility.InstantiatePrefab(fireModel);
                fGo.name = "Campfire_3D";
                fGo.transform.SetParent(campRoot.transform, false);
                fGo.transform.localPosition = Vector3.zero;
                fGo.transform.localScale = Vector3.one * 1.45f;
                foreach (MeshRenderer mr in fGo.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = fMat;
            }

            // 2. 3D Tent pitched right behind the campfire
            GameObject tentModel = AssetDatabase.LoadAssetAtPath<GameObject>(campArt + "/Tente/Tente.obj");
            if (tentModel != null)
            {
                Texture2D tAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(campArt + "/Tente/Tente_Albedo.png");
                Material tMat = CreateUrpLitMaterial(MaterialsDir + "/Mat_Tente.mat", tAlb, null, Color.white, smoothness: 0.06f, doubleSided: true);
                GameObject tGo = (GameObject)PrefabUtility.InstantiatePrefab(tentModel);
                tGo.name = "Tente_3D";
                tGo.transform.SetParent(campRoot.transform, false);
                tGo.transform.localPosition = new Vector3(0.45f, -0.05f, -2.35f);
                tGo.transform.localRotation = Quaternion.Euler(0f, -15f, 0f);
                tGo.transform.localScale = Vector3.one * 3.55f;
                foreach (MeshRenderer mr in tGo.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = tMat;
            }

            // 3. Warm Flickering Fire PointLight
            var lightGo = new GameObject("CampfireLight");
            lightGo.transform.SetParent(campRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            var fireLight = lightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1.0f, 0.56f, 0.18f, 1f);
            fireLight.intensity = 3.5f;
            fireLight.range = 18f;

            // 4. Animated Rising Flames ParticleSystem (warm orange-gold additive glow!)
            Material flashMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_MuzzleFlash.mat");
            var flameGo = new GameObject("CampfireFlames");
            flameGo.transform.SetParent(campRoot.transform, false);
            flameGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            flameGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var flamePs = flameGo.AddComponent<ParticleSystem>();
            var fm = flamePs.main;
            fm.loop = true;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.65f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.78f, 0.20f, 0.95f), new Color(1.0f, 0.34f, 0.06f, 0.85f));
            fm.maxParticles = 60;
            var fe = flamePs.emission; fe.rateOverTime = 34f;
            var fs = flamePs.shape; fs.shapeType = ParticleSystemShapeType.Cone; fs.angle = 16f; fs.radius = 0.24f;
            var fSize = flamePs.sizeOverLifetime; fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(1f, 0.12f)));
            if (flashMat != null) flameGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = flashMat;

            // 5. Rising Woodsmoke Plume ParticleSystem
            Material dustMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_DustMote.mat");
            var smokeGo = new GameObject("CampfireSmoke");
            smokeGo.transform.SetParent(campRoot.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var smokePs = smokeGo.AddComponent<ParticleSystem>();
            var sm = smokePs.main;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.68f, 0.65f, 0.62f, 0.42f), new Color(0.42f, 0.40f, 0.38f, 0.28f));
            sm.maxParticles = 60;
            var se = smokePs.emission; se.rateOverTime = 12f;
            var ss = smokePs.shape; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 20f; ss.radius = 0.22f;
            var sSize = smokePs.sizeOverLifetime; sSize.enabled = true;
            sSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.5f)));
            if (dustMat != null) smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMat;

            campRoot.SetActive(false);

            var ctrl = playerRig.AddComponent<CampfireRestController>();
            SerializedObject cso = new SerializedObject(ctrl);
            cso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            cso.FindProperty("cameraTransform").objectReferenceValue = camTransform;
            cso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            cso.FindProperty("sunLight").objectReferenceValue = sunLight;
            cso.FindProperty("campRootObject").objectReferenceValue = campRoot;
            cso.FindProperty("firePointLight").objectReferenceValue = fireLight;
            cso.FindProperty("flameParticles").objectReferenceValue = flamePs;
            cso.FindProperty("smokeParticles").objectReferenceValue = smokePs;
            cso.FindProperty("sleepFadeOverlay").objectReferenceValue = sleepFadeImg;
            cso.FindProperty("campBannerText").objectReferenceValue = campBannerTxt;
            cso.FindProperty("fireCrackleClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CampfireCrackle.wav");
            cso.ApplyModifiedPropertiesWithoutUndo();
            return ctrl;
        }

        private static BossDuelConfigSO BuildBoss2DuelConfig(AudioClip bossShotClip)
        {
            string path = SettingsDir + "/BossDuelConfig_Boss2.asset";
            BossDuelConfigSO cfg = AssetDatabase.LoadAssetAtPath<BossDuelConfigSO>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<BossDuelConfigSO>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            cfg.bossName = "EL DIABLO";
            cfg.readyDurationSeconds = 1.20f;
            cfg.steadyMinWaitSeconds = 0.25f;
            cfg.steadyMaxWaitSeconds = 3.6f;
            cfg.minReactionMs = 580;
            cfg.maxReactionMs = 680;
            cfg.duelAmbienceClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Ambience/duel.mp3");
            cfg.readyCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelReady.wav");
            cfg.steadyCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelSteady.wav");
            cfg.goCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelGo.wav");
            cfg.bossShotClip = bossShotClip;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        // =========================================================================
        // 6C. SCENE 04: LEVEL 3 — FORÊT DE L'OUEST (WOODLAND TRAIL + 2-4 RANDOM ENEMIES/WAVE)
        // =========================================================================
        private static void BuildLevel3ForestScene(
            TMP_FontAsset font,
            GameObject gameManagerPrefab,
            TumbleweedController tumbleweedPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PrefabUtility.InstantiatePrefab(gameManagerPrefab);
            CreateEventSystem();

            // --- 1. SUN-DAPPLED WESTERN PINE FOREST LIGHTING & ATMOSPHERE ---
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_WesternGoldenSky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.56f, 0.52f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.52f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.24f, 0.16f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.58f, 0.66f, 0.56f, 1f);
            RenderSettings.fogDensity = 0.0042f;

            var sunGo = new GameObject("ForestSunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.78f, 1f);
            sun.intensity = 2.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.80f;
            sunGo.transform.rotation = Quaternion.Euler(36f, 125f, 0f);
            RenderSettings.sun = sun;

            var bounceGo = new GameObject("ForestCanopyBounce");
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.48f, 0.62f, 0.46f, 1f);
            bounce.intensity = 0.38f;
            bounce.shadows = LightShadows.None;
            bounceGo.transform.rotation = Quaternion.Euler(45f, -55f, 0f);

            BuildWesternPostProcessingVolume();

            // Winding ~240m Woodland Trail (true 3x Level 1 length!) with 13 randomized 2-4 enemy waves!
            Vector3[] waypoints =
            {
                new Vector3(  0.0f, 0f,  12.0f), // 0: Wave 1 — Orée de la Forêt
                new Vector3(  6.5f, 0f,  30.0f), // 1: Wave 2 — Sentier des Sapins
                new Vector3(  2.0f, 0f,  48.0f), // 2: Wave 3 — Souches & Rochers
                new Vector3( -7.5f, 0f,  66.0f), // 3: Wave 4 — Clairière du Trappeur
                new Vector3( -3.5f, 0f,  84.5f), // 4: Wave 5 — Bois Morts
                new Vector3(  6.0f, 0f, 102.5f), // 5: Wave 6 — Embuscade des Chênes
                new Vector3( 12.0f, 0f, 121.0f), // 6: Wave 7 — Ravin Moussu
                new Vector3(  5.5f, 0f, 139.5f), // 7: Wave 8 — Crête des Pins
                new Vector3( -5.0f, 0f, 158.0f), // 8: Wave 9 — Camp des Bûcherons
                new Vector3(-11.0f, 0f, 176.5f), // 9: Wave 10 — Vallon Sombre
                new Vector3( -4.5f, 0f, 195.0f), // 10: Wave 11 — Passage des Souches
                new Vector3(  4.0f, 0f, 213.5f), // 11: Wave 12 — Dernier Virage
                new Vector3(  0.0f, 0f, 232.0f)  // 12: Wave 13 — Clairière du Boss (+ Duel Grizzly Jack!)
            };

            var envRoot = new GameObject("WesternForestEnvironment");
            Terrain terrain = BuildLevel3ForestTerrain(envRoot.transform, waypoints);
            BuildWesternMountainRanges(envRoot.transform, 220f);
            BuildVolumetricCloudLayers(envRoot.transform);

            // --- 2. PLAYER RIG ---
            var playerRig = new GameObject("PlayerRig");
            Vector3 startPos = new Vector3(0f, 0f, -6.0f);
            float startGroundY = terrain.SampleHeight(startPos) + terrain.transform.position.y;
            playerRig.transform.position = new Vector3(startPos.x, startGroundY + 1.75f, startPos.z);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerRig.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 700f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            Transform heroIntroL2 = SpawnHeroForIntro(envRoot.transform, terrain, new Vector3(-2.3f, 0f, -10.5f), "Hero_IntroCharacter_L2");
            Transform fallenHeroBody = SpawnHeroForIntro(envRoot.transform, terrain, new Vector3(0f, 0f, -18f), "Hero_FallenDeathBody");
            if (fallenHeroBody != null) fallenHeroBody.gameObject.SetActive(false);

            FirstPersonColtController coltCtrl = BuildFirstPersonColtRig(camGo.transform);

            // 3D Wooden WANTED Board for Boss 3 (GRIZZLY JACK — $5000) at the start of Level 3!
            Transform posterTransformL3 = BuildWantedBoard(
                envRoot.transform, terrain, new Vector3(-1.35f, 0f, -6.2f),
                UiArtDir + "/Wanted_Boss3.png", MaterialsDir + "/Mat_WantedPoster_Boss3.mat", "WantedBoard_Boss3"
            );

            // --- 3. FOREST TREES, PINES, STUMPS, GRASS, STONES & TRAPPER CABIN ---
            BuildLevel3ForestProps(envRoot.transform, terrain, waypoints);

            // --- 4. 7 RANDOMIZED FOREST WAVES (2 TO 4 ENEMIES PER WAVE!) + BOSS 3 ---
            var enemiesRoot = new GameObject("Level3_ForestEnemies");
            string e1Obj = ProjectRoot + "/Art/Characters/Enemy1/Enemy1.obj";
            string e1Alb = ProjectRoot + "/Art/Characters/Enemy1/Enemy1_Albedo.png";
            string e1Mat = MaterialsDir + "/Mat_Enemy1.mat";
            string e2Obj = ProjectRoot + "/Art/Characters/Enemy2/Enemy2.obj";
            string e2Alb = ProjectRoot + "/Art/Characters/Enemy2/Enemy2_Albedo.png";
            string e2Mat = MaterialsDir + "/Mat_Enemy2.mat";

            string fRoot = ProjectRoot + "/Art/Props/Forest";
            string[] waveTitles =
            {
                "VAGUE 1 — ORÉE DE LA FORÊT",
                "VAGUE 2 — SENTIER DES SAPINS",
                "VAGUE 3 — SOUCHES & ROCHERS",
                "VAGUE 4 — CLAIRIÈRE DU TRAPPEUR",
                "VAGUE 5 — BOIS MORTS",
                "VAGUE 6 — EMBUSCADE DES CHÊNES",
                "VAGUE 7 — RAVIN MOUSSU",
                "VAGUE 8 — CRÊTE DES PINS",
                "VAGUE 9 — CAMP DES BÛCHERONS",
                "VAGUE 10 — VALLON SOMBRE",
                "VAGUE 11 — PASSAGE DES SOUCHES",
                "VAGUE 12 — DERNIER VIRAGE",
                "VAGUE 13 — CLAIRIÈRE DU DUEL"
            };

            var waveTargets = new OutlawTarget[waypoints.Length][];
            for (int w = 0; w < waypoints.Length; w++)
            {
                Vector3 wp = waypoints[w];
                Vector3 fwd = (w + 1 < waypoints.Length)
                    ? (waypoints[w + 1] - wp).normalized
                    : Vector3.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                (float fwdDist, float latDist, float peek, float delay, bool useE2)[] slots =
                {
                    (12.2f, -6.2f,  0.95f, 0.00f, (w % 2 == 0)),
                    (13.4f,  6.4f, -0.95f, 0.35f, (w % 2 != 0)),
                    (17.5f, -5.2f,  0.85f, 0.70f, true),
                    (18.2f,  5.6f, -0.85f, 1.05f, false)
                };

                waveTargets[w] = new OutlawTarget[slots.Length];
                for (int s = 0; s < slots.Length; s++)
                {
                    var sl = slots[s];
                    float sideSign = Mathf.Sign(sl.latDist);
                    Vector3 coverPos = wp + fwd * sl.fwdDist + right * sl.latDist;
                    Vector3 flankPos = coverPos - right * (sideSign * 1.8f) + fwd * 0.8f;
                    Vector3 behindPos = coverPos + right * (sideSign * 6.5f) + fwd * 2.0f;
                    Vector3 alleyPos = coverPos + right * (sideSign * 3.0f) + fwd * 1.0f;

                    if (s < 2)
                    {
                        Vector3 covPropPos = coverPos - fwd * 1.55f;
                        bool useStump = ((w + s) % 2 == 0);
                        GameObject covGo = PlaceImportedProp(
                            envRoot.transform, terrain, $"ForestCover_W{w + 1}_{s + 1}",
                            useStump ? fRoot + "/Souche/Souche.obj" : fRoot + "/ForestStone/ForestStone.obj",
                            useStump ? fRoot + "/Souche/Souche_Albedo.png" : fRoot + "/ForestStone/ForestStone_Albedo.png",
                            null,
                            useStump ? MaterialsDir + "/Mat_Souche.mat" : MaterialsDir + "/Mat_ForestStone.mat",
                            covPropPos.x, covPropPos.z, (w * 71f + s * 97f) % 360f,
                            useStump ? 2.5f : 2.7f, 0.06f
                        );
                        AddCoverCollider(covGo, new Vector3(0.95f, 0.58f, 0.85f));
                    }

                    waveTargets[w][s] = SpawnOutlaw(
                        enemiesRoot.transform, terrain, $"ForestOutlaw_W{w + 1}_{s + 1}",
                        sl.useE2 ? e2Obj : e1Obj,
                        sl.useE2 ? e2Alb : e1Alb,
                        sl.useE2 ? e2Mat : e1Mat,
                        scale: 2.05f,
                        hp: (w >= 4 && s >= 2) ? 3 : 2,
                        isBoss: false,
                        damage: 13,
                        runSpeed: 4.45f,
                        behindBuilding: behindPos,
                        alleyExit: alleyPos,
                        coverSpot: coverPos,
                        flankSpot: flankPos,
                        delaySec: sl.delay,
                        sidePeek: sl.peek
                    );
                }
            }

            // End-of-Level 3 Boss (GRIZZLY JACK — faster 550-650ms duel reaction!)
            Vector3 finalWp = waypoints[waypoints.Length - 1];
            Vector3 boss3Stand = finalWp + new Vector3(0f, 0f, 12.0f);
            Vector3 boss3Spawn = boss3Stand + new Vector3(7.5f, 0f, 3.0f);
            OutlawTarget level3Boss = SpawnOutlaw(
                enemiesRoot.transform, terrain, "Boss3_GrizzlyJack",
                ProjectRoot + "/Art/Characters/Boss1/Boss1.obj", ProjectRoot + "/Art/Characters/Boss1/Boss1_Albedo.png", MaterialsDir + "/Mat_Boss1.mat",
                scale: 2.25f, hp: 1, isBoss: true, damage: 999, runSpeed: 3.8f,
                behindBuilding: boss3Spawn,
                alleyExit: Vector3.Lerp(boss3Spawn, boss3Stand, 0.5f),
                coverSpot: boss3Stand,
                flankSpot: boss3Stand,
                delaySec: 0f,
                sidePeek: 0f,
                rooftop: false
            );

            // --- 5. LEVEL 3 HUD ---
            Canvas hudCanvas = CreateScreenCanvas("Level3HudCanvas");
            var hudRoot = new GameObject("GameplayHud");
            hudRoot.transform.SetParent(hudCanvas.transform, false);
            StretchFull(hudRoot.AddComponent<RectTransform>());
            hudRoot.AddComponent<SafeAreaFitter>();

            Sprite btnNorm = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonNormal.png");
            Sprite btnHover = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonHover.png");
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_PanelFrame.png");

            var crossGo = new GameObject("Crosshair");
            crossGo.transform.SetParent(hudCanvas.transform, false);
            var crossRt = crossGo.AddComponent<RectTransform>();
            crossRt.anchorMin = new Vector2(0.5f, 0.5f);
            crossRt.anchorMax = new Vector2(0.5f, 0.5f);
            crossRt.anchoredPosition = Vector2.zero;
            crossRt.sizeDelta = new Vector2(46, 46);
            CreateCrosshairBar(crossGo.transform, new Vector2(30, 4), new Color(0.98f, 0.82f, 0.44f, 0.90f), 0f);
            CreateCrosshairBar(crossGo.transform, new Vector2(4, 30), new Color(0.98f, 0.82f, 0.44f, 0.90f), 0f);

            var hitMarkerGo = new GameObject("HitMarker");
            hitMarkerGo.transform.SetParent(hudCanvas.transform, false);
            var hmRt = hitMarkerGo.AddComponent<RectTransform>();
            hmRt.anchorMin = new Vector2(0.5f, 0.5f);
            hmRt.anchorMax = new Vector2(0.5f, 0.5f);
            hmRt.anchoredPosition = Vector2.zero;
            hmRt.sizeDelta = new Vector2(64, 64);
            CreateCrosshairBar(hitMarkerGo.transform, new Vector2(42, 6), new Color(1.0f, 0.22f, 0.16f, 0.98f), 45f);
            CreateCrosshairBar(hitMarkerGo.transform, new Vector2(42, 6), new Color(1.0f, 0.22f, 0.16f, 0.98f), -45f);
            hitMarkerGo.SetActive(false);

            TMP_Text statusTxt = CreateText(hudRoot.transform, "StatusText", "NIVEAU 3 — FORÊT DE L'OUEST", font, 28, new Color(0.99f, 0.90f, 0.68f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(statusTxt.rectTransform, 0, -24, 720, 46);

            TMP_Text headshotTxt = CreateText(hudRoot.transform, "HeadshotBanner", "HEADSHOT!", font, 44, new Color(1.0f, 0.82f, 0.24f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(headshotTxt.rectTransform, 0, -108, 420, 60);
            headshotTxt.gameObject.SetActive(false);

            TMP_Text chewFeedbackTxt = CreateText(hudRoot.transform, "ChewTobaccoFeedback", "Vous chiquez du tabac  +30 PV", font, 34, new Color(0.76f, 0.98f, 0.56f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(chewFeedbackTxt.rectTransform, 0, -172, 760, 56);
            chewFeedbackTxt.gameObject.SetActive(false);

            TMP_Text duelSignalTxt = CreateText(hudCanvas.transform, "DuelSignalText", "READY", font, 96, new Color(1.0f, 0.86f, 0.42f, 1f), TextAlignmentOptions.Center);
            var dsRt = duelSignalTxt.rectTransform;
            dsRt.anchorMin = new Vector2(0.5f, 0.5f);
            dsRt.anchorMax = new Vector2(0.5f, 0.5f);
            dsRt.anchoredPosition = new Vector2(0, 72);
            dsRt.sizeDelta = new Vector2(960, 140);
            duelSignalTxt.gameObject.SetActive(false);

            TMP_Text ammoTxt = CreateText(hudRoot.transform, "AmmoText", "6 / 6", font, 38, new Color(0.99f, 0.92f, 0.76f, 1f), TextAlignmentOptions.Right);
            var ammoRt = ammoTxt.rectTransform;
            ammoRt.anchorMin = new Vector2(1, 1);
            ammoRt.anchorMax = new Vector2(1, 1);
            ammoRt.pivot = new Vector2(1, 1);
            ammoRt.anchoredPosition = new Vector2(-42, -24);
            ammoRt.sizeDelta = new Vector2(360, 56);

            var dmgFlashGo = new GameObject("DamageFlashOverlay");
            dmgFlashGo.transform.SetParent(hudCanvas.transform, false);
            var dmgFlashImg = dmgFlashGo.AddComponent<Image>();
            dmgFlashImg.color = new Color(0.75f, 0.06f, 0.04f, 0f);
            dmgFlashImg.raycastTarget = false;
            StretchFull(dmgFlashImg.rectTransform);

            GameObject backBtn = CreateWesternButton(hudRoot.transform, "Btn_Menu", "btn_back", "MENU", font, btnNorm, btnHover, new Vector2(240, 68), 24);
            PositionTopLeft(backBtn.GetComponent<RectTransform>(), 30, -24);

            var hpBarBg = new GameObject("HealthBarBg");
            hpBarBg.transform.SetParent(hudRoot.transform, false);
            var hpBgImg = hpBarBg.AddComponent<Image>();
            hpBgImg.sprite = btnNorm;
            hpBgImg.type = Image.Type.Sliced;
            var hpBgRt = hpBgImg.rectTransform;
            hpBgRt.anchorMin = new Vector2(0, 1);
            hpBgRt.anchorMax = new Vector2(0, 1);
            hpBgRt.pivot = new Vector2(0, 1);
            hpBgRt.anchoredPosition = new Vector2(30, -106);
            hpBgRt.sizeDelta = new Vector2(330, 44);

            var hpFillGo = new GameObject("HealthBarFill");
            hpFillGo.transform.SetParent(hpBarBg.transform, false);
            var hpFillImg = hpFillGo.AddComponent<Image>();
            hpFillImg.color = new Color(0.76f, 0.20f, 0.14f, 1f);
            hpFillImg.type = Image.Type.Filled;
            hpFillImg.fillMethod = Image.FillMethod.Horizontal;
            hpFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            hpFillImg.fillAmount = 1f;
            var hpFillRt = hpFillImg.rectTransform;
            StretchFull(hpFillRt);
            hpFillRt.offsetMin = new Vector2(8, 7);
            hpFillRt.offsetMax = new Vector2(-8, -7);

            TMP_Text hpLabelTxt = CreateText(hpBarBg.transform, "HealthLabel", "100 / 100", font, 22, new Color(0.99f, 0.95f, 0.88f, 1f), TextAlignmentOptions.Center);
            StretchFull(hpLabelTxt.rectTransform);

            GameObject recenterBtn = CreateWesternButton(hudRoot.transform, "Btn_Recenter", "btn_recenter", "RECENTRER", font, btnNorm, btnHover, new Vector2(260, 78), 26);
            var recRt = recenterBtn.GetComponent<RectTransform>();
            recRt.anchorMin = new Vector2(0, 0);
            recRt.anchorMax = new Vector2(0, 0);
            recRt.pivot = new Vector2(0, 0);
            recRt.anchoredPosition = new Vector2(36, 32);

            Sprite tobaccoSprite = LoadOrImportUiSprite(UiArtDir + "/UI_ChewTobaccoIcon.png");
            GameObject tobaccoBtn = CreateWesternButton(hudRoot.transform, "Btn_ChewTobacco", "", "", font, btnNorm, btnHover, new Vector2(148, 148), 26);
            var tobRt = tobaccoBtn.GetComponent<RectTransform>();
            tobRt.anchorMin = new Vector2(0, 0);
            tobRt.anchorMax = new Vector2(0, 0);
            tobRt.pivot = new Vector2(0, 0);
            tobRt.anchoredPosition = new Vector2(36, 132);

            var tobIconGo = new GameObject("TobaccoIcon");
            tobIconGo.transform.SetParent(tobaccoBtn.transform, false);
            var tobIconImg = tobIconGo.AddComponent<Image>();
            tobIconImg.sprite = tobaccoSprite;
            tobIconImg.preserveAspect = true;
            tobIconImg.raycastTarget = false;
            var tobIconRt = tobIconImg.rectTransform;
            tobIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            tobIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            tobIconRt.anchoredPosition = Vector2.zero;
            tobIconRt.sizeDelta = new Vector2(118, 118);

            TMP_Text tobaccoLabel = CreateText(tobaccoBtn.transform, "CountBadge", "x3", font, 32, new Color(0.99f, 0.90f, 0.52f, 1f), TextAlignmentOptions.Right);
            var badgeRt = tobaccoLabel.rectTransform;
            badgeRt.anchorMin = new Vector2(1, 0);
            badgeRt.anchorMax = new Vector2(1, 0);
            badgeRt.pivot = new Vector2(1, 0);
            badgeRt.anchoredPosition = new Vector2(-12, 8);
            badgeRt.sizeDelta = new Vector2(76, 40);

            // Bottom-left Campfire Rest Button for Level 3 (1 tent camp, restores 100% HP!)
            GameObject campBtnL3 = CreateWesternButton(hudRoot.transform, "Btn_CampfireRest", "", "CAMP (1)", font, btnNorm, btnHover, new Vector2(148, 72), 22);
            ForceSingleLineButtonLabel(campBtnL3, 16, 22);
            var campBtnRtL3 = campBtnL3.GetComponent<RectTransform>();
            campBtnRtL3.anchorMin = new Vector2(0, 0);
            campBtnRtL3.anchorMax = new Vector2(0, 0);
            campBtnRtL3.pivot = new Vector2(0, 0);
            campBtnRtL3.anchoredPosition = new Vector2(36, 298);
            TMP_Text campBtnLabelL3 = campBtnL3.GetComponentInChildren<TMP_Text>();
            if (campBtnLabelL3 != null) campBtnLabelL3.color = new Color(1.0f, 0.80f, 0.42f, 1f);

            var sleepFadeGoL3 = new GameObject("SleepFadeOverlay");
            sleepFadeGoL3.transform.SetParent(hudCanvas.transform, false);
            var sleepFadeImgL3 = sleepFadeGoL3.AddComponent<Image>();
            sleepFadeImgL3.color = new Color(0.02f, 0.02f, 0.05f, 0f);
            sleepFadeImgL3.raycastTarget = false;
            StretchFull(sleepFadeImgL3.rectTransform);
            sleepFadeGoL3.SetActive(false);

            TMP_Text campBannerTxtL3 = CreateText(hudCanvas.transform, "CampBannerText", "CAMPEMENT — LA NUIT TOMBE...", font, 44, new Color(1.0f, 0.80f, 0.42f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(campBannerTxtL3.rectTransform, 0, -90, 920, 68);
            campBannerTxtL3.gameObject.SetActive(false);

            CampfireRestController campRestCtrlL3 = BuildCampSiteController(
                envRoot.transform, playerRig, camGo.transform, terrain, sun,
                sleepFadeImgL3, campBannerTxtL3
            );

            GameObject reloadBtn = CreateWesternButton(hudRoot.transform, "Btn_Reload", "btn_reload", "RECHARGER", font, btnNorm, btnHover, new Vector2(236, 74), 24);
            var relRt = reloadBtn.GetComponent<RectTransform>();
            relRt.anchorMin = new Vector2(1, 0);
            relRt.anchorMax = new Vector2(1, 0);
            relRt.pivot = new Vector2(1, 0);
            relRt.anchoredPosition = new Vector2(-42, 294);

            GameObject fireBtn = CreateWesternButton(hudRoot.transform, "Btn_Fire", "btn_fire", "TIRER", font, btnNorm, btnHover, new Vector2(236, 236), 42);
            var fireRt = fireBtn.GetComponent<RectTransform>();
            fireRt.anchorMin = new Vector2(1, 0);
            fireRt.anchorMax = new Vector2(1, 0);
            fireRt.pivot = new Vector2(1, 0);
            fireRt.anchoredPosition = new Vector2(-42, 30);

            GameObject victoryPanel = CreateModalBackdrop(hudCanvas.transform, "VictoryModal", panelSprite, new Vector2(960, 460), out RectTransform vicCard);
            TMP_Text vicTitle = CreateText(vicCard, "Title", "NIVEAU 3 TERMINÉ !", font, 42, new Color(0.98f, 0.84f, 0.50f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicTitle.rectTransform, 0, -38, 860, 60);
            TMP_Text vicBody = CreateText(vicCard, "Body", "Grizzly Jack est vaincu. La forêt est libre !", font, 26, new Color(0.95f, 0.89f, 0.78f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicBody.rectTransform, 0, -112, 840, 64);
            TMP_Text vicCodeTxt = CreateText(vicCard, "VictoryCodeText", "CODE NIVEAU 4 :  T2H9C5", font, 38, new Color(1.0f, 0.86f, 0.36f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(vicCodeTxt.rectTransform, 0, -196, 840, 72);
            GameObject vicMenuBtn = CreateWesternButton(vicCard, "Btn_VictoryMenu", "btn_back", "RETOUR AU MENU", font, btnNorm, btnHover, new Vector2(400, 82), 26);
            ForceSingleLineButtonLabel(vicMenuBtn, 20, 26);
            AnchorBottomCenter(vicMenuBtn.GetComponent<RectTransform>(), 0, 40, 400, 82);
            victoryPanel.SetActive(false);

            GameObject gameOverPanel = CreateModalBackdrop(hudCanvas.transform, "GameOverModal", panelSprite, new Vector2(980, 440), out RectTransform goCard);
            TMP_Text goTitle = CreateText(goCard, "Title", "VOUS ÊTES MORT", font, 44, new Color(0.95f, 0.28f, 0.20f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(goTitle.gameObject, "gameover_title", true);
            AnchorTopCenter(goTitle.rectTransform, 0, -42, 880, 64);
            TMP_Text goBody = CreateText(goCard, "Body", "Les hors-la-loi de la forêt ont eu raison de vous.", font, 25, new Color(0.95f, 0.89f, 0.78f, 1f), TextAlignmentOptions.Center);
            AnchorTopCenter(goBody.rectTransform, 0, -136, 860, 100);
            GameObject retryBtn = CreateWesternButton(goCard, "Btn_Retry", "btn_retry", "RECOMMENCER", font, btnNorm, btnHover, new Vector2(390, 82), 26);
            ForceSingleLineButtonLabel(retryBtn, 20, 26);
            AnchorBottomCenter(retryBtn.GetComponent<RectTransform>(), -215, 40, 390, 82);
            GameObject goMenuBtn = CreateWesternButton(goCard, "Btn_GameOverMenu", "btn_back", "RETOUR AU MENU", font, btnNorm, btnHover, new Vector2(390, 82), 26);
            ForceSingleLineButtonLabel(goMenuBtn, 20, 26);
            AnchorBottomCenter(goMenuBtn.GetComponent<RectTransform>(), 215, 40, 390, 82);
            gameOverPanel.SetActive(false);

            // --- 6. WIRE CONTROLLERS ---
            AudioClip step1 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CowboyStep_1.wav");
            AudioClip step2 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_CowboyStep_2.wav");
            AudioClip shotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_RevolverShot.wav");
            AudioClip reloadSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_RevolverReload.wav");
            AudioClip enemyShotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_EnemyShot.wav");
            AudioClip hitSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HitConfirm.wav");
            AudioClip headshotSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_HeadshotDing.wav");
            AudioClip hurtSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_PlayerHurt.wav");
            AudioClip bodyFallSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_BodyFall.wav");
            AudioClip chewTobaccoSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_ChewTobacco.wav");
            AudioClip tapSfxL3 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_WantedTap.wav");
            AudioClip wantedIntroMusicL3 = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/WantedIntro_7s.mp3");
            AudioClip lvl3Music = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Music/level_3.mp3");

            BossDuelConfigSO boss3DuelConfig = BuildBoss3DuelConfig(enemyShotSfx);

            var healthCtrl = playerRig.AddComponent<PlayerHealthController>();
            SerializedObject hso = new SerializedObject(healthCtrl);
            hso.FindProperty("maxHealth").intValue = 100;
            hso.FindProperty("healthFillImage").objectReferenceValue = hpFillImg;
            hso.FindProperty("healthLabelText").objectReferenceValue = hpLabelTxt;
            hso.FindProperty("damageFlashOverlay").objectReferenceValue = dmgFlashImg;
            hso.FindProperty("playerHurtClip").objectReferenceValue = hurtSfx;
            hso.ApplyModifiedPropertiesWithoutUndo();

            var deathSeq = playerRig.AddComponent<PlayerDeathSequence>();
            SerializedObject dso = new SerializedObject(deathSeq);
            dso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            dso.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            dso.FindProperty("fallenHeroBody").objectReferenceValue = fallenHeroBody;
            dso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            dso.FindProperty("gameplayHudRoot").objectReferenceValue = hudRoot;
            dso.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
            dso.FindProperty("bodyFallImpactClip").objectReferenceValue = bodyFallSfx;
            dso.ApplyModifiedPropertiesWithoutUndo();

            WeaponConfigSO coltConfig = BuildColtWeaponConfig(shotSfx, reloadSfx);
            if (coltCtrl != null)
            {
                SerializedObject cso = new SerializedObject(coltCtrl);
                cso.FindProperty("weaponConfig").objectReferenceValue = coltConfig;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            var gyroCtrl = playerRig.AddComponent<Level1GyroAimController>();
            SerializedObject gso = new SerializedObject(gyroCtrl);
            gso.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            gso.ApplyModifiedPropertiesWithoutUndo();

            var wantedCtrlL3 = playerRig.AddComponent<WantedIntroController>();
            SerializedObject wso3 = new SerializedObject(wantedCtrlL3);
            wso3.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            wso3.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            wso3.FindProperty("heroCharacterTransform").objectReferenceValue = heroIntroL2;
            wso3.FindProperty("wantedPosterTransform").objectReferenceValue = posterTransformL3;
            wso3.FindProperty("heroStartPosition").vector3Value = new Vector3(-2.3f, startGroundY, -10.5f);
            wso3.FindProperty("heroEndPosition").vector3Value = new Vector3(-1.55f, startGroundY, -7.2f);
            wso3.FindProperty("gameplayStartPosition").vector3Value = new Vector3(0f, startGroundY + 1.75f, -6.0f);
            wso3.FindProperty("footstepClipA").objectReferenceValue = step1;
            wso3.FindProperty("footstepClipB").objectReferenceValue = step2;
            wso3.FindProperty("footstepVolume").floatValue = 0.015f;
            wso3.FindProperty("wantedTapClip").objectReferenceValue = tapSfxL3;
            wso3.FindProperty("wantedTapVolume").floatValue = 0.10f;
            wso3.FindProperty("wantedIntroMusicClip").objectReferenceValue = wantedIntroMusicL3;
            wso3.FindProperty("wantedIntroMusicVolume").floatValue = 0.78f;
            wso3.FindProperty("level1MusicClip").objectReferenceValue = lvl3Music;
            wso3.ApplyModifiedPropertiesWithoutUndo();

            var bossDuelCtrl = playerRig.AddComponent<BossDuelController>();
            SerializedObject bdso = new SerializedObject(bossDuelCtrl);
            bdso.FindProperty("duelConfig").objectReferenceValue = boss3DuelConfig;
            bdso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            bdso.FindProperty("mainCamera").objectReferenceValue = cam;
            bdso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            bdso.FindProperty("playerWeapon").objectReferenceValue = coltCtrl;
            bdso.FindProperty("gyroAim").objectReferenceValue = gyroCtrl;
            bdso.FindProperty("playerHealth").objectReferenceValue = healthCtrl;
            bdso.FindProperty("duelSignalText").objectReferenceValue = duelSignalTxt;
            bdso.FindProperty("playerDrawShotClip").objectReferenceValue = shotSfx;
            bdso.ApplyModifiedPropertiesWithoutUndo();

            var railCtrl = playerRig.AddComponent<Level1RailController>();
            SerializedObject rso = new SerializedObject(railCtrl);
            rso.FindProperty("currentLevelNumber").intValue = 3;
            rso.FindProperty("levelDisplayTitle").stringValue = "NIVEAU 3 — FORÊT DE L'OUEST";
            rso.FindProperty("levelMusicClip").objectReferenceValue = lvl3Music;
            rso.FindProperty("randomizeWaveEnemyCount").boolValue = true;
            rso.FindProperty("minRandomEnemiesPerWave").intValue = 2;
            rso.FindProperty("maxRandomEnemiesPerWave").intValue = 4;
            rso.FindProperty("wantedIntro").objectReferenceValue = wantedCtrlL3;
            rso.FindProperty("gyroAim").objectReferenceValue = gyroCtrl;
            rso.FindProperty("firstPersonColt").objectReferenceValue = coltCtrl;
            rso.FindProperty("playerHealth").objectReferenceValue = healthCtrl;
            rso.FindProperty("deathSequence").objectReferenceValue = deathSeq;
            rso.FindProperty("bossDuelController").objectReferenceValue = bossDuelCtrl;
            rso.FindProperty("campfireRest").objectReferenceValue = campRestCtrlL3;
            rso.FindProperty("campButton").objectReferenceValue = campBtnL3.GetComponent<Button>();
            rso.FindProperty("campButtonLabel").objectReferenceValue = campBtnLabelL3;
            rso.FindProperty("campMaxUses").intValue = 1;
            rso.FindProperty("levelBossTarget").objectReferenceValue = level3Boss;
            rso.FindProperty("bossDuelStandPosition").vector3Value = boss3Stand;
            rso.FindProperty("playerRig").objectReferenceValue = playerRig.transform;
            rso.FindProperty("mainCamera").objectReferenceValue = cam;
            rso.FindProperty("desertTerrain").objectReferenceValue = terrain;
            rso.FindProperty("walkSpeed").floatValue = 3.0f;
            rso.FindProperty("footstepVolume").floatValue = 0.015f;
            rso.FindProperty("hudRoot").objectReferenceValue = hudRoot;
            rso.FindProperty("crosshairRect").objectReferenceValue = crossRt;
            rso.FindProperty("fireButton").objectReferenceValue = fireBtn.GetComponent<Button>();
            rso.FindProperty("reloadButton").objectReferenceValue = reloadBtn.GetComponent<Button>();
            rso.FindProperty("recenterButton").objectReferenceValue = recenterBtn.GetComponent<Button>();
            rso.FindProperty("chewTobaccoButton").objectReferenceValue = tobaccoBtn.GetComponent<Button>();
            rso.FindProperty("chewTobaccoLabel").objectReferenceValue = tobaccoLabel;
            rso.FindProperty("chewFeedbackText").objectReferenceValue = chewFeedbackTxt;
            // Level 3 consumable balance: 2 chewing tobacco + 1 camp tent (future Level 4: 3 tobacco + 1 camp tent)
            rso.FindProperty("chewTobaccoMaxCharges").intValue = 2;
            rso.FindProperty("chewTobaccoHealAmount").intValue = 30;
            rso.FindProperty("chewTobaccoClip").objectReferenceValue = chewTobaccoSfx;
            rso.FindProperty("backToMenuButton").objectReferenceValue = backBtn.GetComponent<Button>();
            rso.FindProperty("statusText").objectReferenceValue = statusTxt;
            rso.FindProperty("ammoText").objectReferenceValue = ammoTxt;
            rso.FindProperty("hitMarkerObject").objectReferenceValue = hitMarkerGo;
            rso.FindProperty("headshotBannerText").objectReferenceValue = headshotTxt;
            rso.FindProperty("victoryPanel").objectReferenceValue = victoryPanel;
            rso.FindProperty("victoryCodeText").objectReferenceValue = vicCodeTxt;
            rso.FindProperty("victoryMenuButton").objectReferenceValue = vicMenuBtn.GetComponent<Button>();
            rso.FindProperty("retryButton").objectReferenceValue = retryBtn.GetComponent<Button>();
            rso.FindProperty("gameOverMenuButton").objectReferenceValue = goMenuBtn.GetComponent<Button>();
            rso.FindProperty("footstepA").objectReferenceValue = step1;
            rso.FindProperty("footstepB").objectReferenceValue = step2;
            rso.FindProperty("revolverShotClip").objectReferenceValue = shotSfx;
            rso.FindProperty("revolverReloadClip").objectReferenceValue = reloadSfx;
            rso.FindProperty("enemyShotClip").objectReferenceValue = enemyShotSfx;
            rso.FindProperty("hitConfirmClip").objectReferenceValue = hitSfx;
            rso.FindProperty("headshotClip").objectReferenceValue = headshotSfx;
            SerializedProperty railGrunts = rso.FindProperty("enemyHurtGruntClips");
            if (railGrunts != null)
            {
                railGrunts.arraySize = 8;
                for (int g = 0; g < 8; g++)
                {
                    railGrunts.GetArrayElementAtIndex(g).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + $"/Audio/SFX/SFX_EnemyHurt_{g + 1}.wav");
                }
            }

            SerializedProperty wpProp = rso.FindProperty("railWaypoints");
            wpProp.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                wpProp.GetArrayElementAtIndex(i).vector3Value = waypoints[i];
            }

            SerializedProperty zonesProp = rso.FindProperty("stopZones");
            zonesProp.arraySize = waypoints.Length;
            for (int w = 0; w < waypoints.Length; w++)
            {
                SetStopZone(zonesProp.GetArrayElementAtIndex(w), waveTitles[w], waypoints[w].z, w, waveTargets[w]);
            }
            rso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenesDir + "/04_Level3.unity");
        }

        private static Terrain BuildLevel3ForestTerrain(Transform parent, Vector3[] trailWaypoints)
        {
            string tdPath = EnvArtDir + "/WesternForest_Level3_TerrainData.asset";
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, tdPath);
            }

            const int hmRes = 257;
            const float sizeX = 320f;
            const float sizeZ = 380f;
            const float maxHeight = 18f;
            const float originX = -160f;
            const float originZ = -50f;

            td.heightmapResolution = hmRes;
            td.size = new Vector3(sizeX, maxHeight, sizeZ);

            float[,] heights = new float[hmRes, hmRes];
            for (int y = 0; y < hmRes; y++)
            {
                float nz = y / (float)(hmRes - 1);
                float wz = originZ + nz * sizeZ;
                for (int x = 0; x < hmRes; x++)
                {
                    float nx = x / (float)(hmRes - 1);
                    float wx = originX + nx * sizeX;

                    float minDist = 999f;
                    Vector3 p = new Vector3(wx, 0f, wz);
                    for (int i = 0; i < trailWaypoints.Length - 1; i++)
                    {
                        Vector3 a = trailWaypoints[i];
                        Vector3 b = trailWaypoints[i + 1];
                        Vector3 ab = b - a;
                        float lenSq = Mathf.Max(0.001f, ab.sqrMagnitude);
                        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
                        float d = Vector3.Distance(p, a + ab * t);
                        if (d < minDist) minDist = d;
                    }
                    float dStart = Vector3.Distance(p, new Vector3(0f, 0f, Mathf.Clamp(wz, -10f, 14f)));
                    if (dStart < minDist) minDist = dStart;

                    float hillFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7.5f, 36f, minDist));
                    float n1 = Mathf.PerlinNoise(wx * 0.022f + 4.1f, wz * 0.022f + 9.3f);
                    float n2 = Mathf.PerlinNoise(wx * 0.06f + 13.7f, wz * 0.06f + 2.8f);
                    float hMeters = Mathf.Clamp(0.8f + Mathf.Sin(wz * 0.03f) * 0.45f + (n1 * 7.0f + n2 * 2.0f) * hillFactor, 0.2f, maxHeight - 0.5f);
                    heights[y, x] = hMeters / maxHeight;
                }
            }
            td.SetHeights(0, 0, heights);

            TerrainLayer floorLayer = CreateTerrainLayer(
                EnvArtDir + "/Layer_ForestFloor.terrainlayer",
                TexturesDir + "/ForestFloor_Albedo.png",
                TexturesDir + "/DesertSand_Normal.png",
                new Vector2(8f, 8f)
            );
            TerrainLayer trailLayer = CreateTerrainLayer(
                EnvArtDir + "/Layer_ForestTrail.terrainlayer",
                TexturesDir + "/ForestTrail_Albedo.png",
                TexturesDir + "/DesertTrail_Normal.png",
                new Vector2(10f, 10f)
            );
            td.terrainLayers = new[] { floorLayer, trailLayer };

            const int alphaRes = 256;
            td.alphamapResolution = alphaRes;
            float[,,] splat = new float[alphaRes, alphaRes, 2];
            for (int y = 0; y < alphaRes; y++)
            {
                float nz = y / (float)(alphaRes - 1);
                float wz = originZ + nz * sizeZ;
                for (int x = 0; x < alphaRes; x++)
                {
                    float nx = x / (float)(alphaRes - 1);
                    float wx = originX + nx * sizeX;

                    float minDist = 999f;
                    Vector3 p = new Vector3(wx, 0f, wz);
                    for (int i = 0; i < trailWaypoints.Length - 1; i++)
                    {
                        Vector3 a = trailWaypoints[i];
                        Vector3 b = trailWaypoints[i + 1];
                        Vector3 ab = b - a;
                        float lenSq = Mathf.Max(0.001f, ab.sqrMagnitude);
                        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
                        float d = Vector3.Distance(p, a + ab * t);
                        if (d < minDist) minDist = d;
                    }
                    float dStart = Vector3.Distance(p, new Vector3(0f, 0f, Mathf.Clamp(wz, -10f, 14f)));
                    if (dStart < minDist) minDist = dStart;

                    float noiseEdge = (Mathf.PerlinNoise(wx * 0.14f + 5.1f, wz * 0.14f + 3.7f) - 0.5f) * 2.0f;
                    float trailW = 1f - Mathf.SmoothStep(3.2f, 6.8f, minDist + noiseEdge);
                    splat[y, x, 0] = 1f - trailW;
                    splat[y, x, 1] = trailW;
                }
            }
            td.SetAlphamaps(0, 0, splat);

            EditorUtility.SetDirty(td);
            GameObject terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "WesternForestTerrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(originX, 0f, originZ);
            Terrain tComp = terrainGo.GetComponent<Terrain>();
            tComp.heightmapPixelError = 4f;
            tComp.basemapDistance = 400f;
            tComp.shadowCastingMode = ShadowCastingMode.TwoSided;
            return tComp;
        }

        private static void BuildLevel3ForestProps(Transform parent, Terrain terrain, Vector3[] waypoints)
        {
            var propsRoot = new GameObject("ForestPropsAndTrees");
            propsRoot.transform.SetParent(parent, false);

            string fRoot = ProjectRoot + "/Art/Props/Forest";
            string bRoot = ProjectRoot + "/Art/Props/Buildings";
            string cRoot = ProjectRoot + "/Art/Props/Cover";

            (string obj, string alb, string mat, float minS, float maxS)[] trees =
            {
                (fRoot + "/Sapin1/Sapin1.obj", fRoot + "/Sapin1/Sapin1_Albedo.png", MaterialsDir + "/Mat_Sapin1.mat", 10.5f, 15.5f),
                (fRoot + "/Sapin2/Sapin2.obj", fRoot + "/Sapin2/Sapin2_Albedo.png", MaterialsDir + "/Mat_Sapin2.mat", 10.5f, 15.5f),
                (fRoot + "/Sapin3/Sapin3.obj", fRoot + "/Sapin3/Sapin3_Albedo.png", MaterialsDir + "/Mat_Sapin3.mat", 10.5f, 15.5f),
                (fRoot + "/Tree1/Tree1.obj", fRoot + "/Tree1/Tree1_Albedo.png", MaterialsDir + "/Mat_Tree1.mat", 9.5f, 14.0f),
                (fRoot + "/Tree2/Tree2.obj", fRoot + "/Tree2/Tree2_Albedo.png", MaterialsDir + "/Mat_Tree2.mat", 9.5f, 14.0f),
                (fRoot + "/Tree3/Tree3.obj", fRoot + "/Tree3/Tree3_Albedo.png", MaterialsDir + "/Mat_Tree3.mat", 9.5f, 14.0f),
                (fRoot + "/Tree4/Tree4.obj", fRoot + "/Tree4/Tree4_Albedo.png", MaterialsDir + "/Mat_Tree4.mat", 9.5f, 14.0f)
            };

            System.Random rng = new System.Random(3009);

            // 1. Dense Pines & Forest Trees framing both sides of the 240m woodland trail (keeping center road clear!)
            for (int i = 0; i < 116; i++)
            {
                int seg = i % (waypoints.Length - 1);
                float u = (float)rng.NextDouble();
                Vector3 center = Vector3.Lerp(waypoints[seg], waypoints[seg + 1], u);
                float side = (i % 2 == 0) ? -1f : 1f;
                float lat = side * Mathf.Lerp(9.5f, 28.0f, (float)rng.NextDouble());
                float tx = center.x + lat;
                float tz = center.z + Mathf.Lerp(-4f, 4f, (float)rng.NextDouble());
                var tr = trees[i % trees.Length];
                float sc = Mathf.Lerp(tr.minS, tr.maxS, (float)rng.NextDouble());
                PlaceImportedProp(propsRoot.transform, terrain, $"ForestTree_{i:00}", tr.obj, tr.alb, null, tr.mat, tx, tz, (float)rng.NextDouble() * 360f, sc, 0.12f);
            }

            // 2. Dead Trees, Mossy Stones & Stumps decorating the woodland shoulders
            for (int w = 0; w < waypoints.Length; w++)
            {
                Vector3 wp = waypoints[w];
                float side = (w % 2 == 0) ? -1f : 1f;
                PlaceImportedProp(propsRoot.transform, terrain, $"ForestDeadTree_{w}", fRoot + "/ForestDeadTree/ForestDeadTree.obj", fRoot + "/ForestDeadTree/ForestDeadTree_Albedo.png", null, MaterialsDir + "/Mat_ForestDeadTree.mat", wp.x + side * 12.5f, wp.z + 5.5f, w * 65f, 8.5f, 0.10f);
                PlaceImportedProp(propsRoot.transform, terrain, $"ForestDecorStone_{w}", fRoot + "/ForestStone/ForestStone.obj", fRoot + "/ForestStone/ForestStone_Albedo.png", null, MaterialsDir + "/Mat_ForestStone.mat", wp.x - side * 11.5f, wp.z + 3.0f, w * 110f, 3.8f, 0.08f);
            }

            // 3. Lush 3D Forest Grass & Ferns (Herbes1 & Herbes2) lining both edges of the dirt path
            for (int i = 0; i < 96; i++)
            {
                int seg = i % (waypoints.Length - 1);
                float u = (float)rng.NextDouble();
                Vector3 center = Vector3.Lerp(waypoints[seg], waypoints[seg + 1], u);
                float side = (i % 2 == 0) ? -1f : 1f;
                float lat = side * Mathf.Lerp(4.8f, 14.5f, (float)rng.NextDouble());
                bool h1 = (i % 2 == 0);
                PlaceImportedProp(
                    propsRoot.transform, terrain, $"ForestHerb_{i:00}",
                    h1 ? fRoot + "/Herbes1/Herbes1.obj" : fRoot + "/Herbes2/Herbes2.obj",
                    h1 ? fRoot + "/Herbes1/Herbes1_Albedo.png" : fRoot + "/Herbes2/Herbes2_Albedo.png",
                    null,
                    h1 ? MaterialsDir + "/Mat_Herbes1.mat" : MaterialsDir + "/Mat_Herbes2.mat",
                    center.x + lat, center.z + Mathf.Lerp(-2.5f, 2.5f, (float)rng.NextDouble()),
                    (float)rng.NextDouble() * 360f, Mathf.Lerp(1.3f, 2.2f, (float)rng.NextDouble()), 0.04f
                );
            }

            // 4. Rustic Trapper Cabin & Abandoned Wagon in the Forest Clearing
            PlaceImportedProp(propsRoot.transform, terrain, "Forest_TrapperCabin", bRoot + "/PetiteCabane/PetiteCabane.obj", bRoot + "/PetiteCabane/PetiteCabane_Albedo.png", null, MaterialsDir + "/Mat_PetiteCabane.mat", -22.5f, 76.5f, 75f, 12.0f, 0.12f, doubleSided: true);
            AddCoverCollider(PlaceImportedProp(propsRoot.transform, terrain, "Forest_Wagon", cRoot + "/Wagon/Wagon.obj", cRoot + "/Wagon/Wagon_Albedo.png", null, MaterialsDir + "/Mat_Wagon.mat", 14.5f, 118.0f, -40f, 4.5f, 0.06f), new Vector3(0.95f, 0.42f, 0.44f));
        }

        private static BossDuelConfigSO BuildBoss3DuelConfig(AudioClip bossShotClip)
        {
            string path = SettingsDir + "/BossDuelConfig_Boss3.asset";
            BossDuelConfigSO cfg = AssetDatabase.LoadAssetAtPath<BossDuelConfigSO>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<BossDuelConfigSO>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            cfg.bossName = "GRIZZLY JACK";
            cfg.readyDurationSeconds = 1.15f;
            cfg.steadyMinWaitSeconds = 0.25f;
            cfg.steadyMaxWaitSeconds = 3.5f;
            cfg.minReactionMs = 520;
            cfg.maxReactionMs = 620;
            cfg.duelAmbienceClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/Ambience/duel.mp3");
            cfg.readyCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelReady.wav");
            cfg.steadyCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelSteady.wav");
            cfg.goCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectRoot + "/Audio/SFX/SFX_DuelGo.wav");
            cfg.bossShotClip = bossShotClip;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        // =========================================================================
        // 7. SCENE 02: GAMEPLAY PLACEHOLDER (VERIFIES START GAME NAVIGATION)
        // =========================================================================
        private static void BuildGameplayPlaceholderScene(TMP_FontAsset font, GameObject gameManagerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PrefabUtility.InstantiatePrefab(gameManagerPrefab);
            CreateEventSystem();

            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Mat_WesternGoldenSky.mat");

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            Canvas canvas = CreateScreenCanvas("PlaceholderCanvas");
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_PanelFrame.png");
            Sprite btnNorm = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonNormal.png");
            Sprite btnHover = AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + "/UI_ButtonHover.png");

            CreateModalBackdrop(canvas.transform, "PlaceholderPanel", panelSprite, new Vector2(820, 440), out RectTransform card);

            TMP_Text title = CreateText(card, "Title", "PHASE 2 — SYSTÈME DE JEU", font, 36, new Color(0.96f, 0.82f, 0.54f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(title.gameObject, "placeholder_title", true);
            AnchorTopCenter(title.rectTransform, 0, -42, 740, 56);

            TMP_Text body = CreateText(card, "Body", "Le gameplay sera développé lors de la Phase 2.", font, 23, new Color(0.94f, 0.88f, 0.78f, 1f), TextAlignmentOptions.Center);
            AttachLocalizedKey(body.gameObject, "placeholder_body", false);
            AnchorTopCenter(body.rectTransform, 0, -124, 720, 190);

            GameObject backBtn = CreateWesternButton(card, "Btn_BackToMenu", "btn_back", "RETOUR AU MENU", font, btnNorm, btnHover, new Vector2(320, 66), 24);
            AnchorBottomCenter(backBtn.GetComponent<RectTransform>(), 0, 38, 320, 66);

            var ctrl = canvas.gameObject.AddComponent<GameplayPlaceholderController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("backToMenuButton").objectReferenceValue = backBtn.GetComponent<Button>();
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenesDir + "/02_GameplayPlaceholder.unity");
        }

        private static void ConfigureBuildScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenesDir + "/00_Intro.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/00_Loading.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/01_MainMenu.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/02_Level1.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/03_Level2.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/04_Level3.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/02_GameplayPlaceholder.unity", true)
            };
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        private static Material CreateUrpLitMaterial(
            string path, Texture2D albedo, Texture2D normal, Color baseColor,
            float smoothness = 0.1f, bool alphaClip = false, bool doubleSided = false, Vector2? tiling = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", baseColor);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

            if (alphaClip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.38f);
                mat.EnableKeyword("_ALPHATEST_ON");
            }
            if (doubleSided)
            {
                mat.SetFloat("_Cull", 0f); // Both sides
            }
            if (tiling.HasValue)
            {
                mat.SetTextureScale("_BaseMap", tiling.Value);
                if (normal != null) mat.SetTextureScale("_BumpMap", tiling.Value);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SaveMeshAsset(Mesh mesh, string assetPath)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                // Update in-place to preserve GUID across scenes (01_MainMenu & 02_Level1)
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                return;
            }
            AssetDatabase.CreateAsset(mesh, assetPath);
        }

        private static void CreateEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private static Canvas CreateScreenCanvas(string name)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private static Sprite LoadOrImportUiSprite(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                bool changed = false;
                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; changed = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            Debug.Log($"[DustlandProjectBuilder] LoadOrImportUiSprite '{assetPath}' -> {(sp != null ? sp.name : "NULL!")}");
            return sp;
        }

        private static void ForceSingleLineButtonLabel(GameObject btnGo, float minSize, float maxSize)
        {
            if (btnGo == null) return;
            TMP_Text label = btnGo.GetComponentInChildren<TMP_Text>();
            if (label == null) return;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = minSize;
            label.fontSizeMax = maxSize;
        }

        private static GameObject CreateWesternButton(
            Transform parent, string name, string locKey, string defaultText,
            TMP_FontAsset font, Sprite normalSprite, Sprite hoverSprite, Vector2 size, float fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = normalSprite;
            img.type = Image.Type.Sliced;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;

            TMP_Text txt = CreateText(go.transform, "Label", defaultText, font, fontSize, new Color(0.99f, 0.94f, 0.84f, 1f), TextAlignmentOptions.Center);
            txt.characterSpacing = 3.0f;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = Mathf.Max(18f, fontSize - 8f);
            txt.fontSizeMax = fontSize;
            txt.margin = new Vector4(24f, 8f, 24f, 8f);
            StretchFull(txt.rectTransform);
            AttachLocalizedKey(txt.gameObject, locKey, uppercase: true);

            var anim = go.AddComponent<WesternButtonAnimator>();
            SerializedObject so = new SerializedObject(anim);
            so.FindProperty("targetBackground").objectReferenceValue = img;
            so.FindProperty("normalSprite").objectReferenceValue = normalSprite;
            so.FindProperty("hoverSprite").objectReferenceValue = hoverSprite;
            so.FindProperty("labelText").objectReferenceValue = txt;
            so.ApplyModifiedPropertiesWithoutUndo();

            return go;
        }

        private static TMP_InputField CreateWesternInputField(Transform parent, TMP_FontAsset font, Sprite bgSprite, Vector2 size)
        {
            var go = new GameObject("LevelCodeInput");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = bgSprite;
            img.type = Image.Type.Sliced;

            var input = go.AddComponent<TMP_InputField>();
            input.characterLimit = 16;

            var textArea = new GameObject("TextArea");
            textArea.transform.SetParent(go.transform, false);
            var taRt = textArea.AddComponent<RectTransform>();
            StretchFull(taRt);
            taRt.offsetMin = new Vector2(18, 8);
            taRt.offsetMax = new Vector2(-18, -8);
            textArea.AddComponent<RectMask2D>();

            TMP_Text placeholder = CreateText(textArea.transform, "Placeholder", "CODE DU NIVEAU...", font, 22, new Color(0.70f, 0.60f, 0.48f, 0.55f), TextAlignmentOptions.Center);
            StretchFull(placeholder.rectTransform);
            AttachLocalizedKey(placeholder.gameObject, "resume_placeholder", true);

            TMP_Text textComp = CreateText(textArea.transform, "Text", "", font, 24, new Color(0.98f, 0.92f, 0.78f, 1f), TextAlignmentOptions.Center);
            StretchFull(textComp.rectTransform);

            input.textViewport = taRt;
            input.placeholder = placeholder;
            input.textComponent = textComp;
            return input;
        }

        private static GameObject CreateModalBackdrop(Transform parent, string name, Sprite panelSprite, Vector2 cardSize, out RectTransform cardRt, Vector2? cardOffset = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var bg = root.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.02f, 0.01f, 0.58f);
            StretchFull(bg.rectTransform);

            var cardGo = new GameObject("Card");
            cardGo.transform.SetParent(root.transform, false);
            var cardImg = cardGo.AddComponent<Image>();
            cardImg.sprite = panelSprite;
            cardImg.type = Image.Type.Sliced;

            cardRt = cardImg.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = cardSize;
            cardRt.anchoredPosition = cardOffset ?? Vector2.zero;

            return root;
        }

        private static TMP_Text CreateText(Transform parent, string name, string content, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.text = content;
            if (font != null) txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = align;
            txt.textWrappingMode = TextWrappingModes.Normal;
            return txt;
        }

        private static void AttachLocalizedKey(GameObject go, string key, bool uppercase)
        {
            var loc = go.AddComponent<LocalizedTMPText>();
            SerializedObject so = new SerializedObject(loc);
            so.FindProperty("entryKey").stringValue = key;
            so.FindProperty("uppercase").boolValue = uppercase;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void PositionTopLeft(RectTransform rt, float x, float y)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, y);
        }

        private static void AnchorTopCenter(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 1);
            rt.anchorMax = new Vector2(0.5f, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void AnchorBottomCenter(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0);
            rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
