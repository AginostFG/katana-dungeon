using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.AI.Navigation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public static class Step15WavesAndArcherSetup
{
    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string EnvMatFolder = "Assets/_Project/Materials/Environment";
    private const string VfxMatFolder = "Assets/_Project/Materials/VFX";
    private const string AudioFolder = "Assets/_Project/Audio";
    private const string DataEnemyFolder = "Assets/_Project/Data/Enemies";
    private const string PrefabsFolder = "Assets/_Project/Prefabs";

    private const string BowModelPath = "Assets/_Project/Models/Enemy_Bow_Worn.fbx";
    private const string ArrowModelPath = "Assets/_Project/Models/Enemy_Arrow.fbx";
    private const string ArchOpenModelPath = "Assets/_Project/Models/Environment/Env_DungeonArchOpen.fbx";
    private const string PortcullisModelPath = "Assets/_Project/Models/Environment/Env_DungeonPortcullis.fbx";
    private const string SparkTexPath = "Assets/_Project/Materials/VFX/Tex_VFX_SparkDot.png";

    private const string MeleeEnemyPrefabPath = PrefabsFolder + "/Enemy_Skeleton.prefab";
    private const string ArcherEnemyPrefabPath = PrefabsFolder + "/Enemy_Skeleton_Archer.prefab";
    private const string ArrowPrefabPath = PrefabsFolder + "/Projectile_Arrow.prefab";

    [MenuItem("Tools/KatanaDungeon/Configurar v0.2 Bloque 4 (Oleadas, Reja Movil y Arquero)")]
    public static void SetupV02Block4()
    {
        EnsureFolder("Assets/_Project/Materials", "Environment");
        EnsureFolder("Assets/_Project/Materials", "VFX");
        EnsureFolder("Assets/_Project", "Data");
        EnsureFolder("Assets/_Project/Data", "Enemies");
        EnsureFolder("Assets/_Project", "Prefabs");
        AssetDatabase.Refresh();

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) == null)
        {
            Debug.LogError($"[v0.2 Bloque 4] No se encontro {ArenaScenePath}. Ejecuta primero el Paso 10.");
            return;
        }

        // 1. Materiales URP planos y remapeo de los 4 nuevos modelos Blender
        Dictionary<string, Material> mats = BuildAndLoadMaterials();
        string[] bowArrowMats = { "Mat_Arc_Wood", "Mat_Arc_Leather", "Mat_Arc_String", "Mat_Arc_Iron", "Mat_Arc_Fletching", "Mat_Env_Bronze" };
        string[] gateMats = { "Mat_Env_StoneDark", "Mat_Env_StoneMid", "Mat_Env_StoneLight", "Mat_Env_IronDark", "Mat_Env_Bronze", "Mat_Env_BannerCrimson" };

        ConfigureFbxMaterials(BowModelPath, mats, bowArrowMats);
        ConfigureFbxMaterials(ArrowModelPath, mats, bowArrowMats);
        ConfigureFbxMaterials(ArchOpenModelPath, mats, gateMats);
        ConfigureFbxMaterials(PortcullisModelPath, mats, gateMats);

        Material arrowTrailMat = CreateOrUpdateArrowTrailMaterial();

        // 2. ScriptableObject del nuevo arquetipo: Arquero Esqueleto + cargar los 3 existentes
        EnemyStatsSO archerSO = CreateOrUpdateArcherStats();
        EnemyStatsSO vanguardSO = AssetDatabase.LoadAssetAtPath<EnemyStatsSO>($"{DataEnemyFolder}/EnemyStats_Vanguard.asset");
        EnemyStatsSO flankerSO = AssetDatabase.LoadAssetAtPath<EnemyStatsSO>($"{DataEnemyFolder}/EnemyStats_Flanker.asset");
        EnemyStatsSO championSO = AssetDatabase.LoadAssetAtPath<EnemyStatsSO>($"{DataEnemyFolder}/EnemyStats_Champion.asset");

        // 3. Asegurar indicadores de Parry/Imparable en Enemy_Skeleton.prefab y crear Projectile_Arrow + Enemy_Skeleton_Archer
        EnsureMeleePrefabIndicators();
        GameObject arrowPrefab = BuildArrowPrefab(arrowTrailMat);
        GameObject meleePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeleeEnemyPrefabPath);
        GameObject archerPrefab = BuildArcherPrefab(meleePrefab, archerSO);

        if (arrowPrefab == null || meleePrefab == null || archerPrefab == null)
        {
            Debug.LogError("[v0.2 Bloque 4] Faltan prefabs base (Enemy_Skeleton, Projectile_Arrow o Enemy_Skeleton_Archer). Verifica que existan los FBX y Enemy_Skeleton.prefab.");
            return;
        }

        // 4. Abrir Arena_Mazmorra.unity e integrar Portal Movil, ArrowPool, WaveManager, Audio y Banner HUD
        EditorSceneManager.SaveOpenScenes();
        var arenaScene = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);

        DungeonGateController gateController = UpgradeNorthPortalWithMovingGate();
        SetupArrowPool(arrowPrefab);
        SetupWaveManager(gateController, meleePrefab, archerPrefab, vanguardSO, flankerSO, championSO, archerSO);
        WireNewAudioClips();
        SetupWaveBannerHUD();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(arenaScene);
        EditorSceneManager.SaveScene(arenaScene);

        // Re-hornear NavMesh tras reemplazar Portal_Norte dentro de Entorno
        NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
        if (surface != null)
            NavMeshAssetManager.instance.StartBakingSurfaces(new Object[] { surface });

        Debug.Log(
            "[v0.2 Bloque 4] ¡Arena_Mazmorra actualizada con exito!\n" +
            "- Portal Norte ahora tiene Reja Levadiza movil con sonido de cadenas.\n" +
            "- ArrowPool (Object Pooling x14) + Projectile_Arrow desviable con Parry!\n" +
            "- Nuevo enemigo: Enemy_Skeleton_Archer (con arco desgastado + IA tactica).\n" +
            "- WaveManager con 3 oleadas progresivas + Banner de Oleada en HUD.\n" +
            "Espera 1-2 s al NavMesh azul, pulsa Ctrl+S y dale a Play!"
        );
    }

    private static DungeonGateController UpgradeNorthPortalWithMovingGate()
    {
        GameObject envRoot = GameObject.Find("Entorno");
        if (envRoot == null)
        {
            Debug.LogWarning("[v0.2 Bloque 4] No se encontro el objeto 'Entorno'.");
            return null;
        }

        Transform wallsGroup = envRoot.transform.Find("Murallas_y_Portales");
        if (wallsGroup == null)
            wallsGroup = envRoot.transform;

        Transform oldPortal = wallsGroup.Find("Portal_Norte");
        Vector3 portalPos = new Vector3(0f, 0f, 14.1f);
        Quaternion portalRot = Quaternion.Euler(0f, 180f, 0f);
        if (oldPortal != null)
        {
            portalPos = oldPortal.localPosition;
            portalRot = oldPortal.localRotation;
            Object.DestroyImmediate(oldPortal.gameObject);
        }

        GameObject archOpenAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ArchOpenModelPath);
        GameObject portcullisAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PortcullisModelPath);
        if (archOpenAsset == null || portcullisAsset == null)
        {
            Debug.LogWarning("[v0.2 Bloque 4] No se encontraron Env_DungeonArchOpen.fbx o Env_DungeonPortcullis.fbx.");
            return null;
        }

        GameObject portalGo = PrefabUtility.InstantiatePrefab(archOpenAsset, wallsGroup) as GameObject;
        if (portalGo == null)
            return null;

        portalGo.name = "Portal_Norte";
        portalGo.transform.localPosition = portalPos;
        portalGo.transform.localRotation = portalRot;
        portalGo.transform.localScale = Vector3.one;

        // Colisionadores laterales solidos en las columnas de piedra (dejan libre el vano central)
        CreatePillarBlocker(portalGo.transform, "PillarCollider_Left", new Vector3(-2.6f, 2.8f, 0f), new Vector3(1.55f, 5.6f, 1.55f));
        CreatePillarBlocker(portalGo.transform, "PillarCollider_Right", new Vector3(2.6f, 2.8f, 0f), new Vector3(1.55f, 5.6f, 1.55f));
        // Colisionador trasero fuera de la arena para que el jugador nunca se salga por detras del portal
        CreatePillarBlocker(portalGo.transform, "BackBoundaryCollider", new Vector3(0f, 2.8f, -1.1f), new Vector3(4.6f, 5.6f, 0.45f));

        // Reja Levadiza movil como hijo del Portal Norte
        GameObject gateGo = PrefabUtility.InstantiatePrefab(portcullisAsset, portalGo.transform) as GameObject;
        gateGo.name = "MovingPortcullis";
        gateGo.transform.localPosition = Vector3.zero;
        gateGo.transform.localRotation = Quaternion.identity;
        gateGo.transform.localScale = Vector3.one;

        BoxCollider gateBlocker = gateGo.GetComponent<BoxCollider>();
        if (gateBlocker == null)
            gateBlocker = gateGo.AddComponent<BoxCollider>();
        gateBlocker.center = new Vector3(0f, 2.15f, 0f);
        gateBlocker.size = new Vector3(3.9f, 4.3f, 0.35f);

        DungeonGateController controller = portalGo.GetComponent<DungeonGateController>();
        if (controller == null)
            controller = portalGo.AddComponent<DungeonGateController>();

        SerializedObject cSO = new SerializedObject(controller);
        cSO.FindProperty("portcullisTransform").objectReferenceValue = gateGo.transform;
        cSO.FindProperty("gateBlockerCollider").objectReferenceValue = gateBlocker;
        cSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(controller);

        return controller;
    }

    private static void CreatePillarBlocker(Transform parent, string name, Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    private static void SetupArrowPool(GameObject arrowPrefab)
    {
        ArrowPool existing = Object.FindAnyObjectByType<ArrowPool>();
        GameObject poolGo;
        if (existing != null)
        {
            poolGo = existing.gameObject;
        }
        else
        {
            poolGo = new GameObject("ArrowPool");
            existing = poolGo.AddComponent<ArrowPool>();
        }

        SerializedObject so = new SerializedObject(existing);
        so.FindProperty("arrowPrefab").objectReferenceValue = arrowPrefab.GetComponent<ArrowProjectile>();
        so.FindProperty("initialPoolSize").intValue = 14;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(existing);
    }

    private static void SetupWaveManager(
        DungeonGateController gateController,
        GameObject meleePrefab,
        GameObject archerPrefab,
        EnemyStatsSO vanguardSO,
        EnemyStatsSO flankerSO,
        EnemyStatsSO championSO,
        EnemyStatsSO archerSO)
    {
        // Limpiar enemigos estaticos previos de la escena para que WaveManager controle las 3 oleadas
        GameObject enemiesContainer = GameObject.Find("Enemigos_Mazmorra");
        if (enemiesContainer == null)
        {
            enemiesContainer = new GameObject("Enemigos_Mazmorra");
        }
        else
        {
            for (int i = enemiesContainer.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(enemiesContainer.transform.GetChild(i).gameObject);
            }
        }

        // Eliminar cualquier enemigo suelto que hubiera quedado fuera del contenedor
        EnemyHealth[] strayEnemies = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        for (int i = 0; i < strayEnemies.Length; i++)
        {
            if (strayEnemies[i] != null)
                Object.DestroyImmediate(strayEnemies[i].gameObject);
        }

        WaveManager waveMgr = Object.FindAnyObjectByType<WaveManager>();
        if (waveMgr == null)
        {
            GameObject wmGo = new GameObject("WaveManager");
            waveMgr = wmGo.AddComponent<WaveManager>();
        }

        SerializedObject wmSO = new SerializedObject(waveMgr);
        wmSO.FindProperty("northGate").objectReferenceValue = gateController;
        wmSO.FindProperty("spawnedEnemiesParent").objectReferenceValue = enemiesContainer.transform;
        wmSO.FindProperty("initialStartDelay").floatValue = 0.25f;
        wmSO.FindProperty("interWaveDelay").floatValue = 1.9f;
        wmSO.FindProperty("gateHoldOpenSeconds").floatValue = 3.2f;

        SerializedProperty wavesProp = wmSO.FindProperty("waves");
        wavesProp.ClearArray();

        // OLEADA 1: Duelo clasico 1v1 en el anillo central
        AddWave(wavesProp, "OLEADA 1", "GUARDIA DE LA CRIPTA", openGate: false, refillFlask: false, new[]
        {
            (meleePrefab, vanguardSO, "Enemy_Skeleton_Vanguard", new Vector3(0f, 0.05f, 2.2f), 180f)
        });

        // OLEADA 2: Se abre la Reja Norte -> Acechador + Arquero Esqueleto (+1 Frasco!)
        AddWave(wavesProp, "OLEADA 2", "EMBOSCADA CON ARQUERO", openGate: true, refillFlask: true, new[]
        {
            (meleePrefab, flankerSO, "Enemy_Skeleton_Flanker", new Vector3(-1.4f, 1.05f, 12.2f), 180f),
            (archerPrefab, archerSO, "Enemy_Skeleton_Archer_01", new Vector3(1.8f, 1.05f, 12.0f), 192f)
        });

        // OLEADA 3: Climax -> Campeon Esqueleto (2 Parries + Imparables) + Arquero (+1 Frasco!)
        AddWave(wavesProp, "OLEADA 3", "CAMPEON DE LA MAZMORRA", openGate: true, refillFlask: true, new[]
        {
            (meleePrefab, championSO, "Enemy_Skeleton_Champion", new Vector3(-0.3f, 1.05f, 12.2f), 180f),
            (archerPrefab, archerSO, "Enemy_Skeleton_Archer_02", new Vector3(3.1f, 1.05f, 11.4f), 205f)
        });

        wmSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(waveMgr);
    }

    private static void AddWave(
        SerializedProperty wavesProp,
        string title,
        string subtitle,
        bool openGate,
        bool refillFlask,
        (GameObject prefab, EnemyStatsSO stats, string name, Vector3 pos, float yaw)[] entries)
    {
        int idx = wavesProp.arraySize;
        wavesProp.InsertArrayElementAtIndex(idx);
        SerializedProperty waveEl = wavesProp.GetArrayElementAtIndex(idx);

        waveEl.FindPropertyRelative("waveTitle").stringValue = title;
        waveEl.FindPropertyRelative("waveSubtitle").stringValue = subtitle;
        waveEl.FindPropertyRelative("openGateOnStart").boolValue = openGate;
        waveEl.FindPropertyRelative("refillOneFlaskOnStart").boolValue = refillFlask;

        SerializedProperty enemiesProp = waveEl.FindPropertyRelative("enemies");
        enemiesProp.ClearArray();
        for (int i = 0; i < entries.Length; i++)
        {
            enemiesProp.InsertArrayElementAtIndex(i);
            SerializedProperty eProp = enemiesProp.GetArrayElementAtIndex(i);
            eProp.FindPropertyRelative("enemyPrefab").objectReferenceValue = entries[i].prefab;
            eProp.FindPropertyRelative("statsOverride").objectReferenceValue = entries[i].stats;
            eProp.FindPropertyRelative("instanceName").stringValue = entries[i].name;
            eProp.FindPropertyRelative("spawnPosition").vector3Value = entries[i].pos;
            eProp.FindPropertyRelative("spawnYaw").floatValue = entries[i].yaw;
        }
    }

    private static GameObject BuildArrowPrefab(Material trailMat)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowModelPath);
        if (modelAsset == null)
            return null;

        GameObject tempRoot = new GameObject("Projectile_Arrow");
        GameObject visual = PrefabUtility.InstantiatePrefab(modelAsset, tempRoot.transform) as GameObject;
        if (visual != null)
        {
            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * 1.18f;
        }

        TrailRenderer trail = tempRoot.AddComponent<TrailRenderer>();
        trail.time = 0.18f;
        trail.startWidth = 0.08f;
        trail.endWidth = 0.008f;
        trail.minVertexDistance = 0.05f;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        if (trailMat != null)
            trail.sharedMaterial = trailMat;

        ArrowProjectile proj = tempRoot.AddComponent<ArrowProjectile>();
        SerializedObject pSO = new SerializedObject(proj);
        pSO.FindProperty("trailRenderer").objectReferenceValue = trail;
        pSO.ApplyModifiedProperties();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, ArrowPrefabPath);
        Object.DestroyImmediate(tempRoot);
        return saved;
    }

    private static GameObject BuildArcherPrefab(GameObject meleeSkeletonPrefab, EnemyStatsSO archerSO)
    {
        if (meleeSkeletonPrefab == null)
            return null;

        GameObject bowAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BowModelPath);
        if (bowAsset == null)
            return null;

        GameObject tempRoot = PrefabUtility.InstantiatePrefab(meleeSkeletonPrefab) as GameObject;
        if (tempRoot == null)
            return null;

        PrefabUtility.UnpackPrefabInstance(tempRoot, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        tempRoot.name = "Enemy_Skeleton_Archer";

        // Quitar IA cuerpo a cuerpo y armas de espada/escudo
        EnemyAI oldMeleeAI = tempRoot.GetComponent<EnemyAI>();
        if (oldMeleeAI != null)
            Object.DestroyImmediate(oldMeleeAI);

        DestroyDeepChild(tempRoot.transform, "EnemySwordHolder");
        DestroyDeepChild(tempRoot.transform, "EnemyShieldHolder");
        DestroyDeepChild(tempRoot.transform, "EnemyAttackHitbox");
        DestroyDeepChild(tempRoot.transform, "UnparryableIndicator");
        DestroyDeepChild(tempRoot.transform, "StaggerIndicator");

        // Equipar Arco Desgastado en mixamorig:LeftHand orientado verticalmente al frente
        Transform modelTr = tempRoot.transform.Find("Enemy_Skeleton_Rigged");
        Transform leftHand = null;
        if (modelTr != null)
        {
            leftHand = FindDeepChild(modelTr, "mixamorig:LeftHand");
            if (leftHand == null)
                leftHand = FindDeepChild(modelTr, "LeftHand");
        }

        if (leftHand != null)
        {
            GameObject bowHolder = new GameObject("EnemyBowHolder");
            bowHolder.transform.SetParent(leftHand, false);
            bowHolder.transform.position = leftHand.position + modelTr.forward * 0.045f;
            bowHolder.transform.rotation = Quaternion.LookRotation(modelTr.forward, modelTr.up);
            bowHolder.transform.localScale = Vector3.one;

            GameObject bowGo = PrefabUtility.InstantiatePrefab(bowAsset, bowHolder.transform) as GameObject;
            if (bowGo != null)
            {
                bowGo.name = "Enemy_Bow_Worn";
                bowGo.transform.localPosition = Vector3.zero;
                bowGo.transform.localRotation = Quaternion.identity;
                bowGo.transform.localScale = Vector3.one * 1.05f;
            }
        }

        // Punto de salida limpio de flechas frente al pecho/arco
        GameObject muzzleGo = new GameObject("BowMuzzle");
        muzzleGo.transform.SetParent(tempRoot.transform, false);
        muzzleGo.transform.localPosition = new Vector3(0f, 1.38f, 0.58f);

        Transform teleTr = tempRoot.transform.Find("TelegraphIndicator");
        GameObject teleGo = teleTr != null ? teleTr.gameObject : null;

        // Configurar EnemyHealth y SkeletonArcherAI con el ScriptableObject EnemyStats_Archer
        EnemyHealth eh = tempRoot.GetComponent<EnemyHealth>();
        if (eh != null)
        {
            SerializedObject ehSO = new SerializedObject(eh);
            ehSO.FindProperty("statsProfile").objectReferenceValue = archerSO;
            ehSO.FindProperty("maxHealth").floatValue = archerSO != null ? archerSO.maxHealth : 75f;
            ehSO.ApplyModifiedProperties();
        }

        SkeletonArcherAI archerAI = tempRoot.AddComponent<SkeletonArcherAI>();
        SerializedObject aSO = new SerializedObject(archerAI);
        aSO.FindProperty("statsProfile").objectReferenceValue = archerSO;
        aSO.FindProperty("bowMuzzlePoint").objectReferenceValue = muzzleGo.transform;
        aSO.FindProperty("telegraphIndicator").objectReferenceValue = teleGo;
        aSO.ApplyModifiedProperties();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, ArcherEnemyPrefabPath);
        Object.DestroyImmediate(tempRoot);
        return saved;
    }

    /// <summary>
    /// Garantiza que Enemy_Skeleton.prefab incluya UnparryableIndicator (rojo) y StaggerIndicator (dorado)
    /// para que los esqueletos instanciados dinamicamente en las Oleadas 2 y 3 muestren todas las alertas visuales.
    /// </summary>
    private static void EnsureMeleePrefabIndicators()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MeleeEnemyPrefabPath) == null)
            return;

        Material unparryableMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Characters/Mat_UnparryableWarning.mat");
        Material staggerMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Characters/Mat_ParryStagger.mat");

        GameObject contents = PrefabUtility.LoadPrefabContents(MeleeEnemyPrefabPath);
        if (contents == null)
            return;

        try
        {
            EnemyAI ai = contents.GetComponent<EnemyAI>();
            if (ai == null)
                return;

            Transform unpTr = contents.transform.Find("UnparryableIndicator");
            GameObject unpGo;
            if (unpTr == null)
            {
                unpGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                unpGo.name = "UnparryableIndicator";
                unpGo.transform.SetParent(contents.transform, false);
                unpGo.transform.localPosition = new Vector3(0f, 2.28f, 0f);
                unpGo.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
                unpGo.transform.localScale = Vector3.one * 0.34f;
                Collider col = unpGo.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            else
            {
                unpGo = unpTr.gameObject;
            }
            Renderer unpRend = unpGo.GetComponent<Renderer>();
            if (unpRend != null && unparryableMat != null)
                unpRend.sharedMaterial = unparryableMat;
            unpGo.SetActive(false);

            Transform stagTr = contents.transform.Find("StaggerIndicator");
            GameObject stagGo;
            if (stagTr == null)
            {
                stagGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                stagGo.name = "StaggerIndicator";
                stagGo.transform.SetParent(contents.transform, false);
                stagGo.transform.localPosition = new Vector3(0f, 2.38f, 0f);
                stagGo.transform.localScale = Vector3.one * 0.26f;
                Collider col = stagGo.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            else
            {
                stagGo = stagTr.gameObject;
            }
            Renderer stagRend = stagGo.GetComponent<Renderer>();
            if (stagRend != null && staggerMat != null)
                stagRend.sharedMaterial = staggerMat;
            stagGo.SetActive(false);

            SerializedObject aiSO = new SerializedObject(ai);
            aiSO.FindProperty("unparryableIndicator").objectReferenceValue = unpGo;
            aiSO.FindProperty("staggerIndicator").objectReferenceValue = stagGo;
            aiSO.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(contents, MeleeEnemyPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void WireNewAudioClips()
    {
        CombatAudioController audio = Object.FindAnyObjectByType<CombatAudioController>();
        if (audio == null)
            return;

        SerializedObject so = new SerializedObject(audio);
        AssignClip(so, "bowShootClip", "sfx_bow_shoot.wav");
        AssignClip(so, "arrowDeflectClip", "sfx_arrow_deflect.wav");
        AssignClip(so, "gateChainsClip", "sfx_gate_chains.wav");
        AssignClip(so, "waveHornClip", "sfx_wave_horn.wav");
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);
    }

    private static void SetupWaveBannerHUD()
    {
        CombatHUDController hud = Object.FindAnyObjectByType<CombatHUDController>();
        if (hud == null)
            return;

        Transform hudRoot = hud.transform.Find("HUD_Root");
        if (hudRoot == null)
            return;

        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null)
            uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        // Ampliar ligeramente la pildora superior derecha para mostrar "OLEADA X/3 · ENEMIGOS: Y"
        Transform pillTr = hudRoot.Find("EnemiesRemainingPill");
        if (pillTr is RectTransform pillRt)
        {
            pillRt.sizeDelta = new Vector2(290f, 38f);
            Text pillTxt = pillRt.GetComponentInChildren<Text>();
            if (pillTxt != null)
                pillTxt.rectTransform.sizeDelta = new Vector2(274f, 30f);
        }

        // Crear Banner de Oleada centrado-superior (aparece 2.8s al arrancar cada oleada)
        Transform oldBanner = hudRoot.Find("WaveBannerPanel");
        if (oldBanner != null)
            Object.DestroyImmediate(oldBanner.gameObject);

        GameObject bannerGo = new GameObject("WaveBannerPanel", typeof(RectTransform), typeof(Image));
        bannerGo.transform.SetParent(hudRoot, false);
        RectTransform bRt = bannerGo.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0.72f);
        bRt.anchorMax = new Vector2(0.5f, 0.72f);
        bRt.pivot = new Vector2(0.5f, 0.5f);
        bRt.anchoredPosition = Vector2.zero;
        bRt.sizeDelta = new Vector2(540f, 92f);

        Image bgImg = bannerGo.GetComponent<Image>();
        bgImg.color = new Color(0.05f, 0.06f, 0.09f, 0.86f);
        bgImg.raycastTarget = false;

        CreateBannerStripe(bRt, "TopGoldLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Color(0.95f, 0.72f, 0.22f, 0.95f));
        CreateBannerStripe(bRt, "BottomCrimsonLine", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Color(0.82f, 0.16f, 0.22f, 0.95f));

        Text titleTxt = CreateBannerText(bRt, "WaveBannerTitle", "OLEADA 1  (1 / 3)", uiFont, 26, FontStyle.Bold,
            new Color(1.00f, 0.86f, 0.36f, 1f), new Vector2(0f, 14f), new Vector2(510f, 36f));

        Text subTxt = CreateBannerText(bRt, "WaveBannerSubtitle", "GUARDIA DE LA CRIPTA", uiFont, 15, FontStyle.Bold,
            new Color(0.88f, 0.90f, 0.94f, 0.95f), new Vector2(0f, -18f), new Vector2(510f, 26f));

        bannerGo.SetActive(false);

        SerializedObject hudSO = new SerializedObject(hud);
        hudSO.FindProperty("waveBannerRoot").objectReferenceValue = bannerGo;
        hudSO.FindProperty("waveBannerTitleText").objectReferenceValue = titleTxt;
        hudSO.FindProperty("waveBannerSubtitleText").objectReferenceValue = subTxt;
        hudSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(hud);
    }

    private static void CreateBannerStripe(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 3f);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private static Text CreateBannerText(RectTransform parent, string name, string content, Font font, int size, FontStyle style, Color col, Vector2 pos, Vector2 sz)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sz;

        Text txt = go.GetComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.color = col;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.raycastTarget = false;

        Shadow sh = go.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);
        return txt;
    }

    private static EnemyStatsSO CreateOrUpdateArcherStats()
    {
        string path = $"{DataEnemyFolder}/EnemyStats_Archer.asset";
        EnemyStatsSO so = AssetDatabase.LoadAssetAtPath<EnemyStatsSO>(path);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<EnemyStatsSO>();
            AssetDatabase.CreateAsset(so, path);
        }

        so.displayName = "ARQUERO ESQUELETO";
        so.modelScale = 0.96f;
        so.maxHealth = 75f;
        so.moveSpeed = 3.25f;
        so.detectionRange = 22f;
        so.loseTargetRange = 36f;
        so.attackRange = 14.5f;
        so.attackDamage = 14f;
        so.telegraphDuration = 0.78f;
        so.recoverDuration = 1.45f;
        so.canUseUnparryableAttack = false;
        so.unparryableChance = 0f;
        so.maxPosture = 100f;
        so.postureDamagePerParry = 100f;

        EditorUtility.SetDirty(so);
        return so;
    }

    private static Dictionary<string, Material> BuildAndLoadMaterials()
    {
        var dict = new Dictionary<string, Material>();

        void AddNew(string name, string hex, float rough = 0.85f, float metal = 0f)
        {
            dict[name] = CreateOrUpdateLitMat(name, hex, metal, Mathf.Clamp01(1f - rough));
        }

        AddNew("Mat_Arc_Wood", "#5D3B22", 0.86f);
        AddNew("Mat_Arc_Leather", "#3A2315", 0.88f);
        AddNew("Mat_Arc_String", "#CFC6B4", 0.82f);
        AddNew("Mat_Arc_Iron", "#6A727D", 0.44f, 0.72f);
        AddNew("Mat_Arc_Fletching", "#B8222B", 0.78f);

        string[] existingEnv =
        {
            "Mat_Env_StoneDark", "Mat_Env_StoneMid", "Mat_Env_StoneLight",
            "Mat_Env_IronDark", "Mat_Env_Bronze", "Mat_Env_BannerCrimson"
        };
        for (int i = 0; i < existingEnv.Length; i++)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>($"{EnvMatFolder}/{existingEnv[i]}.mat");
            if (m != null)
                dict[existingEnv[i]] = m;
        }

        return dict;
    }

    private static Material CreateOrUpdateLitMat(string name, string hex, float metallic, float smoothness)
    {
        string path = $"{EnvMatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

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
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateArrowTrailMaterial()
    {
        string path = $"{VfxMatFolder}/Mat_VFX_ArrowTrail.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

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

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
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

    private static void ConfigureFbxMaterials(string assetPath, Dictionary<string, Material> palette, string[] matNames)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
            return;

        importer.animationType = ModelImporterAnimationType.None;
        importer.bakeAxisConversion = true;

        for (int i = 0; i < matNames.Length; i++)
        {
            if (palette.TryGetValue(matNames[i], out Material mat) && mat != null)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matNames[i]), mat);
        }

        importer.SaveAndReimport();
    }

    private static void AssignClip(SerializedObject so, string propName, string fileName)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{fileName}");
        if (clip != null)
            so.FindProperty(propName).objectReferenceValue = clip;
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == targetName)
                return child;

            Transform found = FindDeepChild(child, targetName);
            if (found != null)
                return found;
        }
        return null;
    }

    private static void DestroyDeepChild(Transform parent, string targetName)
    {
        Transform target = FindDeepChild(parent, targetName);
        if (target != null)
            Object.DestroyImmediate(target.gameObject);
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
