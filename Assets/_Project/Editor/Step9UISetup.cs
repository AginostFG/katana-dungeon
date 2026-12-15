using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class Step9UISetup
{
    private static readonly Color PanelBg = new Color(0.06f, 0.07f, 0.10f, 0.82f);
    private static readonly Color ModalBackdrop = new Color(0.03f, 0.04f, 0.06f, 0.74f);
    private static readonly Color ModalCardBg = new Color(0.08f, 0.09f, 0.13f, 0.96f);
    private static readonly Color TrackBg = new Color(0.14f, 0.16f, 0.20f, 0.95f);
    private static readonly Color CrimsonAccent = new Color(0.79f, 0.14f, 0.18f, 1f);
    private static readonly Color GoldAccent = new Color(0.95f, 0.76f, 0.20f, 1f);
    private static readonly Color CyanAccent = new Color(0.18f, 0.80f, 0.96f, 1f);
    private static readonly Color GhostBarColor = new Color(0.95f, 0.82f, 0.56f, 0.92f);
    private static readonly Color TextPrimary = new Color(0.96f, 0.96f, 0.95f, 1f);
    private static readonly Color TextMuted = new Color(0.72f, 0.76f, 0.82f, 1f);

    [MenuItem("Tools/KatanaDungeon/Configurar Paso 9 (Interfaz y Estados)")]
    public static void ConfigureStep9UI()
    {
        Font uiFont = LoadBuiltinFont();

        // 1. EventSystem compatible con New Input System (InputSystemUIInputModule)
        SetupEventSystem();

        // 2. Desactivar resetOnZeroInGym en PlayerHealth para que 0 HP muestre la pantalla de Derrota real
        PlayerHealth playerHealth = Object.FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            SerializedObject phSO = new SerializedObject(playerHealth);
            SerializedProperty resetProp = phSO.FindProperty("resetOnZeroInGym");
            if (resetProp != null)
            {
                resetProp.boolValue = false;
                phSO.ApplyModifiedProperties();
                EditorUtility.SetDirty(playerHealth);
            }
        }

        // 3. Crear o actualizar GameStateManager y registrar la escena en Build Settings para que Reiniciar funcione siempre
        SetupGameStateManager();
        EnsureActiveSceneInBuildSettings();

        // 4. Reconstruir UI_Canvas de forma limpia e idempotente
        GameObject oldCanvas = GameObject.Find("UI_Canvas");
        if (oldCanvas != null)
            Undo.DestroyObjectImmediate(oldCanvas);

        GameObject canvasGo = new GameObject("UI_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create UI_Canvas");

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        CombatHUDController hudCtrl = canvasGo.AddComponent<CombatHUDController>();
        GameMenusController menusCtrl = canvasGo.AddComponent<GameMenusController>();

        // --- HUD ROOT ---
        GameObject hudRoot = CreateFullStretchPanel(canvasGo.transform, "HUD_Root");

        // A) Panel Jugador (Arriba-Izquierda)
        RectTransform playerPanel = CreateBox(hudRoot.transform, "PlayerStatusPanel", PanelBg,
            anchorMin: new Vector2(0f, 1f), anchorMax: new Vector2(0f, 1f), pivot: new Vector2(0f, 1f),
            anchoredPos: new Vector2(36f, -32f), size: new Vector2(440f, 128f));

        CreateAccentStrip(playerPanel, CrimsonAccent, top: true, height: 3f);

        CreateLabel(playerPanel, "PlayerTitle", "SALUD", uiFont, 15, FontStyle.Bold, TextMuted,
            TextAnchor.MiddleLeft, new Vector2(16f, -14f), new Vector2(180f, 22f), new Vector2(0f, 1f), new Vector2(0f, 1f));

        Text playerHpText = CreateLabel(playerPanel, "PlayerHPText", "100 / 100", uiFont, 15, FontStyle.Bold, TextPrimary,
            TextAnchor.MiddleRight, new Vector2(-16f, -14f), new Vector2(160f, 22f), new Vector2(1f, 1f), new Vector2(1f, 1f));

        (RectTransform pHpFill, RectTransform pHpGhost, _) = CreateBar(
            playerPanel, "PlayerHPBar", new Vector2(16f, -40f), new Vector2(408f, 22f), CrimsonAccent, withGhost: true);

        Text playerPostureLabel = CreateLabel(playerPanel, "PlayerPostureLabel", "PARRY LISTO [CLIC DER.]", uiFont, 14, FontStyle.Bold, CyanAccent,
            TextAnchor.MiddleLeft, new Vector2(16f, -72f), new Vector2(380f, 20f), new Vector2(0f, 1f), new Vector2(0f, 1f));

        (RectTransform pPostFill, _, Image pPostImg) = CreateBar(
            playerPanel, "PlayerPostureBar", new Vector2(16f, -96f), new Vector2(408f, 14f), CyanAccent, withGhost: false);

        // B) Panel Enemigo estilo Boss (Arriba-Centro)
        RectTransform enemyPanel = CreateBox(hudRoot.transform, "EnemyStatusPanel", PanelBg,
            anchorMin: new Vector2(0.5f, 1f), anchorMax: new Vector2(0.5f, 1f), pivot: new Vector2(0.5f, 1f),
            anchoredPos: new Vector2(0f, -32f), size: new Vector2(560f, 118f));

        CreateAccentStrip(enemyPanel, GoldAccent, top: true, height: 3f);

        Text enemyNameText = CreateLabel(enemyPanel, "EnemyName", "GUERRERO ESQUELETO", uiFont, 18, FontStyle.Bold, TextPrimary,
            TextAnchor.MiddleLeft, new Vector2(18f, -14f), new Vector2(360f, 26f), new Vector2(0f, 1f), new Vector2(0f, 1f));

        Text enemyHpText = CreateLabel(enemyPanel, "EnemyHPText", "100 / 100", uiFont, 15, FontStyle.Bold, TextMuted,
            TextAnchor.MiddleRight, new Vector2(-18f, -16f), new Vector2(160f, 22f), new Vector2(1f, 1f), new Vector2(1f, 1f));

        (RectTransform eHpFill, RectTransform eHpGhost, _) = CreateBar(
            enemyPanel, "EnemyHPBar", new Vector2(18f, -44f), new Vector2(524f, 20f), CrimsonAccent, withGhost: true);

        Text enemyPostureLabel = CreateLabel(enemyPanel, "EnemyPostureLabel", "GUARDIA ENEMIGA", uiFont, 13, FontStyle.Bold, TextMuted,
            TextAnchor.MiddleLeft, new Vector2(18f, -72f), new Vector2(460f, 18f), new Vector2(0f, 1f), new Vector2(0f, 1f));

        (RectTransform ePostFill, _, Image ePostImg) = CreateBar(
            enemyPanel, "EnemyPostureBar", new Vector2(18f, -94f), new Vector2(524f, 12f), GoldAccent, withGhost: false);

        // C) Contador de Enemigos (Arriba-Derecha)
        RectTransform countPanel = CreateBox(hudRoot.transform, "EnemiesRemainingPanel", PanelBg,
            anchorMin: new Vector2(1f, 1f), anchorMax: new Vector2(1f, 1f), pivot: new Vector2(1f, 1f),
            anchoredPos: new Vector2(-36f, -32f), size: new Vector2(220f, 44f));

        Text enemiesRemainingText = CreateLabel(countPanel, "EnemiesRemainingText", "ENEMIGOS: 1 / 1", uiFont, 16, FontStyle.Bold, TextPrimary,
            TextAnchor.MiddleCenter, Vector2.zero, new Vector2(204f, 36f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        // D) Aviso Contextual de Contraataque (Centro-Inferior)
        RectTransform counterPrompt = CreateBox(hudRoot.transform, "CounterPromptPanel", new Color(0.10f, 0.08f, 0.04f, 0.90f),
            anchorMin: new Vector2(0.5f, 0f), anchorMax: new Vector2(0.5f, 0f), pivot: new Vector2(0.5f, 0f),
            anchoredPos: new Vector2(0f, 118f), size: new Vector2(420f, 70f));

        CreateAccentStrip(counterPrompt, GoldAccent, top: true, height: 3f);

        CreateLabel(counterPrompt, "CounterPromptText", "[CLIC IZQ.]  ¡CONTRAATAQUE!", uiFont, 22, FontStyle.Bold, GoldAccent,
            TextAnchor.MiddleCenter, new Vector2(0f, -12f), new Vector2(400f, 32f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

        (RectTransform counterFill, _, _) = CreateBar(
            counterPrompt, "CounterTimerBar", new Vector2(20f, -48f), new Vector2(380f, 10f), GoldAccent, withGhost: false);

        counterPrompt.gameObject.SetActive(false);

        // E) Leyenda discreta de controles (Abajo-Derecha)
        RectTransform controlsHint = CreateBox(hudRoot.transform, "ControlsHintPanel", new Color(0.05f, 0.06f, 0.09f, 0.58f),
            anchorMin: new Vector2(1f, 0f), anchorMax: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f),
            anchoredPos: new Vector2(-28f, 22f), size: new Vector2(690f, 34f));

        CreateLabel(controlsHint, "ControlsText",
            "WASD Mover  |  Raton Camara  |  Clic Izq. Combo  |  Clic Der. Parry  |  Shift/Espacio Dash  |  Esc Pausa",
            uiFont, 13, FontStyle.Normal, TextMuted,
            TextAnchor.MiddleCenter, Vector2.zero, new Vector2(674f, 28f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        // --- PANEL DE PAUSA ---
        (GameObject pausePanel, Button resumeBtn, Button pauseRestartBtn, Button pauseQuitBtn, _) = CreateModalPanel(
            canvasGo.transform, "PausePanel", "PAUSA", "Combate en pausa. Pulsa Esc para continuar.",
            CrimsonAccent, uiFont, includeResume: true, primaryRestartLabel: "REINICIAR ARENA", includeStats: false);

        // --- PANEL DE VICTORIA ---
        (GameObject victoryPanel, _, Button victoryRestartBtn, Button victoryQuitBtn, Text victoryStatsText) = CreateModalPanel(
            canvasGo.transform, "VictoryPanel", "¡VICTORIA!", "Has derrotado a todos los enemigos de la arena.",
            GoldAccent, uiFont, includeResume: false, primaryRestartLabel: "JUGAR DE NUEVO  [R]", includeStats: true);

        // --- PANEL DE DERROTA ---
        (GameObject defeatPanel, _, Button defeatRestartBtn, Button defeatQuitBtn, Text defeatStatsText) = CreateModalPanel(
            canvasGo.transform, "DefeatPanel", "DERROTA", "Has caido en combate. Ajusta el timing del Parry e intentalo de nuevo.",
            CrimsonAccent, uiFont, includeResume: false, primaryRestartLabel: "REINTENTAR  [R]", includeStats: true);

        pausePanel.SetActive(false);
        victoryPanel.SetActive(false);
        defeatPanel.SetActive(false);

        // 5. Conectar referencias en CombatHUDController
        SerializedObject hudSO = new SerializedObject(hudCtrl);
        hudSO.FindProperty("playerHealthFill").objectReferenceValue = pHpFill;
        hudSO.FindProperty("playerHealthGhostFill").objectReferenceValue = pHpGhost;
        hudSO.FindProperty("playerHealthText").objectReferenceValue = playerHpText;
        hudSO.FindProperty("playerPostureFill").objectReferenceValue = pPostFill;
        hudSO.FindProperty("playerPostureImage").objectReferenceValue = pPostImg;
        hudSO.FindProperty("playerPostureLabel").objectReferenceValue = playerPostureLabel;

        hudSO.FindProperty("enemyPanelRoot").objectReferenceValue = enemyPanel.gameObject;
        hudSO.FindProperty("enemyNameText").objectReferenceValue = enemyNameText;
        hudSO.FindProperty("enemyHealthFill").objectReferenceValue = eHpFill;
        hudSO.FindProperty("enemyHealthGhostFill").objectReferenceValue = eHpGhost;
        hudSO.FindProperty("enemyHealthText").objectReferenceValue = enemyHpText;
        hudSO.FindProperty("enemyPostureFill").objectReferenceValue = ePostFill;
        hudSO.FindProperty("enemyPostureImage").objectReferenceValue = ePostImg;
        hudSO.FindProperty("enemyPostureLabel").objectReferenceValue = enemyPostureLabel;
        hudSO.FindProperty("enemiesRemainingText").objectReferenceValue = enemiesRemainingText;

        hudSO.FindProperty("counterPromptRoot").objectReferenceValue = counterPrompt.gameObject;
        hudSO.FindProperty("counterPromptFill").objectReferenceValue = counterFill;
        hudSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(hudCtrl);

        // 6. Conectar referencias en GameMenusController
        SerializedObject menuSO = new SerializedObject(menusCtrl);
        menuSO.FindProperty("hudRoot").objectReferenceValue = hudRoot;
        menuSO.FindProperty("pausePanel").objectReferenceValue = pausePanel;
        menuSO.FindProperty("victoryPanel").objectReferenceValue = victoryPanel;
        menuSO.FindProperty("defeatPanel").objectReferenceValue = defeatPanel;

        menuSO.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
        menuSO.FindProperty("pauseRestartButton").objectReferenceValue = pauseRestartBtn;
        menuSO.FindProperty("pauseQuitButton").objectReferenceValue = pauseQuitBtn;

        menuSO.FindProperty("victoryStatsText").objectReferenceValue = victoryStatsText;
        menuSO.FindProperty("victoryRestartButton").objectReferenceValue = victoryRestartBtn;
        menuSO.FindProperty("victoryQuitButton").objectReferenceValue = victoryQuitBtn;

        menuSO.FindProperty("defeatStatsText").objectReferenceValue = defeatStatsText;
        menuSO.FindProperty("defeatRestartButton").objectReferenceValue = defeatRestartBtn;
        menuSO.FindProperty("defeatQuitButton").objectReferenceValue = defeatQuitBtn;
        menuSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(menusCtrl);

        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        EditorSceneManager.SaveOpenScenes();

        Debug.Log(
            "[Step9Setup] ¡Paso 9 (Interfaz Minima + Pausa + Victoria/Derrota + Reinicio) configurado! " +
            "Pulsa Play para probar HUD de vida/postura, Esc/P para Pausa, y las pantallas de Victoria y Derrota."
        );
    }

    private static void SetupEventSystem()
    {
        EventSystem es = Object.FindAnyObjectByType<EventSystem>();
        GameObject esGo;
        if (es == null)
        {
            esGo = new GameObject("EventSystem", typeof(EventSystem));
            Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
        }
        else
        {
            esGo = es.gameObject;
        }

        // Eliminar StandaloneInputModule legado si existe (incompatibilidad con New Input System)
        StandaloneInputModule legacy = esGo.GetComponent<StandaloneInputModule>();
        if (legacy != null)
            Undo.DestroyObjectImmediate(legacy);

        InputSystemUIInputModule uiModule = esGo.GetComponent<InputSystemUIInputModule>();
        if (uiModule == null)
            uiModule = Undo.AddComponent<InputSystemUIInputModule>(esGo);

        uiModule.AssignDefaultActions();
        EditorUtility.SetDirty(uiModule);
    }

    private static void SetupGameStateManager()
    {
        GameStateManager mgr = Object.FindAnyObjectByType<GameStateManager>();
        GameObject mgrGo;
        if (mgr == null)
        {
            mgrGo = new GameObject("GameStateManager");
            Undo.RegisterCreatedObjectUndo(mgrGo, "Create GameStateManager");
            mgr = Undo.AddComponent<GameStateManager>(mgrGo);
        }

        HitstopController hitstop = Object.FindAnyObjectByType<HitstopController>();
        CinemachineInputAxisController camInput = Object.FindAnyObjectByType<CinemachineInputAxisController>();

        SerializedObject so = new SerializedObject(mgr);
        so.FindProperty("hitstopController").objectReferenceValue = hitstop;
        so.FindProperty("cameraInputController").objectReferenceValue = camInput;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(mgr);
    }

    private static void EnsureActiveSceneInBuildSettings()
    {
        string scenePath = EditorSceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(scenePath))
            return;

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].path == scenePath)
            {
                if (!existing[i].enabled)
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing;
                }
                return;
            }
        }

        var updated = new EditorBuildSettingsScene[existing.Length + 1];
        for (int i = 0; i < existing.Length; i++)
            updated[i] = existing[i];
        updated[existing.Length] = new EditorBuildSettingsScene(scenePath, true);
        EditorBuildSettings.scenes = updated;
    }

    private static Font LoadBuiltinFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null)
            f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

    private static GameObject CreateFullStretchPanel(Transform parent, string name)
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
        Transform parent, string name, Color bgColor,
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

        Image img = go.GetComponent<Image>();
        img.color = bgColor;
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

    private static (RectTransform fillRect, RectTransform ghostRect, Image fillImg) CreateBar(
        RectTransform parent, string name, Vector2 topLeftPos, Vector2 size, Color fillColor, bool withGhost)
    {
        RectTransform track = CreateBox(parent, name, TrackBg,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), topLeftPos, size);

        RectTransform ghostRect = null;
        if (withGhost)
        {
            GameObject ghostGo = new GameObject("GhostFill", typeof(RectTransform), typeof(Image));
            ghostGo.transform.SetParent(track, false);
            ghostRect = ghostGo.GetComponent<RectTransform>();
            ghostRect.anchorMin = Vector2.zero;
            ghostRect.anchorMax = Vector2.one;
            ghostRect.offsetMin = Vector2.zero;
            ghostRect.offsetMax = Vector2.zero;
            ghostGo.GetComponent<Image>().color = GhostBarColor;
        }

        GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(track, false);
        RectTransform fillRect = fillGo.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImg = fillGo.GetComponent<Image>();
        fillImg.color = fillColor;

        return (fillRect, ghostRect, fillImg);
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
        sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
        sh.effectDistance = new Vector2(1.2f, -1.2f);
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

        CreateLabel(rt, "Label", label, font, 20, FontStyle.Bold, TextPrimary,
            TextAnchor.MiddleCenter, Vector2.zero, size, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        return btn;
    }

    private static (GameObject panelRoot, Button resumeBtn, Button restartBtn, Button quitBtn, Text statsText) CreateModalPanel(
        Transform canvasTransform, string name, string title, string subtitle,
        Color accentColor, Font font, bool includeResume, string primaryRestartLabel, bool includeStats)
    {
        GameObject backdrop = CreateFullStretchPanel(canvasTransform, name);
        Image bgImg = backdrop.AddComponent<Image>();
        bgImg.color = ModalBackdrop;

        float cardHeight = includeResume ? 420f : 440f;
        RectTransform card = CreateBox(backdrop.transform, "Card", ModalCardBg,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(560f, cardHeight));

        CreateAccentStrip(card, accentColor, top: true, height: 5f);

        CreateLabel(card, "Title", title, font, 44, FontStyle.Bold, accentColor,
            TextAnchor.MiddleCenter, new Vector2(0f, -34f), new Vector2(500f, 56f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

        CreateLabel(card, "Subtitle", subtitle, font, 17, FontStyle.Normal, TextMuted,
            TextAnchor.MiddleCenter, new Vector2(0f, -96f), new Vector2(490f, 44f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

        Text statsText = null;
        if (includeStats)
        {
            RectTransform statsBox = CreateBox(card, "StatsBox", new Color(0.05f, 0.06f, 0.09f, 0.85f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -154f), new Vector2(460f, 102f));

            statsText = CreateLabel(statsBox, "StatsText",
                "TIEMPO DE COMBATE: 00:00\nPARRIES PERFECTOS: 0\nCONTRAATAQUES: 0",
                font, 17, FontStyle.Bold, TextPrimary,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(440f, 92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        }

        Button resumeBtn = null;
        Button restartBtn;
        Button quitBtn;

        if (includeResume)
        {
            resumeBtn = CreateStyledButton(card, "ResumeButton", "REANUDAR", font,
                new Vector2(0f, 184f), new Vector2(360f, 52f), accentColor);
            restartBtn = CreateStyledButton(card, "RestartButton", primaryRestartLabel, font,
                new Vector2(0f, 114f), new Vector2(360f, 52f), new Color(0.20f, 0.23f, 0.29f, 1f));
            quitBtn = CreateStyledButton(card, "QuitButton", "SALIR", font,
                new Vector2(0f, 44f), new Vector2(360f, 52f), new Color(0.15f, 0.16f, 0.20f, 1f));
        }
        else
        {
            restartBtn = CreateStyledButton(card, "RestartButton", primaryRestartLabel, font,
                new Vector2(0f, 106f), new Vector2(360f, 54f), accentColor);
            quitBtn = CreateStyledButton(card, "QuitButton", "SALIR", font,
                new Vector2(0f, 38f), new Vector2(360f, 52f), new Color(0.15f, 0.16f, 0.20f, 1f));
        }

        return (backdrop, resumeBtn, restartBtn, quitBtn, statsText);
    }
}
