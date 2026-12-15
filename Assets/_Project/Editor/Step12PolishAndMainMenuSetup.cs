using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public static class Step12PolishAndMainMenuSetup
{
    private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string GymScenePath = "Assets/_Project/Scenes/Gym_Combate.unity";

    private const string SettingsFolder = "Assets/_Project/Settings";
    private const string VolumeProfilePath = SettingsFolder + "/DungeonVolumeProfile.asset";
    private const string AudioFolder = "Assets/_Project/Audio";

    private const string PlayerRiggedPath = "Assets/_Project/Models/Player/Player_Hero_Rigged.fbx";
    private const string KatanaModelPath = "Assets/_Project/Models/Katana_Hero.fbx";
    private const string PlayerAnimatorPath = "Assets/_Project/Animations/Player/AC_Player.controller";

    private const string EnvModelFolder = "Assets/_Project/Models/Environment";
    private const string EnvMatFolder = "Assets/_Project/Materials/Environment";

    private static readonly Color ModalBackdrop = new Color(0.03f, 0.04f, 0.06f, 0.74f);
    private static readonly Color ModalCardBg = new Color(0.08f, 0.09f, 0.13f, 0.96f);
    private static readonly Color TrackBg = new Color(0.16f, 0.19f, 0.24f, 1f);
    private static readonly Color CrimsonAccent = new Color(0.79f, 0.14f, 0.18f, 1f);
    private static readonly Color GoldAccent = new Color(0.95f, 0.76f, 0.20f, 1f);
    private static readonly Color CyanAccent = new Color(0.18f, 0.80f, 0.96f, 1f);
    private static readonly Color TextPrimary = new Color(0.96f, 0.96f, 0.95f, 1f);
    private static readonly Color TextMuted = new Color(0.72f, 0.76f, 0.82f, 1f);

    [MenuItem("Tools/KatanaDungeon/Configurar v0.2 Bloque 1 (Post-Process, Musica y Menu Principal)")]
    public static void SetupV02Block1()
    {
        EnsureFolder("Assets/_Project", "Settings");
        AssetDatabase.Refresh();

        // 1. Crear o actualizar VolumeProfile URP cinematografico de mazmorra
        VolumeProfile dungeonProfile = CreateOrUpdateDungeonVolumeProfile();
        Font uiFont = LoadBuiltinFont();

        // 2. Actualizar Arena_Mazmorra.unity con Post-Process dinamico, Musica/Ambiente, ScreenFader y Sliders en Pausa
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) == null)
        {
            Debug.LogError($"[v0.2 Bloque 1] No se encontro {ArenaScenePath}. Ejecuta primero el Paso 10.");
            return;
        }

        EditorSceneManager.SaveOpenScenes();
        UpgradeArenaScene(dungeonProfile, uiFont);

        // 3. Crear escena MainMenu.unity con diorama 3D animado de la mazmorra
        BuildMainMenuScene(dungeonProfile, uiFont);

        // 4. Registrar MainMenu como Escena 0 y Arena_Mazmorra como Escena 1 en Build Settings
        ConfigureBuildSettings();

        AssetDatabase.SaveAssets();

        Debug.Log(
            "[v0.2 Bloque 1] ¡Post-Processing URP, Musica/Ambiente, Opciones (Volumen + Sensibilidad) y Menu Principal 3D listos! " +
            "Escena MainMenu.unity abierta: pulsa Play para probar el flujo completo Menu -> Mazmorra -> Pausa/Opciones -> Victoria/Derrota."
        );
    }

    private static VolumeProfile CreateOrUpdateDungeonVolumeProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }

        // Bloom sutil para chispas doradas, estela, indicadores y fuego de braseros
        if (!profile.TryGet(out Bloom bloom))
            bloom = profile.Add<Bloom>(true);
        bloom.active = true;
        bloom.threshold.Override(0.88f);
        bloom.intensity.Override(0.52f);
        bloom.scatter.Override(0.66f);

        // Vignette atmosferica oscura (DungeonPostProcessController la pulsa en rojo al bajar vida)
        if (!profile.TryGet(out Vignette vignette))
            vignette = profile.Add<Vignette>(true);
        vignette.active = true;
        vignette.color.Override(new Color(0.03f, 0.04f, 0.07f, 1f));
        vignette.intensity.Override(0.28f);
        vignette.smoothness.Override(0.44f);

        // Tonemapping ACES cinematografico
        if (!profile.TryGet(out Tonemapping tonemapping))
            tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.active = true;
        tonemapping.mode.Override(TonemappingMode.ACES);

        // Color Grading cinematografico sutil
        if (!profile.TryGet(out ColorAdjustments colorAdj))
            colorAdj = profile.Add<ColorAdjustments>(true);
        colorAdj.active = true;
        colorAdj.postExposure.Override(0.14f);
        colorAdj.contrast.Override(12f);
        colorAdj.saturation.Override(6f);

        // Chromatic Aberration en 0 base (dispara un pulso breve en Parry perfecto)
        if (!profile.TryGet(out ChromaticAberration chrom))
            chrom = profile.Add<ChromaticAberration>(true);
        chrom.active = true;
        chrom.intensity.Override(0f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    private static void UpgradeArenaScene(VolumeProfile dungeonProfile, Font uiFont)
    {
        var arenaScene = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);

        // A) Asegurar Post-Processing activo en Main Camera
        if (Camera.main != null)
        {
            UniversalAdditionalCameraData camData = Camera.main.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                EditorUtility.SetDirty(camData);
            }
        }

        // B) Configurar Global Volume + DungeonPostProcessController
        Volume vol = Object.FindAnyObjectByType<Volume>();
        GameObject volGo;
        if (vol == null)
        {
            volGo = new GameObject("Global Volume");
            vol = volGo.AddComponent<Volume>();
        }
        else
        {
            volGo = vol.gameObject;
        }
        vol.isGlobal = true;
        vol.sharedProfile = dungeonProfile;
        EditorUtility.SetDirty(vol);

        DungeonPostProcessController ppCtrl = volGo.GetComponent<DungeonPostProcessController>()
                                              ?? volGo.AddComponent<DungeonPostProcessController>();
        SerializedObject ppSO = new SerializedObject(ppCtrl);
        ppSO.FindProperty("globalVolume").objectReferenceValue = vol;
        ppSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(ppCtrl);

        // C) Configurar Musica Oscura + Ambiente de Braseros (DungeonAmbientAudio)
        DungeonAmbientAudio amb = Object.FindAnyObjectByType<DungeonAmbientAudio>();
        if (amb == null)
        {
            GameObject ambGo = new GameObject("DungeonAmbientAudio");
            amb = ambGo.AddComponent<DungeonAmbientAudio>();
        }
        WireAmbientAudioClips(amb);

        // D) Mejorar UI_Canvas en Arena_Mazmorra: ScreenFader + Sliders en Pausa + boton Menu Principal
        GameObject canvasGo = GameObject.Find("UI_Canvas");
        if (canvasGo != null)
        {
            GameMenusController menusCtrl = canvasGo.GetComponent<GameMenusController>();
            UpgradeArenaMenusUI(canvasGo.transform, menusCtrl, uiFont);
        }

        EditorSceneManager.MarkSceneDirty(arenaScene);
        EditorSceneManager.SaveScene(arenaScene);
    }

    private static void UpgradeArenaMenusUI(Transform canvasTransform, GameMenusController menusCtrl, Font uiFont)
    {
        if (menusCtrl == null)
            return;

        // 1. Reconstruir PausePanel con sliders de Volumen, Musica y Sensibilidad + boton Menu Principal
        Transform oldPause = canvasTransform.Find("PausePanel");
        if (oldPause != null) Object.DestroyImmediate(oldPause.gameObject);

        GameObject pauseBackdrop = CreateFullStretch(canvasTransform, "PausePanel");
        pauseBackdrop.AddComponent<Image>().color = ModalBackdrop;

        RectTransform pauseCard = CreateBox(pauseBackdrop.transform, "Card", ModalCardBg,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(580f, 590f));
        CreateAccentStrip(pauseCard, CrimsonAccent, top: true, height: 5f);

        CreateLabel(pauseCard, "Title", "PAUSA", uiFont, 40, FontStyle.Bold, CrimsonAccent,
            TextAnchor.MiddleCenter, new Vector2(0f, -24f), new Vector2(520f, 48f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

        // Bloque de opciones rapidas en Pausa
        RectTransform optBox = CreateBox(pauseCard, "QuickOptionsBox", new Color(0.05f, 0.06f, 0.09f, 0.88f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -86f), new Vector2(500f, 198f));

        (Slider masterS, Text masterTxt) = CreateLabeledSlider(optBox, "MasterVolumeRow", "VOLUMEN GENERAL", uiFont, -16f, CrimsonAccent);
        (Slider musicS, Text musicTxt) = CreateLabeledSlider(optBox, "MusicVolumeRow", "MUSICA Y AMBIENTE", uiFont, -78f, GoldAccent);
        (Slider sensS, Text sensTxt) = CreateLabeledSlider(optBox, "SensitivityRow", "SENSIBILIDAD RATON", uiFont, -140f, CyanAccent);

        Button resumeBtn = CreateStyledButton(pauseCard, "ResumeButton", "REANUDAR", uiFont,
            new Vector2(0f, 224f), new Vector2(390f, 48f), CrimsonAccent);
        Button pauseRestartBtn = CreateStyledButton(pauseCard, "RestartButton", "REINICIAR ARENA", uiFont,
            new Vector2(0f, 162f), new Vector2(390f, 46f), new Color(0.20f, 0.23f, 0.29f, 1f));
        Button pauseMenuBtn = CreateStyledButton(pauseCard, "MainMenuButton", "MENU PRINCIPAL", uiFont,
            new Vector2(0f, 100f), new Vector2(390f, 46f), new Color(0.18f, 0.20f, 0.26f, 1f));
        Button pauseQuitBtn = CreateStyledButton(pauseCard, "QuitButton", "SALIR", uiFont,
            new Vector2(0f, 38f), new Vector2(390f, 46f), new Color(0.14f, 0.15f, 0.19f, 1f));

        pauseBackdrop.SetActive(false);

        // 2. Reconstruir VictoryPanel y DefeatPanel incluyendo boton MENU PRINCIPAL
        Transform oldVictory = canvasTransform.Find("VictoryPanel");
        if (oldVictory != null) Object.DestroyImmediate(oldVictory.gameObject);
        Transform oldDefeat = canvasTransform.Find("DefeatPanel");
        if (oldDefeat != null) Object.DestroyImmediate(oldDefeat.gameObject);

        (GameObject victoryPanel, Text vStats, Button vRestart, Button vMenu, Button vQuit) = CreateEndModal(
            canvasTransform, "VictoryPanel", "¡VICTORIA!", "Has derrotado a los guardianes de la mazmorra.",
            GoldAccent, uiFont, "JUGAR DE NUEVO  [R]");

        (GameObject defeatPanel, Text dStats, Button dRestart, Button dMenu, Button dQuit) = CreateEndModal(
            canvasTransform, "DefeatPanel", "DERROTA", "Has caido en combate. Domina el Parry y vuelve a intentarlo.",
            CrimsonAccent, uiFont, "REINTENTAR  [R]");

        victoryPanel.SetActive(false);
        defeatPanel.SetActive(false);

        // 3. Añadir ScreenFader al frente de todo el Canvas
        ScreenFader fader = EnsureScreenFader(canvasTransform);

        // 4. Cablear GameMenusController y GameStateManager
        SerializedObject menuSO = new SerializedObject(menusCtrl);
        menuSO.FindProperty("pausePanel").objectReferenceValue = pauseBackdrop;
        menuSO.FindProperty("victoryPanel").objectReferenceValue = victoryPanel;
        menuSO.FindProperty("defeatPanel").objectReferenceValue = defeatPanel;

        menuSO.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
        menuSO.FindProperty("pauseRestartButton").objectReferenceValue = pauseRestartBtn;
        menuSO.FindProperty("pauseMainMenuButton").objectReferenceValue = pauseMenuBtn;
        menuSO.FindProperty("pauseQuitButton").objectReferenceValue = pauseQuitBtn;

        menuSO.FindProperty("masterVolumeSlider").objectReferenceValue = masterS;
        menuSO.FindProperty("masterVolumeValueText").objectReferenceValue = masterTxt;
        menuSO.FindProperty("musicVolumeSlider").objectReferenceValue = musicS;
        menuSO.FindProperty("musicVolumeValueText").objectReferenceValue = musicTxt;
        menuSO.FindProperty("sensitivitySlider").objectReferenceValue = sensS;
        menuSO.FindProperty("sensitivityValueText").objectReferenceValue = sensTxt;

        menuSO.FindProperty("victoryStatsText").objectReferenceValue = vStats;
        menuSO.FindProperty("victoryRestartButton").objectReferenceValue = vRestart;
        menuSO.FindProperty("victoryMainMenuButton").objectReferenceValue = vMenu;
        menuSO.FindProperty("victoryQuitButton").objectReferenceValue = vQuit;

        menuSO.FindProperty("defeatStatsText").objectReferenceValue = dStats;
        menuSO.FindProperty("defeatRestartButton").objectReferenceValue = dRestart;
        menuSO.FindProperty("defeatMainMenuButton").objectReferenceValue = dMenu;
        menuSO.FindProperty("defeatQuitButton").objectReferenceValue = dQuit;
        menuSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(menusCtrl);

        GameStateManager stateMgr = Object.FindAnyObjectByType<GameStateManager>();
        if (stateMgr != null)
        {
            SerializedObject stSO = new SerializedObject(stateMgr);
            stSO.FindProperty("screenFader").objectReferenceValue = fader;
            stSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(stateMgr);
        }
    }

    private static void BuildMainMenuScene(VolumeProfile dungeonProfile, Font uiFont)
    {
        var menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // --- A) CAMARA CINEMATOGRAFICA + AUDIO LISTENER + URP POST-PROCESS ---
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.06f, 0.08f, 0.13f);
        cam.fieldOfView = 48f;
        cam.nearClipPlane = 0.1f;

        UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<MainMenuCameraOrbit>();

        // --- B) ILUMINACION ATMOSFERICA + NIEBLA + GLOBAL VOLUME ---
        GameObject dirGo = new GameObject("Directional Light");
        Light dirLight = dirGo.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.color = new Color(0.58f, 0.72f, 0.96f);
        dirLight.intensity = 1.0f;
        dirLight.shadows = LightShadows.Soft;
        dirGo.transform.rotation = Quaternion.Euler(46f, -35f, 0f);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.20f, 0.26f, 0.38f);
        RenderSettings.ambientEquatorColor = new Color(0.13f, 0.16f, 0.24f);
        RenderSettings.ambientGroundColor = new Color(0.07f, 0.09f, 0.13f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.07f, 0.09f, 0.14f);
        RenderSettings.fogDensity = 0.024f;

        GameObject volGo = new GameObject("Global Volume");
        Volume vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = dungeonProfile;

        // --- C) MUSICA Y AMBIENTE DE MAZMORRA EN EL MENU ---
        GameObject ambGo = new GameObject("DungeonAmbientAudio");
        DungeonAmbientAudio amb = ambGo.AddComponent<DungeonAmbientAudio>();
        WireAmbientAudioClips(amb);

        // --- D) DIORAMA 3D DE MAZMORRA CON EL HEROE + KATANA ---
        BuildMenuDiorama();

        // --- E) EVENTSYSTEM (NEW INPUT SYSTEM) ---
        GameObject esGo = new GameObject("EventSystem", typeof(EventSystem));
        InputSystemUIInputModule uiModule = esGo.AddComponent<InputSystemUIInputModule>();
        uiModule.AssignDefaultActions();

        // --- F) CANVAS DE MENU PRINCIPAL (ESTILO SAMURAI MINIMALISTA) ---
        GameObject canvasGo = new GameObject("MainMenu_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // Degradado lateral oscuro suave a la izquierda para maxima legibilidad del titulo sobre el 3D
        CreateBox(canvasGo.transform, "LeftBackdrop", new Color(0.04f, 0.05f, 0.08f, 0.72f),
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(620f, 0f));

        // Titulo principal
        RectTransform titleBlock = CreateBox(canvasGo.transform, "TitleBlock", new Color(0f, 0f, 0f, 0f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(88f, -135f), new Vector2(520f, 175f));

        CreateLabel(titleBlock, "MainTitle", "KATANA\nDUNGEON", uiFont, 70, FontStyle.Bold, TextPrimary,
            TextAnchor.UpperLeft, Vector2.zero, new Vector2(520f, 155f),
            new Vector2(0f, 1f), new Vector2(0f, 1f));

        CreateBox(titleBlock, "TitleAccentLine", CrimsonAccent,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(2f, 4f), new Vector2(260f, 5f));

        CreateLabel(canvasGo.transform as RectTransform, "SubtitleTag", "VERTICAL SLICE  v0.2  —  COMBATE & PARRY", uiFont, 16, FontStyle.Bold, GoldAccent,
            TextAnchor.MiddleLeft, new Vector2(90f, -328f), new Vector2(480f, 28f),
            new Vector2(0f, 1f), new Vector2(0f, 1f));

        // Botones del Menu Principal (Izquierda)
        RectTransform btnColumn = CreateBox(canvasGo.transform, "ButtonsColumn", new Color(0f, 0f, 0f, 0f),
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(90f, 210f), new Vector2(360f, 260f));

        Button playBtn = CreateStyledButton(btnColumn, "PlayButton", "JUGAR", uiFont,
            new Vector2(0f, 176f), new Vector2(340f, 62f), CrimsonAccent);
        Button optionsBtn = CreateStyledButton(btnColumn, "OptionsButton", "OPCIONES", uiFont,
            new Vector2(0f, 96f), new Vector2(340f, 56f), new Color(0.18f, 0.21f, 0.27f, 0.95f));
        Button quitBtn = CreateStyledButton(btnColumn, "QuitButton", "SALIR", uiFont,
            new Vector2(0f, 20f), new Vector2(340f, 54f), new Color(0.12f, 0.14f, 0.18f, 0.95f));

        // Pie de controles rapido
        CreateLabel(canvasGo.transform as RectTransform, "FooterHint",
            "WASD Mover  |  Clic Izq. Combo / Contraataque  |  Clic Der. Parry  |  Shift/Espacio Dash",
            uiFont, 14, FontStyle.Normal, TextMuted,
            TextAnchor.MiddleLeft, new Vector2(90f, 46f), new Vector2(760f, 28f),
            new Vector2(0f, 0f), new Vector2(0f, 0f));

        // Panel de Opciones (Derecha, oculto hasta pulsar OPCIONES)
        RectTransform optionsPanel = CreateBox(canvasGo.transform, "OptionsPanel", ModalCardBg,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-95f, 0f), new Vector2(520f, 390f));
        CreateAccentStrip(optionsPanel, GoldAccent, top: true, height: 4f);

        CreateLabel(optionsPanel, "OptionsTitle", "OPCIONES", uiFont, 30, FontStyle.Bold, GoldAccent,
            TextAnchor.MiddleLeft, new Vector2(28f, -24f), new Vector2(360f, 40f),
            new Vector2(0f, 1f), new Vector2(0f, 1f));

        (Slider mMasterS, Text mMasterTxt) = CreateLabeledSlider(optionsPanel, "MasterRow", "VOLUMEN GENERAL", uiFont, -90f, CrimsonAccent);
        (Slider mMusicS, Text mMusicTxt) = CreateLabeledSlider(optionsPanel, "MusicRow", "MUSICA Y AMBIENTE", uiFont, -162f, GoldAccent);
        (Slider mSensS, Text mSensTxt) = CreateLabeledSlider(optionsPanel, "SensRow", "SENSIBILIDAD RATON", uiFont, -234f, CyanAccent);

        Button closeOptBtn = CreateStyledButton(optionsPanel, "CloseOptionsButton", "CERRAR", uiFont,
            new Vector2(0f, 28f), new Vector2(240f, 46f), new Color(0.20f, 0.23f, 0.29f, 1f));
        optionsPanel.gameObject.SetActive(false);

        ScreenFader fader = EnsureScreenFader(canvasGo.transform);

        // Cablear MainMenuController
        MainMenuController ctrl = canvasGo.AddComponent<MainMenuController>();
        SerializedObject so = new SerializedObject(ctrl);
        so.FindProperty("gameplaySceneName").stringValue = "Arena_Mazmorra";
        so.FindProperty("screenFader").objectReferenceValue = fader;
        so.FindProperty("playButton").objectReferenceValue = playBtn;
        so.FindProperty("optionsButton").objectReferenceValue = optionsBtn;
        so.FindProperty("quitButton").objectReferenceValue = quitBtn;
        so.FindProperty("optionsPanel").objectReferenceValue = optionsPanel.gameObject;
        so.FindProperty("closeOptionsButton").objectReferenceValue = closeOptBtn;
        so.FindProperty("masterVolumeSlider").objectReferenceValue = mMasterS;
        so.FindProperty("masterVolumeValueText").objectReferenceValue = mMasterTxt;
        so.FindProperty("musicVolumeSlider").objectReferenceValue = mMusicS;
        so.FindProperty("musicVolumeValueText").objectReferenceValue = mMusicTxt;
        so.FindProperty("sensitivitySlider").objectReferenceValue = mSensS;
        so.FindProperty("sensitivityValueText").objectReferenceValue = mSensTxt;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(ctrl);

        EditorSceneManager.SaveScene(menuScene, MainMenuScenePath);
    }

    private static void BuildMenuDiorama()
    {
        GameObject diorama = new GameObject("Diorama_Menu");

        Material floorDark = AssetDatabase.LoadAssetAtPath<Material>(EnvMatFolder + "/Mat_Env_FloorDark.mat");
        Material floorTrim = AssetDatabase.LoadAssetAtPath<Material>(EnvMatFolder + "/Mat_Env_FloorTrim.mat");
        Material centerRing = AssetDatabase.LoadAssetAtPath<Material>(EnvMatFolder + "/Mat_Env_CenterRing.mat");
        Material fireMat = AssetDatabase.LoadAssetAtPath<Material>(EnvMatFolder + "/Mat_VFX_BrazierFire.mat");

        // Suelo y alfombra ceremonial
        CreatePrimitiveBlock(diorama.transform, "Suelo", new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 24f), floorDark);
        CreatePrimitiveBlock(diorama.transform, "Alfombra", new Vector3(0f, 0.01f, 0f), new Vector3(3.8f, 0.02f, 16f), floorTrim);
        CreatePrimitiveBlock(diorama.transform, "Emblema", new Vector3(0.4f, 0.02f, 0f), new Vector3(4.2f, 0.02f, 4.2f), centerRing);

        // Portal monumental + murallas + pilares + 2 braseros ardientes (mirando a +Z hacia la camara)
        SpawnPrefab(EnvModelFolder + "/Env_DungeonArchGate.fbx", diorama.transform, "Portal_Fondo", new Vector3(-0.8f, 0f, -4.6f), 0f);
        SpawnPrefab(EnvModelFolder + "/Env_DungeonWallSegment.fbx", diorama.transform, "Muro_Izq", new Vector3(-6.8f, 0f, -4.8f), 0f);
        SpawnPrefab(EnvModelFolder + "/Env_DungeonWallSegment.fbx", diorama.transform, "Muro_Der", new Vector3(5.2f, 0f, -4.8f), 0f);
        SpawnPrefab(EnvModelFolder + "/Env_DungeonPillar.fbx", diorama.transform, "Pilar_Izq", new Vector3(-4.6f, 0f, -1.4f), 20f);
        SpawnPrefab(EnvModelFolder + "/Env_DungeonPillar.fbx", diorama.transform, "Pilar_Der", new Vector3(3.2f, 0f, -1.4f), -20f);

        GameObject b1 = SpawnPrefab(EnvModelFolder + "/Env_DungeonBrazier.fbx", diorama.transform, "Brasero_1", new Vector3(-3.0f, 0f, -2.4f), 0f);
        GameObject b2 = SpawnPrefab(EnvModelFolder + "/Env_DungeonBrazier.fbx", diorama.transform, "Brasero_2", new Vector3(1.5f, 0f, -2.4f), 45f);
        if (b1 != null) AddMenuBrazierLightAndFire(b1.transform, fireMat);
        if (b2 != null) AddMenuBrazierLightAndFire(b2.transform, fireMat);

        // Heroe + Katana en postura Idle en el lado derecho del encuadre (-X al mirar hacia -Z)
        GameObject heroGo = SpawnPrefab(PlayerRiggedPath, diorama.transform, "Menu_Hero", new Vector3(-0.95f, 0f, 0.15f), 22f);
        if (heroGo != null)
        {
            Animator anim = heroGo.GetComponent<Animator>() ?? heroGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerAnimatorPath);
            anim.applyRootMotion = false;

            Transform rightHand = FindDeepChild(heroGo.transform, "mixamorig:RightHand") ?? FindDeepChild(heroGo.transform, "RightHand");
            if (rightHand != null)
            {
                GameObject holder = new GameObject("KatanaHolder");
                holder.transform.SetParent(rightHand, false);
                holder.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                holder.transform.localRotation = Quaternion.identity;

                GameObject katana = SpawnPrefab(KatanaModelPath, holder.transform, "Katana_Hero", Vector3.zero, 0f);
                if (katana != null)
                {
                    MeshFilter mf = katana.GetComponentInChildren<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        Bounds b = mf.sharedMesh.bounds;
                        Vector3 axis = Vector3.up;
                        if (b.size.z >= b.size.y && b.size.z >= b.size.x) axis = b.center.z >= 0f ? Vector3.forward : Vector3.back;
                        else if (b.size.x >= b.size.y && b.size.x >= b.size.z) axis = b.center.x >= 0f ? Vector3.right : Vector3.left;
                        else axis = b.center.y >= 0f ? Vector3.up : Vector3.down;
                        katana.transform.localRotation = Quaternion.FromToRotation(axis, Vector3.up);
                    }
                }
            }
        }
    }

    private static void AddMenuBrazierLightAndFire(Transform parent, Material fireMat)
    {
        GameObject lGo = new GameObject("BrazierLight");
        lGo.transform.SetParent(parent, false);
        lGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        Light pt = lGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1.0f, 0.56f, 0.18f);
        pt.intensity = 10.5f;
        pt.range = 14f;
        pt.shadows = LightShadows.None;
        lGo.AddComponent<TorchLightFlicker>();

        GameObject fGo = new GameObject("BrazierFlameVFX");
        fGo.transform.SetParent(parent, false);
        fGo.transform.localPosition = new Vector3(0f, 1.24f, 0f);
        ParticleSystem ps = fGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.85f, 0.25f, 0.95f),
            new Color(1.0f, 0.36f, 0.06f, 0.95f)
        );
        main.gravityModifier = -0.25f;
        var em = ps.emission;
        em.rateOverTime = 16f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.22f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var rend = fGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null && fireMat != null)
            rend.sharedMaterial = fireMat;
    }

    private static void WireAmbientAudioClips(DungeonAmbientAudio amb)
    {
        AudioClip bgm = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/bgm_dungeon_combat.wav");
        AudioClip fire = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/amb_brazier_fire.wav");
        SerializedObject so = new SerializedObject(amb);
        so.FindProperty("bgmClip").objectReferenceValue = bgm;
        so.FindProperty("brazierAmbienceClip").objectReferenceValue = fire;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(amb);
    }

    private static void ConfigureBuildSettings()
    {
        var list = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MainMenuScenePath, true),
            new EditorBuildSettingsScene(ArenaScenePath, true)
        };
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GymScenePath) != null)
            list.Add(new EditorBuildSettingsScene(GymScenePath, true));

        EditorBuildSettings.scenes = list.ToArray();
    }

    private static ScreenFader EnsureScreenFader(Transform canvasTransform)
    {
        Transform existing = canvasTransform.Find("ScreenFadeOverlay");
        GameObject fadeGo;
        if (existing == null)
        {
            fadeGo = CreateFullStretch(canvasTransform, "ScreenFadeOverlay");
            Image img = fadeGo.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = false;
        }
        else
        {
            fadeGo = existing.gameObject;
        }

        fadeGo.transform.SetAsLastSibling();
        ScreenFader fader = fadeGo.GetComponent<ScreenFader>() ?? fadeGo.AddComponent<ScreenFader>();
        SerializedObject so = new SerializedObject(fader);
        so.FindProperty("fadeImage").objectReferenceValue = fadeGo.GetComponent<Image>();
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(fader);
        return fader;
    }

    private static (GameObject panel, Text stats, Button restart, Button mainMenu, Button quit) CreateEndModal(
        Transform canvasTransform, string name, string title, string subtitle,
        Color accent, Font font, string restartLabel)
    {
        GameObject backdrop = CreateFullStretch(canvasTransform, name);
        backdrop.AddComponent<Image>().color = ModalBackdrop;

        RectTransform card = CreateBox(backdrop.transform, "Card", ModalCardBg,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(560f, 500f));
        CreateAccentStrip(card, accent, top: true, height: 5f);

        CreateLabel(card, "Title", title, font, 44, FontStyle.Bold, accent,
            TextAnchor.MiddleCenter, new Vector2(0f, -30f), new Vector2(500f, 54f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

        CreateLabel(card, "Subtitle", subtitle, font, 17, FontStyle.Normal, TextMuted,
            TextAnchor.MiddleCenter, new Vector2(0f, -90f), new Vector2(490f, 44f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

        RectTransform statsBox = CreateBox(card, "StatsBox", new Color(0.05f, 0.06f, 0.09f, 0.86f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -146f), new Vector2(460f, 102f));

        Text statsText = CreateLabel(statsBox, "StatsText",
            "TIEMPO DE COMBATE: 00:00\nPARRIES PERFECTOS: 0\nCONTRAATAQUES: 0",
            font, 17, FontStyle.Bold, TextPrimary,
            TextAnchor.MiddleCenter, Vector2.zero, new Vector2(440f, 92f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        Button restartBtn = CreateStyledButton(card, "RestartButton", restartLabel, font,
            new Vector2(0f, 166f), new Vector2(360f, 52f), accent);
        Button menuBtn = CreateStyledButton(card, "MainMenuButton", "MENU PRINCIPAL", font,
            new Vector2(0f, 100f), new Vector2(360f, 48f), new Color(0.20f, 0.23f, 0.29f, 1f));
        Button quitBtn = CreateStyledButton(card, "QuitButton", "SALIR", font,
            new Vector2(0f, 36f), new Vector2(360f, 48f), new Color(0.14f, 0.15f, 0.19f, 1f));

        return (backdrop, statsText, restartBtn, menuBtn, quitBtn);
    }

    private static (Slider slider, Text valueText) CreateLabeledSlider(
        RectTransform parent, string name, string label, Font font, float topY, Color fillColor)
    {
        RectTransform row = CreateBox(parent, name, new Color(0f, 0f, 0f, 0f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, topY), new Vector2(452f, 54f));

        CreateLabel(row, "Label", label, font, 14, FontStyle.Bold, TextMuted,
            TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(320f, 22f),
            new Vector2(0f, 1f), new Vector2(0f, 1f));

        Text valText = CreateLabel(row, "Value", "100%", font, 15, FontStyle.Bold, TextPrimary,
            TextAnchor.MiddleRight, new Vector2(0f, 0f), new Vector2(100f, 22f),
            new Vector2(1f, 1f), new Vector2(1f, 1f));

        GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(row, false);
        RectTransform sRt = sliderGo.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 0f);
        sRt.anchorMax = new Vector2(1f, 0f);
        sRt.pivot = new Vector2(0.5f, 0f);
        sRt.anchoredPosition = new Vector2(0f, 4f);
        sRt.sizeDelta = new Vector2(0f, 22f);

        // Background track
        GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(sliderGo.transform, false);
        RectTransform bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.30f);
        bgRt.anchorMax = new Vector2(1f, 0.70f);
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = TrackBg;

        // Fill Area + Fill
        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderGo.transform, false);
        RectTransform faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.30f);
        faRt.anchorMax = new Vector2(1f, 0.70f);
        faRt.offsetMin = new Vector2(4f, 0f);
        faRt.offsetMax = new Vector2(-4f, 0f);

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillArea.transform, false);
        RectTransform fRt = fill.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero;
        fRt.anchorMax = Vector2.one;
        fRt.offsetMin = Vector2.zero;
        fRt.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().color = fillColor;

        // Handle Slide Area + Handle
        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderGo.transform, false);
        RectTransform haRt = handleArea.GetComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero;
        haRt.anchorMax = Vector2.one;
        haRt.offsetMin = new Vector2(10f, 0f);
        haRt.offsetMax = new Vector2(-10f, 0f);

        GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(handleArea.transform, false);
        RectTransform hRt = handle.GetComponent<RectTransform>();
        hRt.sizeDelta = new Vector2(18f, 22f);
        Image hImg = handle.GetComponent<Image>();
        hImg.color = TextPrimary;

        Slider slider = sliderGo.GetComponent<Slider>();
        slider.fillRect = fRt;
        slider.handleRect = hRt;
        slider.targetGraphic = hImg;
        slider.direction = Slider.Direction.LeftToRight;

        return (slider, valText);
    }

    private static GameObject CreateFullStretch(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return go;
    }

    private static RectTransform CreateBox(
        Transform parent, string name, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        go.GetComponent<Image>().color = color;
        return rt;
    }

    private static void CreateAccentStrip(RectTransform parent, Color color, bool top, float height)
    {
        GameObject go = new GameObject("AccentStrip", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = top ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        rt.anchorMax = top ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        rt.pivot = top ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, height);
        go.GetComponent<Image>().color = color;
    }

    private static Text CreateLabel(
        RectTransform parent, string name, string content, Font font, int fontSize,
        FontStyle style, Color color, TextAnchor alignment,
        Vector2 anchoredPos, Vector2 size, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = anchorMin;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Text txt = go.GetComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = alignment;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        Shadow sh = go.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
        sh.effectDistance = new Vector2(1.4f, -1.4f);
        return txt;
    }

    private static Button CreateStyledButton(
        RectTransform parent, string name, string label, Font font,
        Vector2 anchoredPos, Vector2 size, Color normalColor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.color = Color.white;

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = normalColor;
        cb.highlightedColor = Color.Lerp(normalColor, Color.white, 0.22f);
        cb.pressedColor = Color.Lerp(normalColor, Color.black, 0.22f);
        cb.selectedColor = cb.highlightedColor;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        CreateLabel(rt, "Label", label, font, 19, FontStyle.Bold, TextPrimary,
            TextAnchor.MiddleCenter, Vector2.zero, size, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        return btn;
    }

    private static GameObject SpawnPrefab(string assetPath, Transform parent, string name, Vector3 pos, float yRot)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
            return null;

        GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (go == null)
            return null;

        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static void CreatePrimitiveBlock(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == targetName) return child;
            Transform found = FindDeepChild(child, targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static Font LoadBuiltinFont()
    {
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
               ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
