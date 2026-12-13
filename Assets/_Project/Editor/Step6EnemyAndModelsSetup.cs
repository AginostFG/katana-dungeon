using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class Step6EnemyAndModelsSetup
{
    private const string PlayerRiggedPath = "Assets/_Project/Models/Player/Player_Hero_Rigged.fbx";
    private const string EnemyRiggedPath = "Assets/_Project/Models/Player/Enemy_Skeleton_Rigged.fbx";
    private const string KatanaModelPath = "Assets/_Project/Models/Katana_Hero.fbx";
    private const string EnemySwordModelPath = "Assets/_Project/Models/Enemy_Sword_Worn.fbx";
    private const string EnemyShieldModelPath = "Assets/_Project/Models/Enemy_Shield_Worn.fbx";

    private const string PlayerAnimatorPath = "Assets/_Project/Animations/Player/AC_Player.controller";
    private const string EnemyAnimatorPath = "Assets/_Project/Animations/Enemy/AC_Enemy.controller";

    private const string EnemyIdlePath = "Assets/_Project/Animations/Enemy/Enemy_SkeletonWarrior@Sword And Shield Idle.fbx";
    private const string EnemyRunPath = "Assets/_Project/Animations/Enemy/Enemy_SkeletonWarrior@Sword And Shield Run.fbx";
    private const string EnemySlashPath = "Assets/_Project/Animations/Enemy/Enemy_SkeletonWarrior@Sword And Shield Slash.fbx";
    private const string EnemyImpactPath = "Assets/_Project/Animations/Enemy/Enemy_SkeletonWarrior@Sword And Shield Impact.fbx";
    private const string EnemyDeathPath = "Assets/_Project/Animations/Enemy/Enemy_SkeletonWarrior@Sword And Shield Death.fbx";

    private const string CharMatFolder = "Assets/_Project/Materials/Characters";

    [MenuItem("Tools/KatanaDungeon/Configurar Modelos Propios + Paso 6 (Enemigo IA)")]
    public static void ConfigureModelsAndStep6()
    {
        // 1. Crear materiales planos URP Lit con la paleta exacta de Blender
        EnsureFolder("Assets/_Project/Materials", "Characters");
        Dictionary<string, Material> palette = BuildCharacterMaterials();
        Material telegraphMat = CreateOrUpdateMaterial(
            "Mat_TelegraphWarning", "#FF4B14", metallic: 0f, smoothness: 0.35f, emissiveHex: "#FF5511"
        );

        // 2. Configurar Rig Humanoid + remapear colores exactos en Player, Katana y Enemy
        ConfigureCharacterFbx(PlayerRiggedPath, palette, new[]
        {
            "Mat_Skin", "Mat_Crimson", "Mat_CrimsonDark", "Mat_NavyDark", "Mat_Charcoal",
            "Mat_MetalLight", "Mat_Bandage", "Mat_Gold", "Mat_Hair", "Mat_EyeWhite", "Mat_EyePupil"
        });

        ConfigurePropMaterials(KatanaModelPath, palette, new[]
        {
            "Mat_Katana_Charcoal", "Mat_Katana_Crimson", "Mat_Katana_CrimsonDark",
            "Mat_Katana_Gold", "Mat_Katana_BladeSteel", "Mat_Katana_BladeEdge"
        });

        ConfigureCharacterFbx(EnemyRiggedPath, palette, new[]
        {
            "Mat_Skel_Bone", "Mat_Skel_BoneShade", "Mat_Skel_Socket", "Mat_Skel_EyeWhite",
            "Mat_Skel_EyePupil", "Mat_Skel_LeatherDark", "Mat_Skel_LeatherMid",
            "Mat_Skel_IronMid", "Mat_Skel_IronDark", "Mat_Skel_Bronze"
        });

        ConfigurePropMaterials(EnemySwordModelPath, palette, new[]
        {
            "Mat_Sw_LeatherDark", "Mat_Sw_LeatherMid", "Mat_Sw_IronDark",
            "Mat_Sw_IronMid", "Mat_Sw_BladeEdge", "Mat_Sw_Rust"
        });

        ConfigurePropMaterials(EnemyShieldModelPath, palette, new[]
        {
            "Mat_Sh_WoodMid", "Mat_Sh_WoodDark", "Mat_Sh_WoodWorn",
            "Mat_Sh_IronMid", "Mat_Sh_IronDark", "Mat_Sh_Rust", "Mat_Sh_LeatherDark"
        });

        // 3. Configurar las 5 animaciones del enemigo (Humanoid + Copy Avatar + Loop + Events)
        Avatar enemyAvatar = LoadAvatarFromAsset(EnemyRiggedPath);
        if (enemyAvatar == null)
        {
            Debug.LogError("[Step6Setup] No se pudo cargar el Avatar Humanoid de Enemy_Skeleton_Rigged.fbx.");
            return;
        }

        ConfigureEnemyAnimationFbx(EnemyIdlePath, enemyAvatar, loop: true, events: null);
        ConfigureEnemyAnimationFbx(EnemyRunPath, enemyAvatar, loop: true, events: null);
        ConfigureEnemyAnimationFbx(EnemySlashPath, enemyAvatar, loop: false, events: new (float normTime, string fn)[]
        {
            (0.35f, "AE_EnableHitbox"),
            (0.58f, "AE_DisableHitbox"),
            (0.86f, "AE_AttackEnd")
        });
        ConfigureEnemyAnimationFbx(EnemyImpactPath, enemyAvatar, loop: false, events: null);
        ConfigureEnemyAnimationFbx(EnemyDeathPath, enemyAvatar, loop: false, events: null);

        // 4. Crear AC_Enemy.controller con los 5 estados y transiciones limpias
        AnimatorController enemyController = BuildEnemyAnimatorController();

        // 5. Actualizar Player en escena (swap a Player_Hero_Rigged + Katana_Hero + PlayerHealth)
        SetupPlayerInScene();

        // 6. Crear Enemy_Skeleton en escena (NavMeshAgent + EnemyHealth + EnemyAI + Telegrafiado)
        SetupEnemyInScene(enemyController, telegraphMat);

        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveOpenScenes();

        Debug.Log(
            "[Step6Setup] Modelos propios (Heroe + Katana + Esqueleto + Espada y Escudo) y Paso 6 listos! " +
            "Ya puedes pulsar Play para probar el combate completo."
        );
    }

    private static Dictionary<string, Material> BuildCharacterMaterials()
    {
        var dict = new Dictionary<string, Material>();

        void Add(string name, string hex, float rough = 0.78f, float metal = 0f)
        {
            dict[name] = CreateOrUpdateMaterial(name, hex, metal, Mathf.Clamp01(1f - rough));
        }

        // Player_Hero
        Add("Mat_Skin", "#E4AF86", 0.76f);
        Add("Mat_Crimson", "#981E24", 0.80f);
        Add("Mat_CrimsonDark", "#681318", 0.82f);
        Add("Mat_NavyDark", "#28354A", 0.82f);
        Add("Mat_Charcoal", "#1F2127", 0.80f);
        Add("Mat_MetalLight", "#9AA3AE", 0.38f, 0.55f);
        Add("Mat_Bandage", "#DFD7C8", 0.85f);
        Add("Mat_Gold", "#CFA042", 0.35f, 0.65f);
        Add("Mat_Hair", "#362218", 0.82f);
        Add("Mat_EyeWhite", "#F7F7F4", 0.25f);
        Add("Mat_EyePupil", "#14151A", 0.20f);

        // Katana_Hero
        Add("Mat_Katana_Charcoal", "#1F2127", 0.78f, 0.10f);
        Add("Mat_Katana_Crimson", "#981E24", 0.72f, 0.05f);
        Add("Mat_Katana_CrimsonDark", "#681318", 0.75f, 0.05f);
        Add("Mat_Katana_Gold", "#CFA042", 0.32f, 0.72f);
        Add("Mat_Katana_BladeSteel", "#76818F", 0.34f, 0.80f);
        Add("Mat_Katana_BladeEdge", "#DCE3EC", 0.20f, 0.88f);

        // Enemy_SkeletonWarrior
        Add("Mat_Skel_Bone", "#E6DEC8", 0.80f);
        Add("Mat_Skel_BoneShade", "#BEB49A", 0.84f);
        Add("Mat_Skel_Socket", "#16171C", 0.38f);
        Add("Mat_Skel_EyeWhite", "#F4F6F8", 0.22f);
        Add("Mat_Skel_EyePupil", "#14151A", 0.20f);
        Add("Mat_Skel_LeatherDark", "#492F1E", 0.84f);
        Add("Mat_Skel_LeatherMid", "#734B2D", 0.82f);
        Add("Mat_Skel_IronMid", "#7D8590", 0.40f, 0.68f);
        Add("Mat_Skel_IronDark", "#464C55", 0.46f, 0.62f);
        Add("Mat_Skel_Bronze", "#B08A45", 0.36f, 0.66f);

        // Enemy_Sword_Worn
        Add("Mat_Sw_LeatherDark", "#462C1C", 0.86f, 0.0f);
        Add("Mat_Sw_LeatherMid", "#6B4429", 0.84f, 0.0f);
        Add("Mat_Sw_IronDark", "#434850", 0.58f, 0.58f);
        Add("Mat_Sw_IronMid", "#7A828C", 0.48f, 0.66f);
        Add("Mat_Sw_BladeEdge", "#B5BDC6", 0.36f, 0.75f);
        Add("Mat_Sw_Rust", "#6E3E26", 0.82f, 0.25f);

        // Enemy_Shield_Worn
        Add("Mat_Sh_WoodMid", "#664226", 0.86f, 0.0f);
        Add("Mat_Sh_WoodDark", "#472C19", 0.88f, 0.0f);
        Add("Mat_Sh_WoodWorn", "#7E5637", 0.85f, 0.0f);
        Add("Mat_Sh_IronMid", "#7A828C", 0.46f, 0.66f);
        Add("Mat_Sh_IronDark", "#444A53", 0.55f, 0.58f);
        Add("Mat_Sh_Rust", "#6E3E26", 0.82f, 0.25f);
        Add("Mat_Sh_LeatherDark", "#3E2617", 0.86f, 0.0f);

        return dict;
    }

    private static Material CreateOrUpdateMaterial(string name, string hex, float metallic, float smoothness, string emissiveHex = null)
    {
        string path = $"{CharMatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (urpLit != null && mat.shader != urpLit)
        {
            mat.shader = urpLit;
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
                mat.SetColor("_EmissionColor", emCol * 2.5f);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ConfigureCharacterFbx(string assetPath, Dictionary<string, Material> palette, string[] matNames)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Step6Setup] No se encontro FBX: {assetPath}");
            return;
        }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

        foreach (string matName in matNames)
        {
            if (palette.TryGetValue(matName, out Material mat) && mat != null)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
            }
        }

        importer.SaveAndReimport();
    }

    private static void ConfigurePropMaterials(string assetPath, Dictionary<string, Material> palette, string[] matNames)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Step6Setup] No se encontro FBX: {assetPath}");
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

    private static void ConfigureEnemyAnimationFbx(string assetPath, Avatar sourceAvatar, bool loop, (float normTime, string fn)[] events)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Step6Setup] No se encontro animacion enemiga: {assetPath}");
            return;
        }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = sourceAvatar;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips != null && clips.Length > 0)
        {
            ModelImporterClipAnimation clip = clips[0];
            clip.loopTime = loop;
            clip.loopPose = loop;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = true;

            if (events != null && events.Length > 0)
            {
                AnimationEvent[] animEvents = new AnimationEvent[events.Length];
                for (int i = 0; i < events.Length; i++)
                {
                    animEvents[i] = new AnimationEvent
                    {
                        time = Mathf.Clamp01(events[i].normTime),
                        functionName = events[i].fn
                    };
                }
                clip.events = animEvents;
            }

            clips[0] = clip;
            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();
    }

    private static AnimatorController BuildEnemyAnimatorController()
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(EnemyAnimatorPath) != null)
            AssetDatabase.DeleteAsset(EnemyAnimatorPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(EnemyAnimatorPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(260, 120, 0));
        idleState.motion = LoadClipFromAsset(EnemyIdlePath);
        sm.defaultState = idleState;

        AnimatorState runState = sm.AddState("Run", new Vector3(520, 120, 0));
        runState.motion = LoadClipFromAsset(EnemyRunPath);

        AnimatorState attackState = sm.AddState("Attack", new Vector3(390, -20, 0));
        attackState.motion = LoadClipFromAsset(EnemySlashPath);
        attackState.tag = "Attack";

        AnimatorState impactState = sm.AddState("Impact", new Vector3(390, 250, 0));
        impactState.motion = LoadClipFromAsset(EnemyImpactPath);

        AnimatorState deathState = sm.AddState("Death", new Vector3(650, 250, 0));
        deathState.motion = LoadClipFromAsset(EnemyDeathPath);

        // Idle <-> Run
        AnimatorStateTransition idleToRun = idleState.AddTransition(runState);
        idleToRun.hasExitTime = false;
        idleToRun.duration = 0.10f;
        idleToRun.interruptionSource = TransitionInterruptionSource.Destination;
        idleToRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        AnimatorStateTransition runToIdle = runState.AddTransition(idleState);
        runToIdle.hasExitTime = false;
        runToIdle.duration = 0.12f;
        runToIdle.interruptionSource = TransitionInterruptionSource.Destination;
        runToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // Attack -> Run / Idle
        AnimatorStateTransition atkToRun = attackState.AddTransition(runState);
        atkToRun.hasExitTime = true;
        atkToRun.exitTime = 0.82f;
        atkToRun.duration = 0.10f;
        atkToRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        AnimatorStateTransition atkToIdle = attackState.AddTransition(idleState);
        atkToIdle.hasExitTime = true;
        atkToIdle.exitTime = 0.88f;
        atkToIdle.duration = 0.15f;

        // Impact -> Run / Idle
        AnimatorStateTransition impToRun = impactState.AddTransition(runState);
        impToRun.hasExitTime = true;
        impToRun.exitTime = 0.78f;
        impToRun.duration = 0.10f;
        impToRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        AnimatorStateTransition impToIdle = impactState.AddTransition(idleState);
        impToIdle.hasExitTime = true;
        impToIdle.exitTime = 0.85f;
        impToIdle.duration = 0.12f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void SetupPlayerInScene()
    {
        PlayerCombat playerCombat = Object.FindAnyObjectByType<PlayerCombat>();
        if (playerCombat == null)
        {
            Debug.LogWarning("[Step6Setup] No se encontro PlayerCombat en la escena.");
            return;
        }

        Transform playerRoot = playerCombat.transform;

        // Añadir PlayerHealth para que el enemigo pueda dañar al jugador (respetando i-frames del Dash)
        if (playerRoot.GetComponent<PlayerHealth>() == null)
            Undo.AddComponent<PlayerHealth>(playerRoot.gameObject);

        // Desactivar Kachujin G Rosales como respaldo seguro (GetComponentInChildren<Animator>() lo ignora)
        Transform oldKachujin = playerRoot.Find("Kachujin G Rosales");
        if (oldKachujin != null && oldKachujin.gameObject.activeSelf)
        {
            Undo.RecordObject(oldKachujin.gameObject, "Disable old Kachujin model");
            oldKachujin.gameObject.SetActive(false);
        }

        // Instanciar Player_Hero_Rigged si aun no existe bajo Player
        Transform heroTr = playerRoot.Find("Player_Hero_Rigged");
        GameObject heroGo;
        if (heroTr == null)
        {
            GameObject heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRiggedPath);
            if (heroPrefab == null)
            {
                Debug.LogError($"[Step6Setup] No se pudo cargar {PlayerRiggedPath}");
                return;
            }

            heroGo = PrefabUtility.InstantiatePrefab(heroPrefab, playerRoot) as GameObject;
            Undo.RegisterCreatedObjectUndo(heroGo, "Instantiate Player_Hero_Rigged");
            heroGo.name = "Player_Hero_Rigged";
            heroGo.transform.localPosition = Vector3.zero;
            heroGo.transform.localRotation = Quaternion.identity;
            heroGo.transform.localScale = Vector3.one;
            heroTr = heroGo.transform;
        }
        else
        {
            heroGo = heroTr.gameObject;
            heroGo.SetActive(true);
        }

        // Configurar Animator + PlayerAnimationEvents en Player_Hero_Rigged
        Animator playerAnim = heroGo.GetComponent<Animator>();
        if (playerAnim == null)
            playerAnim = Undo.AddComponent<Animator>(heroGo);

        RuntimeAnimatorController playerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerAnimatorPath);
        if (playerController != null)
            playerAnim.runtimeAnimatorController = playerController;

        playerAnim.avatar = LoadAvatarFromAsset(PlayerRiggedPath);
        playerAnim.applyRootMotion = false;
        EditorUtility.SetDirty(playerAnim);

        if (heroGo.GetComponent<PlayerAnimationEvents>() == null)
            Undo.AddComponent<PlayerAnimationEvents>(heroGo);

        // Colocar Katana_Hero en la mano derecha (mixamorig:RightHand) + WeaponHitbox
        Transform rightHand = FindDeepChild(heroTr, "mixamorig:RightHand") ?? FindDeepChild(heroTr, "RightHand");
        if (rightHand != null)
        {
            Transform holder = rightHand.Find("KatanaHolder");
            if (holder == null)
            {
                GameObject holderGo = new GameObject("KatanaHolder");
                Undo.RegisterCreatedObjectUndo(holderGo, "Create KatanaHolder");
                holder = holderGo.transform;
                holder.SetParent(rightHand, false);
            }
            Undo.RecordObject(holder, "Align KatanaHolder along arm");
            holder.localPosition = new Vector3(0f, 0.08f, 0f);
            // +Y de mixamorig:RightHand apunta horizontalmente en la misma direccion del brazo en pose T.
            holder.localRotation = Quaternion.identity;
            holder.localScale = Vector3.one;

            Transform katanaTr = holder.Find("Katana_Hero");
            GameObject katanaGo;
            if (katanaTr == null)
            {
                GameObject katanaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KatanaModelPath);
                katanaGo = PrefabUtility.InstantiatePrefab(katanaPrefab, holder) as GameObject;
                Undo.RegisterCreatedObjectUndo(katanaGo, "Instantiate Katana_Hero");
                katanaGo.name = "Katana_Hero";
            }
            else
            {
                katanaGo = katanaTr.gameObject;
            }

            Undo.RecordObject(katanaGo.transform, "Align Katana_Hero mesh with holder +Y");
            katanaGo.transform.localPosition = Vector3.zero;
            katanaGo.transform.localScale = Vector3.one;

            // Detectamos el eje real de la hoja directamente desde los bounds de la malla importada
            // para que hoja y BoxCollider queden 100% alineados horizontalmente a lo largo del brazo (+Y).
            MeshFilter katanaMf = katanaGo.GetComponentInChildren<MeshFilter>();
            Vector3 bladeLocalAxis = Vector3.up;
            Bounds bladeBounds = new Bounds(new Vector3(0f, 0.55f, 0f), new Vector3(0.14f, 1.37f, 0.16f));

            if (katanaMf != null && katanaMf.sharedMesh != null)
            {
                bladeBounds = katanaMf.sharedMesh.bounds;
                Vector3 sz = bladeBounds.size;
                if (sz.z >= sz.y && sz.z >= sz.x)
                    bladeLocalAxis = bladeBounds.center.z >= 0f ? Vector3.forward : Vector3.back;
                else if (sz.x >= sz.y && sz.x >= sz.z)
                    bladeLocalAxis = bladeBounds.center.x >= 0f ? Vector3.right : Vector3.left;
                else
                    bladeLocalAxis = bladeBounds.center.y >= 0f ? Vector3.up : Vector3.down;
            }

            katanaGo.transform.localRotation = Quaternion.FromToRotation(bladeLocalAxis, Vector3.up);

            BoxCollider katanaBox = katanaGo.GetComponent<BoxCollider>();
            if (katanaBox == null)
                katanaBox = Undo.AddComponent<BoxCollider>(katanaGo);

            Undo.RecordObject(katanaBox, "Align Katana BoxCollider to mesh bounds");
            katanaBox.isTrigger = true;
            katanaBox.enabled = false;

            // Caja centrada exactamente en la zona de la hoja dentro del mismo espacio local de la malla
            Vector3 boxCenter = bladeBounds.center + bladeLocalAxis * 0.14f;
            Vector3 boxSize = new Vector3(
                Mathf.Abs(bladeLocalAxis.x) > 0.5f ? Mathf.Max(0.95f, bladeBounds.size.x * 0.78f) : 0.14f,
                Mathf.Abs(bladeLocalAxis.y) > 0.5f ? Mathf.Max(0.95f, bladeBounds.size.y * 0.78f) : 0.14f,
                Mathf.Abs(bladeLocalAxis.z) > 0.5f ? Mathf.Max(0.95f, bladeBounds.size.z * 0.78f) : 0.16f
            );
            katanaBox.center = boxCenter;
            katanaBox.size = boxSize;

            WeaponHitbox katanaHitbox = katanaGo.GetComponent<WeaponHitbox>();
            if (katanaHitbox == null)
                katanaHitbox = Undo.AddComponent<WeaponHitbox>(katanaGo);

            Rigidbody katanaRb = katanaGo.GetComponent<Rigidbody>();
            if (katanaRb != null)
            {
                katanaRb.isKinematic = true;
                katanaRb.useGravity = false;
            }

            // Conectar la nueva WeaponHitbox en PlayerCombat
            SerializedObject combatSO = new SerializedObject(playerCombat);
            combatSO.FindProperty("weaponHitbox").objectReferenceValue = katanaHitbox;
            combatSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(playerCombat);
        }
        else
        {
            Debug.LogWarning("[Step6Setup] No se encontro el hueso mixamorig:RightHand dentro de Player_Hero_Rigged.");
        }

        EditorSceneManager.MarkSceneDirty(playerRoot.gameObject.scene);
    }

    private static void SetupEnemyInScene(AnimatorController enemyController, Material telegraphMat)
    {
        EnemyAI existing = Object.FindAnyObjectByType<EnemyAI>();
        GameObject enemyRoot;

        if (existing != null)
        {
            enemyRoot = existing.gameObject;
        }
        else
        {
            enemyRoot = new GameObject("Enemy_Skeleton");
            Undo.RegisterCreatedObjectUndo(enemyRoot, "Create Enemy_Skeleton");
            enemyRoot.transform.position = new Vector3(0f, 0f, 7f);
            enemyRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        CapsuleCollider col = enemyRoot.GetComponent<CapsuleCollider>();
        if (col == null)
            col = Undo.AddComponent<CapsuleCollider>(enemyRoot);
        col.center = new Vector3(0f, 0.95f, 0f);
        col.radius = 0.42f;
        col.height = 1.9f;
        col.isTrigger = false;

        NavMeshAgent agent = enemyRoot.GetComponent<NavMeshAgent>();
        if (agent == null)
            agent = Undo.AddComponent<NavMeshAgent>(enemyRoot);
        agent.speed = 3.6f;
        agent.angularSpeed = 360f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 1.8f;
        agent.radius = 0.42f;
        agent.height = 1.9f;

        if (enemyRoot.GetComponent<EnemyHealth>() == null)
            Undo.AddComponent<EnemyHealth>(enemyRoot);

        EnemyAI ai = enemyRoot.GetComponent<EnemyAI>();
        if (ai == null)
            ai = Undo.AddComponent<EnemyAI>(enemyRoot);

        // Modelo hijo Enemy_Skeleton_Rigged
        Transform modelTr = enemyRoot.transform.Find("Enemy_Skeleton_Rigged");
        GameObject modelGo;
        if (modelTr == null)
        {
            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRiggedPath);
            modelGo = PrefabUtility.InstantiatePrefab(enemyPrefab, enemyRoot.transform) as GameObject;
            Undo.RegisterCreatedObjectUndo(modelGo, "Instantiate Enemy_Skeleton_Rigged");
            modelGo.name = "Enemy_Skeleton_Rigged";
            modelGo.transform.localPosition = Vector3.zero;
            modelGo.transform.localRotation = Quaternion.identity;
            modelGo.transform.localScale = Vector3.one;
        }
        else
        {
            modelGo = modelTr.gameObject;
        }

        Animator enemyAnim = modelGo.GetComponent<Animator>();
        if (enemyAnim == null)
            enemyAnim = Undo.AddComponent<Animator>(modelGo);

        enemyAnim.runtimeAnimatorController = enemyController;
        enemyAnim.avatar = LoadAvatarFromAsset(EnemyRiggedPath);
        enemyAnim.applyRootMotion = false;
        EditorUtility.SetDirty(enemyAnim);

        if (modelGo.GetComponent<EnemyAnimationEvents>() == null)
            Undo.AddComponent<EnemyAnimationEvents>(modelGo);

        // Equipar Enemy_Sword_Worn en la mano derecha del esqueleto con su propia WeaponHitbox
        WeaponHitbox enemyHitbox = null;
        Transform enemyRightHand = FindDeepChild(modelGo.transform, "mixamorig:RightHand")
                                   ?? FindDeepChild(modelGo.transform, "RightHand");
        GameObject swordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySwordModelPath);

        if (enemyRightHand != null && swordPrefab != null)
        {
            Transform swordHolder = enemyRightHand.Find("EnemySwordHolder");
            if (swordHolder == null)
            {
                GameObject holderGo = new GameObject("EnemySwordHolder");
                Undo.RegisterCreatedObjectUndo(holderGo, "Create EnemySwordHolder");
                swordHolder = holderGo.transform;
                swordHolder.SetParent(enemyRightHand, false);
            }
            Undo.RecordObject(swordHolder, "Align EnemySwordHolder along arm");
            swordHolder.localPosition = new Vector3(0f, 0.08f, 0f);
            swordHolder.localRotation = Quaternion.identity;
            swordHolder.localScale = Vector3.one;

            Transform swordTr = swordHolder.Find("Enemy_Sword_Worn");
            GameObject swordGo;
            if (swordTr == null)
            {
                swordGo = PrefabUtility.InstantiatePrefab(swordPrefab, swordHolder) as GameObject;
                Undo.RegisterCreatedObjectUndo(swordGo, "Instantiate Enemy_Sword_Worn");
                swordGo.name = "Enemy_Sword_Worn";
            }
            else
            {
                swordGo = swordTr.gameObject;
            }

            Undo.RecordObject(swordGo.transform, "Align Enemy_Sword_Worn mesh with holder +Y");
            swordGo.transform.localPosition = Vector3.zero;
            swordGo.transform.localScale = Vector3.one;

            MeshFilter swordMf = swordGo.GetComponentInChildren<MeshFilter>();
            Vector3 swordLocalAxis = Vector3.up;
            Bounds swordBounds = new Bounds(new Vector3(0f, 0.37f, 0f), new Vector3(0.22f, 1.05f, 0.08f));

            if (swordMf != null && swordMf.sharedMesh != null)
            {
                swordBounds = swordMf.sharedMesh.bounds;
                Vector3 sz = swordBounds.size;
                if (sz.z >= sz.y && sz.z >= sz.x)
                    swordLocalAxis = swordBounds.center.z >= 0f ? Vector3.forward : Vector3.back;
                else if (sz.x >= sz.y && sz.x >= sz.z)
                    swordLocalAxis = swordBounds.center.x >= 0f ? Vector3.right : Vector3.left;
                else
                    swordLocalAxis = swordBounds.center.y >= 0f ? Vector3.up : Vector3.down;
            }

            swordGo.transform.localRotation = Quaternion.FromToRotation(swordLocalAxis, Vector3.up);

            BoxCollider swordBox = swordGo.GetComponent<BoxCollider>();
            if (swordBox == null)
                swordBox = Undo.AddComponent<BoxCollider>(swordGo);

            Undo.RecordObject(swordBox, "Align Enemy Sword BoxCollider to mesh bounds");
            swordBox.isTrigger = true;
            swordBox.enabled = false;

            Vector3 sCenter = swordBounds.center + swordLocalAxis * 0.12f;
            Vector3 sSize = new Vector3(
                Mathf.Abs(swordLocalAxis.x) > 0.5f ? Mathf.Max(0.85f, swordBounds.size.x * 0.84f) : 0.24f,
                Mathf.Abs(swordLocalAxis.y) > 0.5f ? Mathf.Max(0.85f, swordBounds.size.y * 0.84f) : 0.24f,
                Mathf.Abs(swordLocalAxis.z) > 0.5f ? Mathf.Max(0.85f, swordBounds.size.z * 0.84f) : 0.24f
            );
            swordBox.center = sCenter;
            swordBox.size = sSize;

            enemyHitbox = swordGo.GetComponent<WeaponHitbox>();
            if (enemyHitbox == null)
                enemyHitbox = Undo.AddComponent<WeaponHitbox>(swordGo);

            Rigidbody swordRb = swordGo.GetComponent<Rigidbody>();
            if (swordRb != null)
            {
                swordRb.isKinematic = true;
                swordRb.useGravity = false;
            }

            // Desactivar la antigua caja frontal flotante si existia para no duplicar hitboxes
            Transform oldHb = enemyRoot.transform.Find("EnemyAttackHitbox");
            if (oldHb != null && oldHb.gameObject.activeSelf)
            {
                Undo.RecordObject(oldHb.gameObject, "Disable old placeholder EnemyAttackHitbox");
                oldHb.gameObject.SetActive(false);
            }
        }
        else
        {
            Debug.LogWarning("[Step6Setup] No se pudo equipar Enemy_Sword_Worn; manteniendo EnemyAttackHitbox frontal de respaldo.");

            Transform hbTr = enemyRoot.transform.Find("EnemyAttackHitbox");
            GameObject hbGo;
            if (hbTr == null)
            {
                hbGo = new GameObject("EnemyAttackHitbox");
                Undo.RegisterCreatedObjectUndo(hbGo, "Create EnemyAttackHitbox");
                hbGo.transform.SetParent(enemyRoot.transform, false);
                hbGo.transform.localPosition = new Vector3(0f, 1.0f, 1.05f);
            }
            else
            {
                hbGo = hbTr.gameObject;
                hbGo.SetActive(true);
            }

            BoxCollider hbBox = hbGo.GetComponent<BoxCollider>();
            if (hbBox == null)
                hbBox = Undo.AddComponent<BoxCollider>(hbGo);
            hbBox.isTrigger = true;
            hbBox.enabled = false;
            hbBox.center = Vector3.zero;
            hbBox.size = new Vector3(1.1f, 1.1f, 1.35f);

            enemyHitbox = hbGo.GetComponent<WeaponHitbox>();
            if (enemyHitbox == null)
                enemyHitbox = Undo.AddComponent<WeaponHitbox>(hbGo);

            Rigidbody hbRb = hbGo.GetComponent<Rigidbody>();
            if (hbRb != null)
            {
                hbRb.isKinematic = true;
                hbRb.useGravity = false;
            }
        }

        // Equipar Enemy_Shield_Worn en el antebrazo izquierdo (mixamorig:LeftForeArm)
        Transform enemyLeftForeArm = FindDeepChild(modelGo.transform, "mixamorig:LeftForeArm")
                                     ?? FindDeepChild(modelGo.transform, "LeftForeArm");
        Transform enemyLeftHand = FindDeepChild(modelGo.transform, "mixamorig:LeftHand")
                                  ?? FindDeepChild(modelGo.transform, "LeftHand");
        GameObject shieldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyShieldModelPath);

        if (enemyLeftForeArm != null && shieldPrefab != null)
        {
            Transform shieldHolder = enemyLeftForeArm.Find("EnemyShieldHolder");
            if (shieldHolder == null)
            {
                GameObject sHolderGo = new GameObject("EnemyShieldHolder");
                Undo.RegisterCreatedObjectUndo(sHolderGo, "Create EnemyShieldHolder");
                shieldHolder = sHolderGo.transform;
                shieldHolder.SetParent(enemyLeftForeArm, false);
            }

            Undo.RecordObject(shieldHolder, "Align EnemyShieldHolder on left forearm");
            Vector3 forearmDir = (enemyLeftHand != null && (enemyLeftHand.position - enemyLeftForeArm.position).sqrMagnitude > 0.0001f)
                ? (enemyLeftHand.position - enemyLeftForeArm.position).normalized
                : enemyLeftForeArm.up;

            // En pose T Mixamo (palmas abajo, pulgares al frente): el dorso del antebrazo apunta a model.up
            // y al doblar el brazo en guardia de escudo apunta al frente hacia el jugador.
            Vector3 worldShieldForward = modelGo.transform.up;
            Vector3 worldShieldUp = modelGo.transform.forward;

            shieldHolder.position = enemyLeftForeArm.position + forearmDir * 0.16f + worldShieldForward * 0.055f;
            shieldHolder.rotation = Quaternion.LookRotation(worldShieldForward, worldShieldUp);
            shieldHolder.localScale = Vector3.one;

            Transform shieldTr = shieldHolder.Find("Enemy_Shield_Worn");
            GameObject shieldGo;
            if (shieldTr == null)
            {
                shieldGo = PrefabUtility.InstantiatePrefab(shieldPrefab, shieldHolder) as GameObject;
                Undo.RegisterCreatedObjectUndo(shieldGo, "Instantiate Enemy_Shield_Worn");
                shieldGo.name = "Enemy_Shield_Worn";
            }
            else
            {
                shieldGo = shieldTr.gameObject;
            }

            Undo.RecordObject(shieldGo.transform, "Align Enemy_Shield_Worn front face outward");
            shieldGo.transform.localPosition = Vector3.zero;
            shieldGo.transform.localScale = Vector3.one;

            // El eje de menor grosor es la normal del escudo; el signo de bounds.center indica el lado del umbo (frente).
            MeshFilter shieldMf = shieldGo.GetComponentInChildren<MeshFilter>();
            Vector3 frontLocalNormal = Vector3.forward;
            if (shieldMf != null && shieldMf.sharedMesh != null)
            {
                Bounds shBounds = shieldMf.sharedMesh.bounds;
                Vector3 sz = shBounds.size;
                if (sz.z <= sz.x && sz.z <= sz.y)
                    frontLocalNormal = shBounds.center.z >= 0f ? Vector3.forward : Vector3.back;
                else if (sz.y <= sz.x && sz.y <= sz.z)
                    frontLocalNormal = shBounds.center.y >= 0f ? Vector3.up : Vector3.down;
                else
                    frontLocalNormal = shBounds.center.x >= 0f ? Vector3.right : Vector3.left;
            }

            Vector3 upLocal = Mathf.Abs(Vector3.Dot(frontLocalNormal, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward;
            shieldGo.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(frontLocalNormal, upLocal));
        }
        else
        {
            Debug.LogWarning("[Step6Setup] No se pudo equipar Enemy_Shield_Worn en mixamorig:LeftForeArm.");
        }

        // Indicador visual claro de Telegrafiado sobre la cabeza del enemigo
        Transform teleTr = enemyRoot.transform.Find("TelegraphIndicator");
        GameObject teleGo;
        if (teleTr == null)
        {
            teleGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Undo.RegisterCreatedObjectUndo(teleGo, "Create TelegraphIndicator");
            teleGo.name = "TelegraphIndicator";
            teleGo.transform.SetParent(enemyRoot.transform, false);
            teleGo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            teleGo.transform.localScale = Vector3.one * 0.28f;

            Collider teleCol = teleGo.GetComponent<Collider>();
            if (teleCol != null)
                Object.DestroyImmediate(teleCol);
        }
        else
        {
            teleGo = teleTr.gameObject;
        }

        Renderer teleRend = teleGo.GetComponent<Renderer>();
        if (teleRend != null && telegraphMat != null)
            teleRend.sharedMaterial = telegraphMat;

        teleGo.SetActive(false);

        // Conectar referencias en EnemyAI
        SerializedObject aiSO = new SerializedObject(ai);
        aiSO.FindProperty("attackHitbox").objectReferenceValue = enemyHitbox;
        aiSO.FindProperty("telegraphIndicator").objectReferenceValue = teleGo;
        aiSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(ai);

        EditorSceneManager.MarkSceneDirty(enemyRoot.scene);
    }

    private static Avatar LoadAvatarFromAsset(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object obj in assets)
        {
            if (obj is Avatar avatar)
                return avatar;
        }
        return null;
    }

    private static AnimationClip LoadClipFromAsset(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object obj in assets)
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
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

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
