using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public static class Step13CombatDepthSetup
{
    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string CharMatFolder = "Assets/_Project/Materials/Characters";
    private const string VfxMatFolder = "Assets/_Project/Materials/VFX";
    private const string AudioFolder = "Assets/_Project/Audio";
    private const string SparkTexPath = "Assets/_Project/Materials/VFX/Tex_VFX_SparkDot.png";

    [MenuItem("Tools/KatanaDungeon/Configurar v0.2 Bloque 2 (Lock-On, Imparables, Postura y Curacion)")]
    public static void SetupV02Block2()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) == null)
        {
            Debug.LogError($"[v0.2 Bloque 2] No se encontro {ArenaScenePath}. Ejecuta primero el Paso 10.");
            return;
        }

        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.Refresh();

        var arenaScene = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);

        // 1. Materiales de alerta roja imparable y chispas esmeralda de curacion
        Material unparryableMat = CreateOrUpdateEmissiveLit("Mat_UnparryableWarning", "#FF1028", "#FF0A20", 4.0f);
        Material healVfxMat = CreateOrUpdateHealParticleMaterial();

        // 2. Añadir PlayerLockOn y PlayerHealing a Player
        SetupPlayerComponents();

        // 3. Configurar Postura real e Indicador de Ataque Imparable en los 3 esqueletos
        int enemyCount = SetupEnemiesDepth(unparryableMat);

        // 4. Conectar los 3 nuevos SFX y HealVFX en GameFeelManager
        SetupGameFeelV02(healVfxMat);

        // 5. Añadir Reticula de Lock-On, contador de Frascos [E] y leyenda actualizada al HUD
        SetupHUDV02();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(arenaScene);
        EditorSceneManager.SaveScene(arenaScene);

        Debug.Log(
            $"[v0.2 Bloque 2] ¡Combate Avanzado listo en Arena_Mazmorra ({enemyCount} enemigos)! " +
            "Lock-On (Tab / Clic Central, Q cambia objetivo), Ataques Imparables Rojos (solo Dash!), " +
            "Postura de 2 Parries en el Campeon y Frascos de Curacion (tecla E). ¡Dale a Play!"
        );
    }

    private static void SetupPlayerComponents()
    {
        PlayerCombat combat = Object.FindAnyObjectByType<PlayerCombat>();
        if (combat == null)
            return;

        GameObject playerGo = combat.gameObject;

        // Lock-On con CinemachineOrbitalFollow (siempre usar == null con UnityEngine.Object, nunca ??)
        PlayerLockOn lockOn = playerGo.GetComponent<PlayerLockOn>();
        if (lockOn == null)
            lockOn = Undo.AddComponent<PlayerLockOn>(playerGo);

        CinemachineOrbitalFollow orbital = Object.FindAnyObjectByType<CinemachineOrbitalFollow>();
        SerializedObject lockSO = new SerializedObject(lockOn);
        lockSO.FindProperty("orbitalFollow").objectReferenceValue = orbital;
        lockSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(lockOn);

        // Curacion limitada con Frascos (E)
        PlayerHealing healing = playerGo.GetComponent<PlayerHealing>();
        if (healing == null)
            healing = Undo.AddComponent<PlayerHealing>(playerGo);

        SerializedObject healSO = new SerializedObject(healing);
        healSO.FindProperty("maxFlasks").intValue = 2;
        healSO.FindProperty("healAmount").floatValue = 45f;
        healSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(healing);
    }

    private static int SetupEnemiesDepth(Material unparryableMat)
    {
        EnemyAI[] enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
        foreach (EnemyAI enemy in enemies)
        {
            // Crear indicador rojo brillante para ataques imparables (solo Dash)
            Transform indTr = enemy.transform.Find("UnparryableIndicator");
            GameObject indGo;
            if (indTr == null)
            {
                indGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(indGo, "Create UnparryableIndicator");
                indGo.name = "UnparryableIndicator";
                indGo.transform.SetParent(enemy.transform, false);
                indGo.transform.localPosition = new Vector3(0f, 2.28f, 0f);
                indGo.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
                indGo.transform.localScale = Vector3.one * 0.34f;

                Collider c = indGo.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            else
            {
                indGo = indTr.gameObject;
            }

            Renderer r = indGo.GetComponent<Renderer>();
            if (r != null && unparryableMat != null)
                r.sharedMaterial = unparryableMat;

            indGo.SetActive(false);

            bool isChampion = enemy.name.Contains("Champion") || enemy.name.Contains("Campeon");
            bool isFlanker = enemy.name.Contains("Flanker");

            SerializedObject aiSO = new SerializedObject(enemy);
            aiSO.FindProperty("unparryableIndicator").objectReferenceValue = indGo;
            aiSO.FindProperty("maxPosture").floatValue = 100f;

            if (isChampion)
            {
                // Campeon: 2 Parries para romper postura + 45% de ataques pesados imparables rojos!
                aiSO.FindProperty("postureDamagePerParry").floatValue = 50f;
                aiSO.FindProperty("postureDamagePerHit").floatValue = 12f;
                aiSO.FindProperty("canUseUnparryableAttack").boolValue = true;
                aiSO.FindProperty("unparryableChance").floatValue = 0.45f;
                aiSO.FindProperty("unparryableTelegraphDuration").floatValue = 0.85f;
            }
            else if (isFlanker)
            {
                // Flanco: 1 Parry rompe postura + 28% de ataque imparable rojo ocasional
                aiSO.FindProperty("postureDamagePerParry").floatValue = 100f;
                aiSO.FindProperty("postureDamagePerHit").floatValue = 15f;
                aiSO.FindProperty("canUseUnparryableAttack").boolValue = true;
                aiSO.FindProperty("unparryableChance").floatValue = 0.28f;
                aiSO.FindProperty("unparryableTelegraphDuration").floatValue = 0.80f;
            }
            else
            {
                // Vanguardia: duelo inicial 100% parreable (1 Parry rompe postura)
                aiSO.FindProperty("postureDamagePerParry").floatValue = 100f;
                aiSO.FindProperty("postureDamagePerHit").floatValue = 15f;
                aiSO.FindProperty("canUseUnparryableAttack").boolValue = false;
            }

            aiSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(enemy);
        }

        return enemies.Length;
    }

    private static void SetupGameFeelV02(Material healVfxMat)
    {
        CombatAudioController audio = Object.FindAnyObjectByType<CombatAudioController>();
        if (audio != null)
        {
            SerializedObject aSO = new SerializedObject(audio);
            AssignClip(aSO, "unparryableWarnClip", "sfx_unparryable_warn.wav");
            AssignClip(aSO, "postureBreakClip", "sfx_posture_break.wav");
            AssignClip(aSO, "healFlaskClip", "sfx_heal_flask.wav");
            aSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(audio);
        }

        CombatVFXController vfx = Object.FindAnyObjectByType<CombatVFXController>();
        if (vfx != null)
        {
            Transform healTr = vfx.transform.Find("HealVFX");
            GameObject healGo;
            if (healTr == null)
            {
                healGo = new GameObject("HealVFX");
                Undo.RegisterCreatedObjectUndo(healGo, "Create HealVFX");
                healGo.transform.SetParent(vfx.transform, false);
            }
            else
            {
                healGo = healTr.gameObject;
            }

            ParticleSystem ps = healGo.GetComponent<ParticleSystem>();
            if (ps == null)
                ps = Undo.AddComponent<ParticleSystem>(healGo);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 1.0f, 0.72f, 1f),
                new Color(0.95f, 1.0f, 0.65f, 1f)
            );
            main.gravityModifier = -0.55f;

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            var rend = healGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
                if (healVfxMat != null)
                    rend.sharedMaterial = healVfxMat;
            }

            SerializedObject vSO = new SerializedObject(vfx);
            vSO.FindProperty("healVfx").objectReferenceValue = ps;
            vSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(vfx);
        }
    }

    private static void SetupHUDV02()
    {
        CombatHUDController hud = Object.FindAnyObjectByType<CombatHUDController>();
        if (hud == null)
            return;

        Transform hudRoot = hud.transform.Find("HUD_Root");
        if (hudRoot == null)
            return;

        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                      ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

        // 1. Restaurar PlayerStatusPanel arriba-izquierda a su tamaño compacto y quitar texto antiguo de frascos
        Transform playerPanelTr = hudRoot.Find("PlayerStatusPanel");
        if (playerPanelTr is RectTransform pRt)
        {
            Undo.RecordObject(pRt, "Restore compact PlayerStatusPanel height");
            pRt.sizeDelta = new Vector2(440f, 128f);

            Transform oldFlask = pRt.Find("FlasksText");
            if (oldFlask != null) Object.DestroyImmediate(oldFlask.gameObject);
        }

        // 1B. Crear Slot dedicado de Curacion en la ESQUINA INFERIOR IZQUIERDA (estilo Souls/Sekiro)
        Transform oldSlot = hudRoot.Find("HealSlotPanel");
        if (oldSlot != null) Object.DestroyImmediate(oldSlot.gameObject);

        Color slotBg = new Color(0.06f, 0.07f, 0.10f, 0.88f);
        Color emerald = new Color(0.28f, 0.92f, 0.58f, 1f);

        GameObject slotGo = new GameObject("HealSlotPanel", typeof(RectTransform), typeof(Image));
        slotGo.transform.SetParent(hudRoot, false);
        RectTransform slotRt = slotGo.GetComponent<RectTransform>();
        slotRt.anchorMin = new Vector2(0f, 0f);
        slotRt.anchorMax = new Vector2(0f, 0f);
        slotRt.pivot = new Vector2(0f, 0f);
        slotRt.anchoredPosition = new Vector2(36f, 28f);
        slotRt.sizeDelta = new Vector2(116f, 134f);
        slotGo.GetComponent<Image>().color = slotBg;

        // Franja superior de acento (cambia de color segun estado: listo / recargando / agotado)
        GameObject accentGo = new GameObject("AccentBorder", typeof(RectTransform), typeof(Image));
        accentGo.transform.SetParent(slotRt, false);
        RectTransform accentRt = accentGo.GetComponent<RectTransform>();
        accentRt.anchorMin = new Vector2(0f, 1f);
        accentRt.anchorMax = new Vector2(1f, 1f);
        accentRt.pivot = new Vector2(0.5f, 1f);
        accentRt.anchoredPosition = Vector2.zero;
        accentRt.sizeDelta = new Vector2(0f, 4f);
        Image flaskAccentBorder = accentGo.GetComponent<Image>();
        flaskAccentBorder.color = emerald;

        // Area cuadrada del icono del frasco (92x86)
        GameObject iconBoxGo = new GameObject("FlaskIconBox", typeof(RectTransform), typeof(Image));
        iconBoxGo.transform.SetParent(slotRt, false);
        RectTransform iconBoxRt = iconBoxGo.GetComponent<RectTransform>();
        iconBoxRt.anchorMin = new Vector2(0.5f, 1f);
        iconBoxRt.anchorMax = new Vector2(0.5f, 1f);
        iconBoxRt.pivot = new Vector2(0.5f, 1f);
        iconBoxRt.anchoredPosition = new Vector2(0f, -12f);
        iconBoxRt.sizeDelta = new Vector2(94f, 88f);
        iconBoxGo.GetComponent<Image>().color = new Color(0.11f, 0.13f, 0.18f, 0.92f);

        // Icono geometrico estilizado del Frasco (corcho + cuello + botella + liquido esmeralda)
        CreateIconPart(iconBoxRt, "FlaskCork", new Vector2(0f, 28f), new Vector2(14f, 9f), new Color(0.56f, 0.36f, 0.20f, 1f));
        CreateIconPart(iconBoxRt, "FlaskNeck", new Vector2(0f, 17f), new Vector2(18f, 15f), new Color(0.75f, 0.82f, 0.88f, 0.85f));
        CreateIconPart(iconBoxRt, "FlaskBodyGlass", new Vector2(0f, -7f), new Vector2(44f, 44f), new Color(0.22f, 0.27f, 0.34f, 0.95f));
        Image flaskLiquidImage = CreateIconPart(iconBoxRt, "FlaskLiquid", new Vector2(0f, -11f), new Vector2(36f, 32f), emerald);
        CreateIconPart(iconBoxRt, "FlaskHighlight", new Vector2(-10f, -6f), new Vector2(6f, 22f), new Color(1f, 1f, 1f, 0.40f));

        // Cortina oscura de Cooldown que drena verticalmente sobre el icono
        GameObject cdOverlayGo = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(Image));
        cdOverlayGo.transform.SetParent(iconBoxRt, false);
        RectTransform flaskCooldownOverlay = cdOverlayGo.GetComponent<RectTransform>();
        flaskCooldownOverlay.anchorMin = Vector2.zero;
        flaskCooldownOverlay.anchorMax = new Vector2(1f, 0f);
        flaskCooldownOverlay.offsetMin = Vector2.zero;
        flaskCooldownOverlay.offsetMax = Vector2.zero;
        Image cdOverlayImg = cdOverlayGo.GetComponent<Image>();
        cdOverlayImg.color = new Color(0.03f, 0.04f, 0.07f, 0.76f);
        cdOverlayImg.raycastTarget = false;
        cdOverlayGo.SetActive(false);

        // Contador numerico de Cooldown centrado sobre el icono (ej. "0.8s")
        Text flaskCooldownText = CreateHudText(iconBoxRt, "CooldownText", "", uiFont, 22, FontStyle.Bold,
            new Color(1f, 0.94f, 0.72f, 1f), TextAnchor.MiddleCenter,
            Vector2.zero, new Vector2(88f, 36f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        flaskCooldownText.gameObject.SetActive(false);

        // Insignia de tecla [E] arriba-izquierda del icono
        GameObject keyBadgeGo = new GameObject("KeyBadge", typeof(RectTransform), typeof(Image));
        keyBadgeGo.transform.SetParent(iconBoxRt, false);
        RectTransform keyRt = keyBadgeGo.GetComponent<RectTransform>();
        keyRt.anchorMin = new Vector2(0f, 1f);
        keyRt.anchorMax = new Vector2(0f, 1f);
        keyRt.pivot = new Vector2(0f, 1f);
        keyRt.anchoredPosition = new Vector2(4f, -4f);
        keyRt.sizeDelta = new Vector2(24f, 22f);
        keyBadgeGo.GetComponent<Image>().color = new Color(0.06f, 0.07f, 0.10f, 0.92f);

        CreateHudText(keyRt, "KeyLabel", "E", uiFont, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
            Vector2.zero, new Vector2(24f, 22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        // Insignia de usos restantes (ej. "2 / 2") abajo-derecha del icono
        GameObject countBadgeGo = new GameObject("UsesBadge", typeof(RectTransform), typeof(Image));
        countBadgeGo.transform.SetParent(iconBoxRt, false);
        RectTransform cntRt = countBadgeGo.GetComponent<RectTransform>();
        cntRt.anchorMin = new Vector2(1f, 0f);
        cntRt.anchorMax = new Vector2(1f, 0f);
        cntRt.pivot = new Vector2(1f, 0f);
        cntRt.anchoredPosition = new Vector2(-4f, 4f);
        cntRt.sizeDelta = new Vector2(42f, 22f);
        countBadgeGo.GetComponent<Image>().color = new Color(0.06f, 0.07f, 0.10f, 0.92f);

        Text flasksText = CreateHudText(cntRt, "UsesText", "2 / 2", uiFont, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
            Vector2.zero, new Vector2(42f, 22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        // Etiqueta inferior de estado ("CURAR" / "RECARGANDO" / "AGOTADO")
        Text flaskStatusLabel = CreateHudText(slotRt, "FlaskStatusLabel", "CURAR", uiFont, 13, FontStyle.Bold, emerald,
            TextAnchor.MiddleCenter, new Vector2(0f, 8f), new Vector2(108f, 20f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));

        // 2. Crear Reticula de Lock-On (rombo giratorio limpio sobre el enemigo fijado)
        Transform oldReticle = hudRoot.Find("LockOnReticle");
        if (oldReticle != null) Object.DestroyImmediate(oldReticle.gameObject);

        GameObject reticleGo = new GameObject("LockOnReticle", typeof(RectTransform), typeof(Image));
        reticleGo.transform.SetParent(hudRoot, false);
        RectTransform rRt = reticleGo.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(0.5f, 0.5f);
        rRt.anchorMax = new Vector2(0.5f, 0.5f);
        rRt.pivot = new Vector2(0.5f, 0.5f);
        rRt.sizeDelta = new Vector2(28f, 28f);
        rRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        Image outerImg = reticleGo.GetComponent<Image>();
        outerImg.color = Color.white;
        outerImg.raycastTarget = false;

        // Interior oscuro + punto central brillante para aspecto de mira profesional sin Sprite externo
        GameObject innerGo = new GameObject("InnerCutout", typeof(RectTransform), typeof(Image));
        innerGo.transform.SetParent(reticleGo.transform, false);
        RectTransform inRt = innerGo.GetComponent<RectTransform>();
        inRt.anchorMin = new Vector2(0.5f, 0.5f);
        inRt.anchorMax = new Vector2(0.5f, 0.5f);
        inRt.sizeDelta = new Vector2(18f, 18f);
        Image inImg = innerGo.GetComponent<Image>();
        inImg.color = new Color(0.05f, 0.06f, 0.09f, 0.72f);
        inImg.raycastTarget = false;

        GameObject dotGo = new GameObject("CenterDot", typeof(RectTransform), typeof(Image));
        dotGo.transform.SetParent(reticleGo.transform, false);
        RectTransform dRt = dotGo.GetComponent<RectTransform>();
        dRt.anchorMin = new Vector2(0.5f, 0.5f);
        dRt.anchorMax = new Vector2(0.5f, 0.5f);
        dRt.sizeDelta = new Vector2(6f, 6f);
        Image dImg = dotGo.GetComponent<Image>();
        dImg.color = Color.white;
        dImg.raycastTarget = false;

        reticleGo.SetActive(false);

        // 3. Actualizar leyenda discreta de controles en HUD
        Transform controlsHintTr = hudRoot.Find("ControlsHintPanel");
        if (controlsHintTr is RectTransform cRt)
        {
            cRt.sizeDelta = new Vector2(900f, 34f);
            Text cTxt = cRt.GetComponentInChildren<Text>();
            if (cTxt != null)
            {
                cTxt.rectTransform.sizeDelta = new Vector2(884f, 28f);
                cTxt.text = "WASD Mover  |  Tab/Clic Med. Fijar (Q Cambiar)  |  Clic Izq. Combo  |  Clic Der. Parry  |  Shift/Espacio Dash  |  E Curar  |  Esc Pausa";
            }
        }

        // 4. Conectar nuevas referencias en CombatHUDController
        SerializedObject hudSO = new SerializedObject(hud);
        hudSO.FindProperty("flasksText").objectReferenceValue = flasksText;
        hudSO.FindProperty("flaskAccentBorder").objectReferenceValue = flaskAccentBorder;
        hudSO.FindProperty("flaskLiquidImage").objectReferenceValue = flaskLiquidImage;
        hudSO.FindProperty("flaskCooldownOverlay").objectReferenceValue = flaskCooldownOverlay;
        hudSO.FindProperty("flaskCooldownText").objectReferenceValue = flaskCooldownText;
        hudSO.FindProperty("flaskStatusLabel").objectReferenceValue = flaskStatusLabel;
        hudSO.FindProperty("lockOnReticleRect").objectReferenceValue = rRt;
        hudSO.FindProperty("lockOnReticleImage").objectReferenceValue = outerImg;
        hudSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(hud);
    }

    private static Image CreateIconPart(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Text CreateHudText(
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
        txt.raycastTarget = false;

        Shadow sh = go.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.80f);
        sh.effectDistance = new Vector2(1.2f, -1.2f);
        return txt;
    }

    private static void AssignClip(SerializedObject so, string propName, string fileName)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{fileName}");
        if (clip != null)
            so.FindProperty(propName).objectReferenceValue = clip;
        else
            Debug.LogWarning($"[v0.2 Bloque 2] No se encontro clip: {AudioFolder}/{fileName}");
    }

    private static Material CreateOrUpdateEmissiveLit(string name, string hex, string emissiveHex, float intensity)
    {
        string path = $"{CharMatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (ColorUtility.TryParseHtmlString(hex, out Color col))
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        }
        if (ColorUtility.TryParseHtmlString(emissiveHex, out Color em))
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", em * intensity);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateHealParticleMaterial()
    {
        string path = $"{VfxMatFolder}/Mat_VFX_Heal.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SparkTexPath);
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.35f, 1f, 0.65f, 1f));
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive glow
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        EditorUtility.SetDirty(mat);
        return mat;
    }
}
