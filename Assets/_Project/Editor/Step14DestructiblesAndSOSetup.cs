using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Step14DestructiblesAndSOSetup
{
    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string EnvMatFolder = "Assets/_Project/Materials/Environment";
    private const string EnvModelFolder = "Assets/_Project/Models/Environment";
    private const string AudioFolder = "Assets/_Project/Audio";
    private const string DataEnemyFolder = "Assets/_Project/Data/Enemies";
    private const string PrefabsFolder = "Assets/_Project/Prefabs";

    private const string BarrelModelPath = EnvModelFolder + "/Prop_WoodenBarrel.fbx";
    private const string UrnModelPath = EnvModelFolder + "/Prop_ClayUrn.fbx";
    private const string PickupModelPath = EnvModelFolder + "/Prop_HealPickup.fbx";

    private const string BarrelPrefabPath = PrefabsFolder + "/Prop_WoodenBarrel.prefab";
    private const string UrnPrefabPath = PrefabsFolder + "/Prop_ClayUrn.prefab";
    private const string PickupPrefabPath = PrefabsFolder + "/Pickup_HealFlask.prefab";

    [MenuItem("Tools/KatanaDungeon/Configurar v0.2 Bloque 3 (Destructibles y ScriptableObjects)")]
    public static void SetupV02Block3()
    {
        EnsureFolder("Assets/_Project", "Data");
        EnsureFolder("Assets/_Project/Data", "Enemies");
        EnsureFolder("Assets/_Project", "Prefabs");
        EnsureFolder("Assets/_Project/Materials", "Environment");
        AssetDatabase.Refresh();

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) == null)
        {
            Debug.LogError($"[v0.2 Bloque 3] No se encontro {ArenaScenePath}. Ejecuta primero el Paso 10.");
            return;
        }

        // 1. Crear materiales URP Lit planos y remapear en Barril, Vasija y Frasco Pickup
        Dictionary<string, Material> mats = BuildPropMaterials();
        string[] matNames =
        {
            "Mat_Prop_WoodLight", "Mat_Prop_WoodDark", "Mat_Prop_IronBand",
            "Mat_Prop_ClayBase", "Mat_Prop_ClayDark", "Mat_Prop_TrimCrimson",
            "Mat_Prop_TrimGold", "Mat_Prop_EmeraldGlow", "Mat_Prop_Cork"
        };
        ConfigurePropFbx(BarrelModelPath, mats, matNames);
        ConfigurePropFbx(UrnModelPath, mats, matNames);
        ConfigurePropFbx(PickupModelPath, mats, matNames);

        // 2. Crear los 3 ScriptableObjects de arquetipos de enemigo (Assets/_Project/Data/Enemies/)
        EnemyStatsSO vanguardSO = CreateOrUpdateEnemyStats(
            "EnemyStats_Vanguard", "GUERRERO ESQUELETO", scale: 1.0f,
            maxHp: 100f, speed: 3.6f, detect: 13.5f, dmg: 18f, telegraph: 0.55f,
            unparryable: false, unpChance: 0f, unpTele: 0.80f,
            posturePerParry: 100f, posturePerHit: 15f
        );

        EnemyStatsSO flankerSO = CreateOrUpdateEnemyStats(
            "EnemyStats_Flanker", "ESQUELETO ACECHADOR", scale: 1.0f,
            maxHp: 100f, speed: 3.9f, detect: 11.0f, dmg: 18f, telegraph: 0.52f,
            unparryable: true, unpChance: 0.28f, unpTele: 0.80f,
            posturePerParry: 100f, posturePerHit: 15f
        );

        EnemyStatsSO championSO = CreateOrUpdateEnemyStats(
            "EnemyStats_Champion", "CAMPEON ESQUELETO", scale: 1.18f,
            maxHp: 160f, speed: 3.4f, detect: 11.5f, dmg: 24f, telegraph: 0.62f,
            unparryable: true, unpChance: 0.45f, unpTele: 0.85f,
            posturePerParry: 50f, posturePerHit: 12f
        );

        // 3. Crear Prefabs reutilizables (Pickup_HealFlask, Prop_WoodenBarrel, Prop_ClayUrn)
        GameObject pickupPrefab = BuildHealPickupPrefab();
        GameObject barrelPrefab = BuildDestructiblePrefab(
            BarrelModelPath, BarrelPrefabPath, "Prop_WoodenBarrel",
            DestructibleMaterialType.Wood, new Vector3(0.76f, 0.94f, 0.76f),
            mats["Mat_Prop_WoodLight"], mats["Mat_Prop_WoodDark"], pickupPrefab
        );
        GameObject urnPrefab = BuildDestructiblePrefab(
            UrnModelPath, UrnPrefabPath, "Prop_ClayUrn",
            DestructibleMaterialType.Ceramic, new Vector3(0.64f, 0.86f, 0.64f),
            mats["Mat_Prop_ClayBase"], mats["Mat_Prop_TrimCrimson"], pickupPrefab
        );

        // 4. Abrir Arena_Mazmorra y conectar ScriptableObjects + colocar Props Destructibles + nuevos SFX
        EditorSceneManager.SaveOpenScenes();
        var arenaScene = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);

        int linkedEnemies = AssignStatsToArenaEnemies(vanguardSO, flankerSO, championSO);
        int placedProps = PlaceDestructiblesInArena(barrelPrefab, urnPrefab);
        WireNewAudioClips();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(arenaScene);
        EditorSceneManager.SaveScene(arenaScene);

        Debug.Log(
            $"[v0.2 Bloque 3] ¡Listo! {linkedEnemies} enemigos conectados a ScriptableObjects (Assets/_Project/Data/Enemies/), " +
            $"{placedProps} barriles/vasijas destructibles colocados en Arena_Mazmorra (3 esconden recargas de Frasco [E]) " +
            "y 3 nuevos SFX de rotura/recogida activos. ¡Dale a Play y prueba a cortar barriles y vasijas con tu katana!"
        );
    }

    private static int AssignStatsToArenaEnemies(EnemyStatsSO vanguard, EnemyStatsSO flanker, EnemyStatsSO champion)
    {
        EnemyAI[] enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
        int count = 0;

        foreach (EnemyAI ai in enemies)
        {
            EnemyStatsSO chosen = vanguard;
            if (ai.name.Contains("Champion") || ai.name.Contains("Campeon"))
                chosen = champion;
            else if (ai.name.Contains("Flanker"))
                chosen = flanker;

            SerializedObject aiSO = new SerializedObject(ai);
            aiSO.FindProperty("statsProfile").objectReferenceValue = chosen;
            aiSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(ai);

            EnemyHealth eh = ai.GetComponent<EnemyHealth>();
            if (eh != null)
            {
                SerializedObject ehSO = new SerializedObject(eh);
                ehSO.FindProperty("statsProfile").objectReferenceValue = chosen;
                ehSO.ApplyModifiedProperties();
                EditorUtility.SetDirty(eh);
            }

            count++;
        }

        return count;
    }

    private static int PlaceDestructiblesInArena(GameObject barrelPrefab, GameObject urnPrefab)
    {
        GameObject oldGroup = GameObject.Find("Props_Destructibles");
        if (oldGroup != null)
            Object.DestroyImmediate(oldGroup);

        // Ubicados fuera de Entorno para que al romperse nunca dejen agujeros permanentes en el NavMesh estatico
        Transform group = new GameObject("Props_Destructibles").transform;

        var placements = new (bool isBarrel, Vector3 pos, float rotY, bool dropsFlask)[]
        {
            // Entrada Sur (grupos laterales)
            (true,  new Vector3(-5.6f, 0f, -11.4f),  15f, false),
            (false, new Vector3(-6.4f, 0f, -10.7f),  40f, false),
            (true,  new Vector3( 5.6f, 0f, -11.4f), -20f, false),

            // Junto a los Pilares Sur (esconde 1 Frasco en el pilar Oeste!)
            (true,  new Vector3(-8.2f, 0f, -5.6f),   10f, true),
            (false, new Vector3(-8.3f, 0f, -4.6f),   65f, false),
            (false, new Vector3( 8.2f, 0f, -5.4f),  -35f, false),

            // Junto a los Pilares Norte (esconde 1 Frasco en la vasija Este!)
            (true,  new Vector3(-8.2f, 0f,  4.8f),   25f, false),
            (false, new Vector3( 8.2f, 0f,  4.8f),  -15f, true),

            // Esquinas junto a la subida del Altar Norte (esconde 1 Frasco extra para el Campeon!)
            (false, new Vector3(-3.6f, 0f,  7.0f),   30f, true),
            (true,  new Vector3( 3.7f, 0f,  7.0f),  -25f, false),
        };

        int count = 0;
        for (int i = 0; i < placements.Length; i++)
        {
            var p = placements[i];
            GameObject prefab = p.isBarrel ? barrelPrefab : urnPrefab;
            if (prefab == null)
                continue;

            GameObject go = PrefabUtility.InstantiatePrefab(prefab, group) as GameObject;
            if (go == null)
                continue;

            go.name = $"{(p.isBarrel ? "Barril" : "Vasija")}_{i + 1:00}{(p.dropsFlask ? "_ConFrasco" : "")}";
            go.transform.position = p.pos;
            go.transform.rotation = Quaternion.Euler(0f, p.rotY, 0f);

            DestructibleProp dp = go.GetComponent<DestructibleProp>();
            if (dp != null)
            {
                SerializedObject so = new SerializedObject(dp);
                so.FindProperty("dropHealPickup").boolValue = p.dropsFlask;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(dp);
            }

            count++;
        }

        return count;
    }

    private static void WireNewAudioClips()
    {
        CombatAudioController audio = Object.FindAnyObjectByType<CombatAudioController>();
        if (audio == null)
            return;

        SerializedObject so = new SerializedObject(audio);
        AssignClip(so, "woodBreakClip", "sfx_wood_break.wav");
        AssignClip(so, "ceramicBreakClip", "sfx_ceramic_break.wav");
        AssignClip(so, "flaskPickupClip", "sfx_flask_pickup.wav");
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);
    }

    private static GameObject BuildHealPickupPrefab()
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PickupModelPath);
        if (modelAsset == null)
            return null;

        GameObject tempRoot = new GameObject("Pickup_HealFlask");
        GameObject visual = PrefabUtility.InstantiatePrefab(modelAsset, tempRoot.transform) as GameObject;
        if (visual != null)
        {
            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localScale = Vector3.one * 1.15f;
        }

        SphereCollider col = tempRoot.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 1.10f;

        tempRoot.AddComponent<HealFlaskPickup>();

        // Sutil luz esmeralda para que el frasco destaque en la mazmorra al caer de un barril
        GameObject lGo = new GameObject("PickupGlowLight");
        lGo.transform.SetParent(tempRoot.transform, false);
        Light pt = lGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(0.24f, 0.96f, 0.56f);
        pt.intensity = 3.2f;
        pt.range = 4.2f;
        pt.shadows = LightShadows.None;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, PickupPrefabPath);
        Object.DestroyImmediate(tempRoot);
        return saved;
    }

    private static GameObject BuildDestructiblePrefab(
        string modelPath, string prefabPath, string prefabName,
        DestructibleMaterialType matType, Vector3 colliderSize,
        Material debrisMatA, Material debrisMatB, GameObject pickupPrefab)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (modelAsset == null)
            return null;

        GameObject tempRoot = new GameObject(prefabName);
        GameObject visual = PrefabUtility.InstantiatePrefab(modelAsset, tempRoot.transform) as GameObject;
        if (visual != null)
        {
            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
        }

        BoxCollider box = tempRoot.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
        box.size = colliderSize;

        DestructibleProp dp = tempRoot.AddComponent<DestructibleProp>();
        SerializedObject so = new SerializedObject(dp);
        so.FindProperty("materialType").enumValueIndex = (int)matType;
        so.FindProperty("maxHealth").floatValue = 15f;
        so.FindProperty("debrisMaterialPrimary").objectReferenceValue = debrisMatA;
        so.FindProperty("debrisMaterialSecondary").objectReferenceValue = debrisMatB;
        so.FindProperty("healPickupPrefab").objectReferenceValue = pickupPrefab;
        so.ApplyModifiedProperties();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
        Object.DestroyImmediate(tempRoot);
        return saved;
    }

    private static EnemyStatsSO CreateOrUpdateEnemyStats(
        string assetName, string displayName, float scale,
        float maxHp, float speed, float detect, float dmg, float telegraph,
        bool unparryable, float unpChance, float unpTele,
        float posturePerParry, float posturePerHit)
    {
        string path = $"{DataEnemyFolder}/{assetName}.asset";
        EnemyStatsSO so = AssetDatabase.LoadAssetAtPath<EnemyStatsSO>(path);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<EnemyStatsSO>();
            AssetDatabase.CreateAsset(so, path);
        }

        so.displayName = displayName;
        so.modelScale = scale;
        so.maxHealth = maxHp;
        so.moveSpeed = speed;
        so.detectionRange = detect;
        so.loseTargetRange = Mathf.Max(22f, detect + 8f);
        so.attackRange = 2.15f;
        so.attackDamage = dmg;
        so.telegraphDuration = telegraph;
        so.recoverDuration = 0.85f;
        so.canUseUnparryableAttack = unparryable;
        so.unparryableChance = unpChance;
        so.unparryableTelegraphDuration = unpTele;
        so.unparryableDamageMultiplier = 1.45f;
        so.maxPosture = 100f;
        so.postureDamagePerParry = posturePerParry;
        so.postureDamagePerHit = posturePerHit;
        so.postureRegenDelay = 3.5f;
        so.postureRegenRate = 10f;

        EditorUtility.SetDirty(so);
        return so;
    }

    private static Dictionary<string, Material> BuildPropMaterials()
    {
        var dict = new Dictionary<string, Material>();

        void Add(string name, string hex, float rough = 0.85f, float metal = 0f, string emissiveHex = null, float emInt = 0f)
        {
            dict[name] = CreateOrUpdateLitMat(name, hex, metal, Mathf.Clamp01(1f - rough), emissiveHex, emInt);
        }

        Add("Mat_Prop_WoodLight", "#7C5232", 0.86f);
        Add("Mat_Prop_WoodDark", "#54341E", 0.88f);
        Add("Mat_Prop_IronBand", "#333842", 0.50f, 0.68f);
        Add("Mat_Prop_ClayBase", "#9C5A3C", 0.82f);
        Add("Mat_Prop_ClayDark", "#6E3B26", 0.86f);
        Add("Mat_Prop_TrimCrimson", "#8E1D24", 0.78f);
        Add("Mat_Prop_TrimGold", "#C99A3B", 0.38f, 0.65f);
        Add("Mat_Prop_EmeraldGlow", "#2EE88A", 0.22f, 0.05f, "#24E07C", 2.8f);
        Add("Mat_Prop_Cork", "#9A6B40", 0.90f);

        return dict;
    }

    private static Material CreateOrUpdateLitMat(string name, string hex, float metallic, float smoothness, string emissiveHex, float emInt)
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

        if (!string.IsNullOrEmpty(emissiveHex) && ColorUtility.TryParseHtmlString(emissiveHex, out Color em))
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", em * emInt);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ConfigurePropFbx(string assetPath, Dictionary<string, Material> palette, string[] matNames)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
            return;

        importer.animationType = ModelImporterAnimationType.None;
        importer.bakeAxisConversion = true;

        foreach (string matName in matNames)
        {
            if (palette.TryGetValue(matName, out Material mat) && mat != null)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
        }

        importer.SaveAndReimport();
    }

    private static void AssignClip(SerializedObject so, string propName, string fileName)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{fileName}");
        if (clip != null)
            so.FindProperty(propName).objectReferenceValue = clip;
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
