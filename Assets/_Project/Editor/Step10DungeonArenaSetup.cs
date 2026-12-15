using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.AI.Navigation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

public static class Step10DungeonArenaSetup
{
    private const string GymScenePath = "Assets/_Project/Scenes/Gym_Combate.unity";
    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemy_Skeleton.prefab";

    private const string EnvMatFolder = "Assets/_Project/Materials/Environment";
    private const string EnvModelFolder = "Assets/_Project/Models/Environment";
    private const string SparkTexPath = "Assets/_Project/Materials/VFX/Tex_VFX_SparkDot.png";

    private const string WallModelPath = EnvModelFolder + "/Env_DungeonWallSegment.fbx";
    private const string PillarModelPath = EnvModelFolder + "/Env_DungeonPillar.fbx";
    private const string BrazierModelPath = EnvModelFolder + "/Env_DungeonBrazier.fbx";
    private const string ArchGateModelPath = EnvModelFolder + "/Env_DungeonArchGate.fbx";

    [MenuItem("Tools/KatanaDungeon/Construir Arena Mazmorra Low Poly (Paso 10)")]
    public static void BuildDungeonArena()
    {
        EnsureFolder("Assets/_Project/Materials", "Environment");
        EnsureFolder("Assets/_Project", "Prefabs");
        AssetDatabase.Refresh();

        // 1. Crear materiales URP Lit planos para la mazmorra + material de fuego URP
        Dictionary<string, Material> envMats = BuildEnvironmentMaterials();
        Material fireMat = CreateOrUpdateFireMaterial();

        // 2. Remapear materiales en los 4 modelos Low Poly creados en Blender
        string[] propMatNames =
        {
            "Mat_Env_StoneDark", "Mat_Env_StoneMid", "Mat_Env_StoneLight", "Mat_Env_Moss",
            "Mat_Env_IronDark", "Mat_Env_Bronze", "Mat_Env_BannerCrimson", "Mat_Env_Ember"
        };
        ConfigureEnvironmentFbx(WallModelPath, envMats, propMatNames);
        ConfigureEnvironmentFbx(PillarModelPath, envMats, propMatNames);
        ConfigureEnvironmentFbx(BrazierModelPath, envMats, propMatNames);
        ConfigureEnvironmentFbx(ArchGateModelPath, envMats, propMatNames);

        // 3. Guardar escena actual y asegurar Prefab reutilizable de Enemy_Skeleton desde Gym_Combate
        EditorSceneManager.SaveOpenScenes();
        GameObject enemyPrefab = EnsureEnemyPrefabFromGym();
        if (enemyPrefab == null)
        {
            Debug.LogError("[Step10Setup] No se pudo crear/cargar Assets/_Project/Prefabs/Enemy_Skeleton.prefab. Asegurate de tener Enemy_Skeleton configurado en Gym_Combate.");
            return;
        }

        // 4. Clonar Gym_Combate -> Arena_Mazmorra.unity (preservando Player, Katana, Parry, GameFeel y UI)
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) != null)
            AssetDatabase.DeleteAsset(ArenaScenePath);

        if (!AssetDatabase.CopyAsset(GymScenePath, ArenaScenePath))
        {
            Debug.LogError($"[Step10Setup] No se pudo clonar {GymScenePath} hacia {ArenaScenePath}.");
            return;
        }
        AssetDatabase.Refresh();

        var arenaScene = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);

        // 5. Limpiar elementos exclusivos del gym de pruebas (TrainingDummy + enemigo suelto antiguo)
        TrainingDummy dummy = Object.FindAnyObjectByType<TrainingDummy>();
        if (dummy != null)
            Object.DestroyImmediate(dummy.gameObject);

        EnemyAI[] oldEnemies = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
        for (int i = 0; i < oldEnemies.Length; i++)
        {
            if (oldEnemies[i] != null)
                Object.DestroyImmediate(oldEnemies[i].gameObject);
        }

        // 6. Posicionar al jugador en la entrada Sur mirando hacia el centro y el altar Norte
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = new Vector3(0f, 0.05f, -10.4f);
            player.transform.rotation = Quaternion.identity;
            if (cc != null) cc.enabled = true;
            EditorUtility.SetDirty(player.transform);
        }

        // 7. Reconstruir Entorno como Arena de Mazmorra Low Poly completa (28x28 m)
        NavMeshSurface navSurface = RebuildDungeonEnvironment(envMats, fireMat);

        // 8. Iluminacion atmosferica de cripta / luz de luna + niebla sutil
        ConfigureDungeonLighting();

        // 9. Instanciar encuentro completo de 3 enemigos (Vanguardia, Flanco y Campeon en el Altar Norte)
        SpawnDungeonEncounter(enemyPrefab);

        // 10. Registrar Arena_Mazmorra como Escena 0 en Build Settings (lista para el .exe del Paso 11!)
        ConfigureBuildSettingsForVerticalSlice();

        EditorSceneManager.MarkSceneDirty(arenaScene);
        EditorSceneManager.SaveScene(arenaScene);

        // 11. Hornear el NavMesh persistente automaticamente sobre la nueva mazmorra
        if (navSurface != null)
        {
            NavMeshAssetManager.instance.StartBakingSurfaces(new Object[] { navSurface });
        }

        Debug.Log(
            "[Step10Setup] ¡Arena_Mazmorra.unity construida con exito! " +
            "Props Low Poly, 6 braseros con fuego/luz parpadeante, iluminacion de mazmorra, " +
            "3 enemigos (Vanguardia, Flanco y Campeon) y NavMesh en horneado automatico. " +
            "Espera 1-2 s a que aparezca el NavMesh azul, pulsa Ctrl+S para guardar y dale a Play!"
        );
    }

    private static GameObject EnsureEnemyPrefabFromGym()
    {
        GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        if (existingPrefab != null)
            return existingPrefab;

        string activePath = EditorSceneManager.GetActiveScene().path;
        if (activePath != GymScenePath)
            EditorSceneManager.OpenScene(GymScenePath, OpenSceneMode.Single);

        EnemyAI enemy = Object.FindAnyObjectByType<EnemyAI>();
        if (enemy == null)
            return null;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(enemy.gameObject, EnemyPrefabPath);
        AssetDatabase.SaveAssets();
        return saved;
    }

    private static NavMeshSurface RebuildDungeonEnvironment(Dictionary<string, Material> mats, Material fireMat)
    {
        GameObject oldEnv = GameObject.Find("Entorno");
        if (oldEnv != null)
            Object.DestroyImmediate(oldEnv);

        GameObject envRoot = new GameObject("Entorno");
        envRoot.transform.position = Vector3.zero;
        envRoot.transform.rotation = Quaternion.identity;

        GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallModelPath);
        GameObject pillarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PillarModelPath);
        GameObject brazierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrazierModelPath);
        GameObject archPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArchGateModelPath);

        // --- A) SUELO PRINCIPAL Y DETALLES DE LOSA ---
        CreateStaticBlock(envRoot.transform, "Suelo_Mazmorra", new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f), mats["Mat_Env_FloorDark"], withCollider: true);

        // Anillo central de duelo (decorativo al ras del suelo, sin collider para no tropezar)
        CreateStaticBlock(envRoot.transform, "Anillo_Duelo_Borde", new Vector3(0f, 0.008f, 0f), new Vector3(9.4f, 0.02f, 9.4f), mats["Mat_Env_FloorTrim"], withCollider: false);
        CreateStaticBlock(envRoot.transform, "Anillo_Duelo_Centro", new Vector3(0f, 0.016f, 0f), new Vector3(8.2f, 0.02f, 8.2f), mats["Mat_Env_CenterRing"], withCollider: false);
        // Alfombra de piedra Norte-Sur hacia el altar
        CreateStaticBlock(envRoot.transform, "Pasillo_Piedra", new Vector3(0f, 0.010f, -2.5f), new Vector3(3.6f, 0.02f, 21.0f), mats["Mat_Env_FloorTrim"], withCollider: false);

        // --- B) ALTAR ELEVADO NORTE + RAMPA ANCHA CAMINABLE ---
        CreateStaticBlock(envRoot.transform, "Altar_Norte", new Vector3(0f, 0.5f, 10.6f), new Vector3(11.6f, 1.0f, 6.2f), mats["Mat_Env_StoneDark"], withCollider: true);
        CreateStaticBlock(envRoot.transform, "Altar_Norte_Losa", new Vector3(0f, 1.012f, 10.6f), new Vector3(10.6f, 0.03f, 5.2f), mats["Mat_Env_CenterRing"], withCollider: false);

        // Rampa suave (pendiente ~15.5°, totalmente navegable para Player y NavMeshAgent)
        GameObject ramp = CreateStaticBlock(envRoot.transform, "Rampa_Altar", new Vector3(0f, 0.25f, 5.85f), new Vector3(4.8f, 0.5f, 3.85f), mats["Mat_Env_StoneMid"], withCollider: true);
        ramp.transform.localRotation = Quaternion.Euler(-15.5f, 0f, 0f);

        // Molduras laterales flanqueando la rampa
        CreateStaticBlock(envRoot.transform, "Baranda_Rampa_Oeste", new Vector3(-2.65f, 0.45f, 6.0f), new Vector3(0.55f, 0.9f, 3.4f), mats["Mat_Env_StoneDark"], withCollider: true);
        CreateStaticBlock(envRoot.transform, "Baranda_Rampa_Este", new Vector3(2.65f, 0.45f, 6.0f), new Vector3(0.55f, 0.9f, 3.4f), mats["Mat_Env_StoneDark"], withCollider: true);

        // --- C) PERIMETRO DE MURALLAS Y PORTALES MONUMENTALES (28x28 m) ---
        Transform wallsGroup = new GameObject("Murallas_y_Portales").transform;
        wallsGroup.SetParent(envRoot.transform, false);

        // Portal Norte (detras del Altar) mirando hacia el Sur (-Z, hacia adentro de la arena!)
        SpawnProp(archPrefab, wallsGroup, "Portal_Norte", new Vector3(0f, 0f, 14.1f), 180f, new Vector3(6.6f, 6f, 1.8f));
        // Portal Sur (entrada detras del jugador) mirando hacia el Norte (+Z, hacia adentro de la arena!)
        SpawnProp(archPrefab, wallsGroup, "Portal_Sur", new Vector3(0f, 0f, -14.1f), 0f, new Vector3(6.6f, 6f, 1.8f));

        // Tramos Norte y Sur flanqueando los portales (contrafuertes mirando hacia adentro)
        float[] nsOffsets = { -12.0f, -6.0f, 6.0f, 12.0f };
        for (int i = 0; i < nsOffsets.Length; i++)
        {
            SpawnProp(wallPrefab, wallsGroup, $"Muro_Norte_{i + 1}", new Vector3(nsOffsets[i], 0f, 14.3f), 180f, new Vector3(6.0f, 5f, 1.3f));
            SpawnProp(wallPrefab, wallsGroup, $"Muro_Sur_{i + 1}", new Vector3(nsOffsets[i], 0f, -14.3f), 0f, new Vector3(6.0f, 5f, 1.3f));
        }

        // Tramos Este y Oeste completos (contrafuertes mirando hacia adentro)
        float[] ewOffsets = { -12.0f, -6.0f, 0.0f, 6.0f, 12.0f };
        for (int i = 0; i < ewOffsets.Length; i++)
        {
            SpawnProp(wallPrefab, wallsGroup, $"Muro_Este_{i + 1}", new Vector3(14.3f, 0f, ewOffsets[i]), -90f, new Vector3(6.0f, 5f, 1.3f));
            SpawnProp(wallPrefab, wallsGroup, $"Muro_Oeste_{i + 1}", new Vector3(-14.3f, 0f, ewOffsets[i]), 90f, new Vector3(6.0f, 5f, 1.3f));
        }

        // 4 torres de esquina solidas para cerrar las esquinas con estetica de fortaleza
        Vector3[] corners =
        {
            new Vector3(-14.3f, 2.75f, 14.3f),
            new Vector3(14.3f, 2.75f, 14.3f),
            new Vector3(-14.3f, 2.75f, -14.3f),
            new Vector3(14.3f, 2.75f, -14.3f)
        };
        for (int i = 0; i < corners.Length; i++)
        {
            CreateStaticBlock(wallsGroup, $"Torre_Esquina_{i + 1}", corners[i], new Vector3(2.4f, 5.5f, 2.4f), mats["Mat_Env_StoneDark"], withCollider: true);
        }

        // --- D) 4 PILARES ESTRATEGICOS DE COMBATE ---
        Transform pillarsGroup = new GameObject("Pilares").transform;
        pillarsGroup.SetParent(envRoot.transform, false);

        Vector3[] pillarPositions =
        {
            new Vector3(-7.0f, 0f, -5.2f),
            new Vector3(7.0f, 0f, -5.2f),
            new Vector3(-7.0f, 0f, 4.6f),
            new Vector3(7.0f, 0f, 4.6f),
        };
        for (int i = 0; i < pillarPositions.Length; i++)
        {
            SpawnProp(pillarPrefab, pillarsGroup, $"Pilar_{i + 1}", pillarPositions[i], i * 90f, new Vector3(1.55f, 5.2f, 1.55f));
        }

        // --- E) 6 BRASEROS ENCENDIDOS (LUZ PARPADEANTE + PARTICULAS DE FUEGO URP) ---
        Transform braziersGroup = new GameObject("Braseros").transform;
        braziersGroup.SetParent(envRoot.transform, false);

        Vector3[] brazierPositions =
        {
            new Vector3(-3.8f, 0f, -11.4f),
            new Vector3(3.8f, 0f, -11.4f),
            new Vector3(-10.2f, 0f, -0.3f),
            new Vector3(10.2f, 0f, -0.3f),
            new Vector3(-4.4f, 1.0f, 8.6f),
            new Vector3(4.4f, 1.0f, 8.6f),
        };
        for (int i = 0; i < brazierPositions.Length; i++)
        {
            GameObject bGo = SpawnProp(brazierPrefab, braziersGroup, $"Brasero_{i + 1}", brazierPositions[i], i * 45f, new Vector3(1.1f, 1.28f, 1.1f));
            if (bGo != null)
            {
                AddBrazierFireAndLight(bGo.transform, fireMat);
            }
        }

        // --- F) NAVMESH SURFACE SOBRE ENTORNO ---
        NavMeshSurface surface = envRoot.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        EditorUtility.SetDirty(surface);

        return surface;
    }

    private static void SpawnDungeonEncounter(GameObject enemyPrefab)
    {
        Transform enemiesGroup = new GameObject("Enemigos_Mazmorra").transform;

        // 1. Vanguardia: duelo 1v1 inicial en el centro de la arena
        SpawnConfiguredEnemy(
            enemyPrefab, enemiesGroup, "Enemy_Skeleton_Vanguard",
            pos: new Vector3(0f, 0.05f, 1.8f), yRot: 180f,
            scale: 1.0f, maxHp: 100f, moveSpeed: 3.6f, detectRange: 13.5f, damage: 18f, telegraph: 0.55f
        );

        // 2. Flanco: espera en el ala Este hasta que avanzas al centro
        SpawnConfiguredEnemy(
            enemyPrefab, enemiesGroup, "Enemy_Skeleton_Flanker",
            pos: new Vector3(6.8f, 0.05f, 7.6f), yRot: 215f,
            scale: 1.0f, maxHp: 100f, moveSpeed: 3.9f, detectRange: 11.0f, damage: 18f, telegraph: 0.52f
        );

        // 3. Campeon Esqueleto: guardian del Altar Norte (mas grande, 160 HP, golpe pesado)
        SpawnConfiguredEnemy(
            enemyPrefab, enemiesGroup, "Enemy_Skeleton_Champion",
            pos: new Vector3(-0.3f, 1.05f, 10.6f), yRot: 180f,
            scale: 1.18f, maxHp: 160f, moveSpeed: 3.4f, detectRange: 11.5f, damage: 24f, telegraph: 0.62f
        );
    }

    private static void SpawnConfiguredEnemy(
        GameObject prefab, Transform parent, string name,
        Vector3 pos, float yRot, float scale,
        float maxHp, float moveSpeed, float detectRange, float damage, float telegraph)
    {
        GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (go == null)
            return;

        go.name = name;
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yRot, 0f);
        go.transform.localScale = Vector3.one * scale;

        EnemyHealth eh = go.GetComponent<EnemyHealth>();
        if (eh != null)
        {
            SerializedObject ehSO = new SerializedObject(eh);
            ehSO.FindProperty("maxHealth").floatValue = maxHp;
            ehSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(eh);
        }

        EnemyAI ai = go.GetComponent<EnemyAI>();
        if (ai != null)
        {
            SerializedObject aiSO = new SerializedObject(ai);
            aiSO.FindProperty("detectionRange").floatValue = detectRange;
            aiSO.FindProperty("loseTargetRange").floatValue = Mathf.Max(22f, detectRange + 8f);
            aiSO.FindProperty("moveSpeed").floatValue = moveSpeed;
            aiSO.FindProperty("attackDamage").floatValue = damage;
            aiSO.FindProperty("telegraphDuration").floatValue = telegraph;
            aiSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(ai);
        }

        NavMeshAgent agent = go.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.speed = moveSpeed;
            EditorUtility.SetDirty(agent);
        }
    }

    private static void ConfigureDungeonLighting()
    {
        // Luz direccional fria de luna / tragaluz de mazmorra para contrastar con los braseros calidos
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        Light dirLight = null;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].type == LightType.Directional)
            {
                dirLight = lights[i];
                break;
            }
        }

        if (dirLight != null)
        {
            dirLight.color = new Color(0.60f, 0.72f, 0.94f);
            dirLight.intensity = 1.05f;
            dirLight.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            dirLight.shadows = LightShadows.Soft;
            EditorUtility.SetDirty(dirLight);
        }

        // Ambiente trilight oscuro y atmosferico + niebla sutil de mazmorra
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.20f, 0.26f, 0.38f);
        RenderSettings.ambientEquatorColor = new Color(0.14f, 0.17f, 0.25f);
        RenderSettings.ambientGroundColor = new Color(0.08f, 0.10f, 0.14f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.08f, 0.10f, 0.15f);
        RenderSettings.fogDensity = 0.014f;

        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(0.07f, 0.09f, 0.14f);
            EditorUtility.SetDirty(Camera.main);
        }
    }

    private static void AddBrazierFireAndLight(Transform brazierTransform, Material fireMat)
    {
        // Luz calida parpadeante
        GameObject lightGo = new GameObject("BrazierLight");
        lightGo.transform.SetParent(brazierTransform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);

        Light pt = lightGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1.0f, 0.56f, 0.18f);
        pt.intensity = 9.0f;
        pt.range = 13.5f;
        pt.shadows = LightShadows.None; // Sin sombras en luces puntuales para mantener 120+ FPS estables

        lightGo.AddComponent<TorchLightFlicker>();

        // Particulas de llama y brasas subiendo
        GameObject flameGo = new GameObject("BrazierFlameVFX");
        flameGo.transform.SetParent(brazierTransform, false);
        flameGo.transform.localPosition = new Vector3(0f, 1.24f, 0f);

        ParticleSystem ps = flameGo.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.85f, 0.25f, 0.95f),
            new Color(1.0f, 0.36f, 0.06f, 0.95f)
        );
        main.gravityModifier = -0.25f; // Sube con el calor
        main.maxParticles = 32;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 16f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.22f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.92f, 0.42f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.40f, 0.06f), 0.55f),
                new GradientColorKey(new Color(0.35f, 0.08f, 0.04f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0.0f),
                new GradientAlphaKey(0.75f, 0.6f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        ParticleSystem.SizeOverLifetimeModule sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.65f),
            new Keyframe(0.25f, 1.0f),
            new Keyframe(1f, 0.0f)
        ));

        ParticleSystemRenderer rend = flameGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            if (fireMat != null)
                rend.sharedMaterial = fireMat;
        }
    }

    private static GameObject SpawnProp(GameObject prefab, Transform parent, string name, Vector3 pos, float yRot, Vector3 colliderSize)
    {
        GameObject go;
        if (prefab != null)
        {
            go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
        }

        if (go == null)
            return null;

        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        go.transform.localScale = Vector3.one;

        if (colliderSize.sqrMagnitude > 0.001f)
        {
            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box == null)
                box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
            box.size = colliderSize;
        }

        return go;
    }

    private static GameObject CreateStaticBlock(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool withCollider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;

        Renderer r = go.GetComponent<Renderer>();
        if (r != null && mat != null)
            r.sharedMaterial = mat;

        if (!withCollider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
                Object.DestroyImmediate(c);
        }

        return go;
    }

    private static Dictionary<string, Material> BuildEnvironmentMaterials()
    {
        var dict = new Dictionary<string, Material>();

        void Add(string name, string hex, float rough = 0.88f, float metal = 0f, string emissiveHex = null, float emIntensity = 0f)
        {
            dict[name] = CreateOrUpdateLitMaterial(name, hex, metal, Mathf.Clamp01(1f - rough), emissiveHex, emIntensity);
        }

        Add("Mat_Env_StoneDark", "#363C46", 0.90f);
        Add("Mat_Env_StoneMid", "#4D5563", 0.88f);
        Add("Mat_Env_StoneLight", "#677080", 0.84f);
        Add("Mat_Env_Moss", "#3B4F3B", 0.92f);
        Add("Mat_Env_IronDark", "#2A2E35", 0.52f, 0.68f);
        Add("Mat_Env_Bronze", "#9E7838", 0.38f, 0.65f);
        Add("Mat_Env_BannerCrimson", "#7E1B22", 0.86f);
        Add("Mat_Env_Ember", "#FF6B1A", 0.40f, 0f, "#FF5E14", 3.2f);

        Add("Mat_Env_FloorDark", "#262B35", 0.92f);
        Add("Mat_Env_FloorTrim", "#3B4251", 0.88f);
        Add("Mat_Env_CenterRing", "#4A2E35", 0.86f);

        return dict;
    }

    private static Material CreateOrUpdateLitMaterial(string name, string hex, float metallic, float smoothness, string emissiveHex, float emIntensity)
    {
        string path = $"{EnvMatFolder}/{name}.mat";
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
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (!string.IsNullOrEmpty(emissiveHex) && ColorUtility.TryParseHtmlString(emissiveHex, out Color emCol))
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", emCol * emIntensity);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateFireMaterial()
    {
        string path = $"{EnvMatFolder}/Mat_VFX_BrazierFire.mat";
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

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive glow sobre la mazmorra oscura!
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

    private static void ConfigureEnvironmentFbx(string assetPath, Dictionary<string, Material> palette, string[] matNames)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Step10Setup] No se encontro FBX de entorno: {assetPath}");
            return;
        }

        importer.animationType = ModelImporterAnimationType.None;
        importer.bakeAxisConversion = true;

        foreach (string matName in matNames)
        {
            if (palette.TryGetValue(matName, out Material mat) && mat != null)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
            }
        }

        importer.SaveAndReimport();
    }

    private static void ConfigureBuildSettingsForVerticalSlice()
    {
        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(ArenaScenePath, true)
        };

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GymScenePath) != null)
        {
            scenes.Add(new EditorBuildSettingsScene(GymScenePath, true));
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
