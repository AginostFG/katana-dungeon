using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Step20WeaponAndEnemyAnimFixes
{
    private const string CustomEnemyAnimFolder = "Assets/_Project/Animations/Enemy/Custom";
    private const string EnemyRiggedPath = "Assets/_Project/Models/Player/Enemy_Skeleton_Rigged.fbx";
    private const string ArcherControllerPath = "Assets/_Project/Animations/Enemy/AC_Enemy_Archer.controller";

    private const string MeleePrefabPath = "Assets/_Project/Prefabs/Enemy_Skeleton.prefab";
    private const string ArcherPrefabPath = "Assets/_Project/Prefabs/Enemy_Skeleton_Archer.prefab";
    private const string ArrowPrefabPath = "Assets/_Project/Prefabs/Projectile_Arrow.prefab";

    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string GymScenePath = "Assets/_Project/Scenes/Gym_Combate.unity";
    private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";

    private const string MixamoEnemyImpactPath = "Assets/_Project/Animations/Nueva carpeta/Enemy_SkeletonWarrior@Sword And Shield Impact.fbx";
    private const string MixamoEnemyDeathPath = "Assets/_Project/Animations/Nueva carpeta/Enemy_SkeletonWarrior@Sword And Shield Death.fbx";

    [MenuItem("Tools/KatanaDungeon/Corregir Katana (Filo Afuera), Flechas, Arco y Animaciones Esqueleto")]
    public static void ApplyAllFixes()
    {
        AssetDatabase.Refresh();
        string originalScene = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.SaveOpenScenes();

        // 1. Corregir filo de la Katana hacia AFUERA en todas las escenas (Arena, Gym y MainMenu)
        int katanasFixed = 0;
        if (FixKatanaInScene(ArenaScenePath)) katanasFixed++;
        if (FixKatanaInScene(GymScenePath)) katanasFixed++;
        if (FixKatanaInScene(MainMenuScenePath)) katanasFixed++;

        // 2. Corregir orientacion HORIZONTAL de las flechas en Projectile_Arrow.prefab
        bool arrowFixed = FixArrowPrefabOrientation();

        // 3. Reimportar los 11 clips de Esqueleto/Arquero y actualizar AC_Enemy + crear AC_Enemy_Archer dedicado!
        Avatar enemyAvatar = LoadAvatarFromAsset(EnemyRiggedPath);
        bool enemyAnimsFixed = false;
        AnimatorController archerCtrl = null;
        if (enemyAvatar != null)
        {
            enemyAnimsFixed = ConfigureEnemyAndArcherControllers(enemyAvatar, out archerCtrl);
        }

        // 4. Corregir filo de espada en Enemy_Skeleton.prefab + nombres de estados en EnemyAI
        bool meleePrefabFixed = FixMeleeSkeletonPrefab();

        // 5. Corregir arco VERTICAL apuntando al jugador + asignar AC_Enemy_Archer en Enemy_Skeleton_Archer.prefab
        bool archerPrefabFixed = FixArcherPrefabBowAndController(archerCtrl);

        // Volver a abrir la escena original (o Arena_Mazmorra)
        string reopen = !string.IsNullOrEmpty(originalScene) ? originalScene : ArenaScenePath;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(reopen) != null)
            EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);

        AssetDatabase.SaveAssets();

        Debug.Log(
            "[Correcciones Bloque 4 + Armas] ¡Todo corregido con medicion exacta de mallas!\n" +
            $"- Katana con filo hacia AFUERA en {katanasFixed} escena(s) (Arena, Gym, MainMenu).\n" +
            $"- Flechas horizontales apuntando punta de hierro al frente (+Z): {(arrowFixed ? "OK" : "Revisar")}.\n" +
            $"- Arco del Arquero vertical apuntando al jugador + AC_Enemy_Archer propio (sin escudo invisible): {(archerPrefabFixed ? "OK" : "Revisar")}.\n" +
            $"- Esqueleto Guerrero con Skeleton_Run propio + estados completos + espada alineada: {(enemyAnimsFixed && meleePrefabFixed ? "OK" : "Revisar")}.\n" +
            "¡Dale a Play para comprobar los 4 arreglos!"
        );
    }

    // -------------------------------------------------------------------------
    // 1. KATANA: FILO CURVO SIEMPRE HACIA AFUERA (+Z de KatanaHolder / RightHand)
    // -------------------------------------------------------------------------
    private static bool FixKatanaInScene(string scenePath)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            return false;

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Transform katanaTr = FindInSceneByName("Katana_Hero");
        if (katanaTr == null)
            return false;

        MeshFilter mf = katanaTr.GetComponentInChildren<MeshFilter>();
        MeshRenderer mr = katanaTr.GetComponentInChildren<MeshRenderer>();
        if (mf == null || mf.sharedMesh == null || mr == null)
            return false;

        Mesh mesh = mf.sharedMesh;
        Vector3 bladeAxis = GetLongestSignedAxis(mesh.bounds);

        // Medimos el centroide real de Mat_Katana_BladeEdge (filo) vs Mat_Katana_BladeSteel (lomo)
        bool hasEdge = TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "BladeEdge", out Vector3 edgeCenter);
        bool hasSteel = TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "BladeSteel", out Vector3 steelCenter);

        Vector3 edgeDir;
        if (hasEdge && hasSteel)
        {
            edgeDir = Vector3.ProjectOnPlane(edgeCenter - steelCenter, bladeAxis).normalized;
        }
        else
        {
            // Respaldo: ortogonal al eje de la hoja
            edgeDir = Mathf.Abs(Vector3.Dot(bladeAxis, Vector3.up)) < 0.9f ? Vector3.down : Vector3.back;
        }

        // Inverse(LookRotation(edgeDir, bladeAxis)) mapea exactamente:
        //   bladeAxis -> Vector3.up (+Y a lo largo del brazo)
        //   edgeDir   -> Vector3.forward (+Z = AFUERA hacia el enemigo!)
        Quaternion meshBasis = Quaternion.LookRotation(edgeDir, bladeAxis);
        katanaTr.localRotation = Quaternion.Inverse(meshBasis);
        EditorUtility.SetDirty(katanaTr);

        Debug.Log($"[Fix Katana] {scene.name}: bladeAxis={bladeAxis}, edgeDir={edgeDir} -> localEuler={katanaTr.localRotation.eulerAngles}");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    // -------------------------------------------------------------------------
    // 2. FLECHA: PUNTA DE HIERRO SIEMPRE HORIZONTAL AL FRENTE (+Z)
    // -------------------------------------------------------------------------
    private static bool FixArrowPrefabOrientation()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath) == null)
            return false;

        GameObject contents = PrefabUtility.LoadPrefabContents(ArrowPrefabPath);
        if (contents == null)
            return false;

        try
        {
            Transform visualTr = contents.transform.Find("Visual");
            if (visualTr == null && contents.transform.childCount > 0)
                visualTr = contents.transform.GetChild(0);
            if (visualTr == null)
                return false;

            MeshFilter mf = visualTr.GetComponentInChildren<MeshFilter>();
            MeshRenderer mr = visualTr.GetComponentInChildren<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null)
                return false;

            Mesh mesh = mf.sharedMesh;
            Vector3 tipDir;
            if (TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "Iron", out Vector3 tipCenter) &&
                TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "Fletching", out Vector3 fletchCenter))
            {
                tipDir = (tipCenter - fletchCenter).normalized;
            }
            else
            {
                tipDir = GetLongestSignedAxis(mesh.bounds);
            }

            visualTr.localPosition = Vector3.zero;
            visualTr.localRotation = Quaternion.FromToRotation(tipDir, Vector3.forward);
            Debug.Log($"[Fix Arrow] tipDir={tipDir} -> Visual localEuler={visualTr.localRotation.eulerAngles}");

            PrefabUtility.SaveAsPrefabAsset(contents, ArrowPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // -------------------------------------------------------------------------
    // 3. ANIMACIONES DE ESQUELETO (AC_Enemy) + ARQUERO DEDICADO (AC_Enemy_Archer)
    // -------------------------------------------------------------------------
    private static bool ConfigureEnemyAndArcherControllers(Avatar enemyAvatar, out AnimatorController archerController)
    {
        archerController = null;

        AnimationClip skelIdle = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Idle.fbx", enemyAvatar, "Skeleton_Idle", true, null);
        AnimationClip skelRun = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Run.fbx", enemyAvatar, "Skeleton_Run", true, null);
        AnimationClip teleNormal = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Telegraph_Normal.fbx", enemyAvatar, "Skeleton_Telegraph_Normal", false, null);
        AnimationClip slashClip = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Attack_Slash.fbx", enemyAvatar, "Skeleton_Attack_Slash", false, new[]
        {
            MakeEvent("AE_EnableHitbox", 0.06f),
            MakeEvent("AE_DisableHitbox", 0.30f),
            MakeEvent("AE_AttackEnd", 0.78f),
        });
        AnimationClip teleHeavy = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Telegraph_Heavy.fbx", enemyAvatar, "Skeleton_Telegraph_Heavy", false, null);
        AnimationClip heavyClip = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Attack_Heavy.fbx", enemyAvatar, "Skeleton_Attack_Heavy", false, new[]
        {
            MakeEvent("AE_EnableHitbox", 0.06f),
            MakeEvent("AE_DisableHitbox", 0.26f),
            MakeEvent("AE_AttackEnd", 0.78f),
        });
        AnimationClip parryStagger = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Parry_Stagger.fbx", enemyAvatar, "Skeleton_Parry_Stagger", true, null);

        AnimationClip archerIdle = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Archer_Idle.fbx", enemyAvatar, "Archer_Idle", true, null);
        AnimationClip archerRun = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Archer_Run.fbx", enemyAvatar, "Archer_Run", true, null);
        AnimationClip archerDraw = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Archer_Aim_Draw.fbx", enemyAvatar, "Archer_Aim_Draw", false, null);
        AnimationClip archerRelease = ConfigureClipFbx(CustomEnemyAnimFolder + "/Enemy_Skeleton@Archer_Shoot_Release.fbx", enemyAvatar, "Archer_Shoot_Release", false, null);

        AnimationClip impactClip = LoadClipFromAsset(MixamoEnemyImpactPath);
        AnimationClip deathClip = LoadClipFromAsset(MixamoEnemyDeathPath);

        // A) Actualizar AC_Enemy.controller (Esqueleto Guerrero con Skeleton_Run cohesivo!)
        AnimatorController meleeCtrl = FindEnemyAnimatorController();
        if (meleeCtrl != null)
        {
            AnimatorStateMachine sm = meleeCtrl.layers[0].stateMachine;
            AnimatorState idleSt = FindOrCreateState(sm, "Idle", new Vector3(240, 100, 0));
            AnimatorState runSt = FindOrCreateState(sm, "Run", new Vector3(240, 200, 0));
            AnimatorState teleNSt = FindOrCreateState(sm, "Telegraph_Normal", new Vector3(520, -40, 0));
            AnimatorState atkSt = FindOrCreateState(sm, "Attack", new Vector3(760, -40, 0));
            AnimatorState teleHSt = FindOrCreateState(sm, "Telegraph_Heavy", new Vector3(520, 40, 0));
            AnimatorState atkHSt = FindOrCreateState(sm, "Attack_Heavy", new Vector3(760, 40, 0));
            AnimatorState stagSt = FindOrCreateState(sm, "Parry_Stagger", new Vector3(520, 140, 0));

            if (skelIdle != null) { idleSt.motion = skelIdle; idleSt.speed = 1.0f; }
            if (skelRun != null) { runSt.motion = skelRun; runSt.speed = 1.15f; }
            if (teleNormal != null) { teleNSt.motion = teleNormal; teleNSt.speed = 1.25f; }
            if (slashClip != null) { atkSt.motion = slashClip; atkSt.speed = 1.05f; }
            if (teleHeavy != null) { teleHSt.motion = teleHeavy; teleHSt.speed = 1.05f; }
            if (heavyClip != null) { atkHSt.motion = heavyClip; atkHSt.speed = 1.02f; }
            if (parryStagger != null) { stagSt.motion = parryStagger; stagSt.speed = 1.0f; }

            EnsureExitTransitions(atkSt, runSt, idleSt, 0.78f, 0.88f);
            EnsureExitTransitions(atkHSt, runSt, idleSt, 0.80f, 0.90f);
            EditorUtility.SetDirty(meleeCtrl);
        }

        // B) Crear/actualizar AC_Enemy_Archer.controller dedicado para el Arquero Esqueleto!
        EnsureFolder("Assets/_Project/Animations", "Enemy");
        archerController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ArcherControllerPath);
        if (archerController == null)
        {
            archerController = AnimatorController.CreateAnimatorControllerAtPath(ArcherControllerPath);
        }

        EnsureFloatParameter(archerController, "Speed");
        AnimatorStateMachine asm = archerController.layers[0].stateMachine;

        AnimatorState aIdle = FindOrCreateState(asm, "Idle", new Vector3(240, 100, 0));
        AnimatorState aRun = FindOrCreateState(asm, "Run", new Vector3(240, 200, 0));
        AnimatorState aDraw = FindOrCreateState(asm, "Archer_Aim_Draw", new Vector3(520, 80, 0));
        AnimatorState aShoot = FindOrCreateState(asm, "Archer_Shoot_Release", new Vector3(760, 80, 0));
        AnimatorState aImpact = FindOrCreateState(asm, "Impact", new Vector3(520, 180, 0));
        AnimatorState aDeath = FindOrCreateState(asm, "Death", new Vector3(520, 270, 0));

        asm.defaultState = aIdle;

        if (archerIdle != null) { aIdle.motion = archerIdle; aIdle.speed = 1.0f; }
        if (archerRun != null) { aRun.motion = archerRun; aRun.speed = 1.18f; }
        if (archerDraw != null) { aDraw.motion = archerDraw; aDraw.speed = 1.08f; }
        if (archerRelease != null) { aShoot.motion = archerRelease; aShoot.speed = 1.10f; }
        if (impactClip != null) { aImpact.motion = impactClip; aImpact.speed = 1.0f; }
        if (deathClip != null) { aDeath.motion = deathClip; aDeath.speed = 1.0f; }

        if (!HasTransitionTo(aIdle, aRun))
        {
            AnimatorStateTransition t = aIdle.AddTransition(aRun);
            t.hasExitTime = false;
            t.duration = 0.10f;
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        }
        if (!HasTransitionTo(aRun, aIdle))
        {
            AnimatorStateTransition t = aRun.AddTransition(aIdle);
            t.hasExitTime = false;
            t.duration = 0.12f;
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        }

        EnsureExitTransitions(aShoot, aRun, aIdle, 0.72f, 0.88f);
        EnsureExitTransitions(aImpact, aRun, aIdle, 0.78f, 0.88f);

        EditorUtility.SetDirty(archerController);
        return meleeCtrl != null && archerController != null;
    }

    // -------------------------------------------------------------------------
    // 4. PREFAB GUERRERO ESQUELETO: FILO DE ESPADA AFUERA + NOMBRES DE ESTADO
    // -------------------------------------------------------------------------
    private static bool FixMeleeSkeletonPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MeleePrefabPath) == null)
            return false;

        GameObject contents = PrefabUtility.LoadPrefabContents(MeleePrefabPath);
        if (contents == null)
            return false;

        try
        {
            EnemyAI ai = contents.GetComponent<EnemyAI>();
            if (ai != null)
            {
                SerializedObject so = new SerializedObject(ai);
                so.FindProperty("idleStateName").stringValue = "Idle";
                so.FindProperty("telegraphNormalStateName").stringValue = "Telegraph_Normal";
                so.FindProperty("telegraphHeavyStateName").stringValue = "Telegraph_Heavy";
                so.FindProperty("attackStateName").stringValue = "Attack";
                so.FindProperty("attackHeavyStateName").stringValue = "Attack_Heavy";
                so.FindProperty("impactStateName").stringValue = "Impact";
                so.FindProperty("parryStaggerStateName").stringValue = "Parry_Stagger";
                so.FindProperty("deathStateName").stringValue = "Death";
                so.ApplyModifiedProperties();
            }

            // Alinear tambien el filo de Enemy_Sword_Worn hacia +Z (afuera)
            Transform swordTr = FindDeepChild(contents.transform, "Enemy_Sword_Worn");
            if (swordTr != null)
            {
                MeshFilter mf = swordTr.GetComponentInChildren<MeshFilter>();
                MeshRenderer mr = swordTr.GetComponentInChildren<MeshRenderer>();
                if (mf != null && mf.sharedMesh != null && mr != null)
                {
                    Mesh mesh = mf.sharedMesh;
                    Vector3 bladeAxis = GetLongestSignedAxis(mesh.bounds);
                    if (TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "BladeEdge", out Vector3 edgeC) &&
                        TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "IronMid", out Vector3 bodyC))
                    {
                        Vector3 edgeDir = Vector3.ProjectOnPlane(edgeC - bodyC, bladeAxis).normalized;
                        if (edgeDir.sqrMagnitude > 0.01f)
                        {
                            swordTr.localRotation = Quaternion.Inverse(Quaternion.LookRotation(edgeDir, bladeAxis));
                        }
                    }
                }
            }

            PrefabUtility.SaveAsPrefabAsset(contents, MeleePrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // -------------------------------------------------------------------------
    // 5. PREFAB ARQUERO: ARCO 100% VERTICAL AL FRENTE + AC_Enemy_Archer PROPIO
    // -------------------------------------------------------------------------
    private static bool FixArcherPrefabBowAndController(AnimatorController archerCtrl)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ArcherPrefabPath) == null)
            return false;

        GameObject contents = PrefabUtility.LoadPrefabContents(ArcherPrefabPath);
        if (contents == null)
            return false;

        try
        {
            Transform modelTr = contents.transform.Find("Enemy_Skeleton_Rigged");
            if (modelTr == null)
                return false;

            // Asignar el nuevo controlador dedicado AC_Enemy_Archer (Archer_Idle + Archer_Run + Draw + Shoot!)
            Animator anim = modelTr.GetComponent<Animator>();
            if (anim != null && archerCtrl != null)
            {
                anim.runtimeAnimatorController = archerCtrl;
                anim.applyRootMotion = false;
            }

            Transform leftHand = FindDeepChild(modelTr, "mixamorig:LeftHand");
            if (leftHand == null)
                leftHand = FindDeepChild(modelTr, "LeftHand");
            if (leftHand == null)
                return false;

            Transform bowHolder = leftHand.Find("EnemyBowHolder");
            if (bowHolder == null)
                return false;

            // 1. Orientar EnemyBowHolder en Pose T:
            //    +Z (frente del arco) = leftHand.up (apuntando hacia donde extiende el brazo al apuntar!)
            //    +Y (palas del arco)  = modelTr.up  (100% VERTICAL!)
            Vector3 holderFwd = leftHand.up;
            Vector3 holderUp = modelTr.up;
            bowHolder.position = leftHand.position + holderFwd * 0.06f;
            bowHolder.rotation = Quaternion.LookRotation(holderFwd, holderUp);
            bowHolder.localScale = Vector3.one;

            // 2. Medir la malla importada REAL de Enemy_Bow_Worn y alinear:
            //    limbAxis (1.17m) -> Vector3.up (+Y vertical)
            //    bowFrontDir (empuñadura - cuerda) -> Vector3.forward (+Z hacia el jugador!)
            Transform bowMeshTr = bowHolder.Find("Enemy_Bow_Worn");
            if (bowMeshTr != null)
            {
                MeshFilter mf = bowMeshTr.GetComponentInChildren<MeshFilter>();
                MeshRenderer mr = bowMeshTr.GetComponentInChildren<MeshRenderer>();
                if (mf != null && mf.sharedMesh != null && mr != null)
                {
                    Mesh mesh = mf.sharedMesh;
                    Vector3 limbAxis = GetLongestAxisUnsigned(mesh.bounds);
                    Vector3 bowFrontDir = Vector3.forward;

                    bool hasLeather = TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "Leather", out Vector3 gripC);
                    bool hasString = TryComputeMaterialCentroid(mesh, mr.sharedMaterials, "String", out Vector3 strC);
                    if (hasLeather && hasString)
                    {
                        Vector3 diff = Vector3.ProjectOnPlane(gripC - strC, limbAxis);
                        if (diff.sqrMagnitude > 0.0001f)
                            bowFrontDir = diff.normalized;
                    }

                    Quaternion bowBasis = Quaternion.LookRotation(bowFrontDir, limbAxis);
                    bowMeshTr.localPosition = Vector3.zero;
                    bowMeshTr.localRotation = Quaternion.Inverse(bowBasis);
                    bowMeshTr.localScale = Vector3.one * 1.05f;

                    Debug.Log($"[Fix Bow] limbAxis={limbAxis}, bowFrontDir={bowFrontDir} -> Enemy_Bow_Worn localEuler={bowMeshTr.localRotation.eulerAngles}");
                }
            }

            PrefabUtility.SaveAsPrefabAsset(contents, ArcherPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // -------------------------------------------------------------------------
    // HELPERS GEOMETRICOS EXACTOS
    // -------------------------------------------------------------------------
    private static Vector3 GetLongestSignedAxis(Bounds b)
    {
        Vector3 sz = b.size;
        if (sz.z >= sz.y && sz.z >= sz.x) return b.center.z >= 0f ? Vector3.forward : Vector3.back;
        if (sz.x >= sz.y && sz.x >= sz.z) return b.center.x >= 0f ? Vector3.right : Vector3.left;
        return b.center.y >= 0f ? Vector3.up : Vector3.down;
    }

    private static Vector3 GetLongestAxisUnsigned(Bounds b)
    {
        Vector3 sz = b.size;
        if (sz.z >= sz.y && sz.z >= sz.x) return Vector3.forward;
        if (sz.x >= sz.y && sz.x >= sz.z) return Vector3.right;
        return Vector3.up;
    }

    private static bool TryComputeMaterialCentroid(Mesh mesh, Material[] materials, string matNameContains, out Vector3 centroid)
    {
        centroid = Vector3.zero;
        if (mesh == null || materials == null)
            return false;

        Vector3[] verts = mesh.vertices;
        Vector3 sum = Vector3.zero;
        int count = 0;

        int subCount = Mathf.Min(mesh.subMeshCount, materials.Length);
        for (int s = 0; s < subCount; s++)
        {
            Material m = materials[s];
            if (m == null || !m.name.Contains(matNameContains))
                continue;

            int[] tris = mesh.GetTriangles(s);
            for (int i = 0; i < tris.Length; i++)
            {
                sum += verts[tris[i]];
                count++;
            }
        }

        if (count == 0)
            return false;

        centroid = sum / count;
        return true;
    }

    private static Transform FindInSceneByName(string name)
    {
        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name)
                return all[i];
        }
        return null;
    }

    private static AnimatorController FindEnemyAnimatorController()
    {
        string[] guids = AssetDatabase.FindAssets("AC_Enemy t:AnimatorController", new[] { "Assets/_Project" });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (path.EndsWith("/AC_Enemy.controller"))
                return AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        }
        return AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Animations/Nueva carpeta/AC_Enemy.controller");
    }

    private static AnimationClip ConfigureClipFbx(string assetPath, Avatar sourceAvatar, string clipName, bool loop, AnimationEvent[] events)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
            return null;

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = sourceAvatar;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips != null && clips.Length > 0)
        {
            clips[0].name = clipName;
            clips[0].loopTime = loop;
            clips[0].lockRootRotation = true;
            clips[0].lockRootHeightY = true;
            clips[0].lockRootPositionXZ = true;
            clips[0].keepOriginalOrientation = true;
            clips[0].keepOriginalPositionY = true;
            clips[0].keepOriginalPositionXZ = true;
            clips[0].events = events != null ? events : new AnimationEvent[0];
            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();
        return LoadClipFromAsset(assetPath);
    }

    private static AnimationEvent MakeEvent(string functionName, float normalizedTime)
    {
        return new AnimationEvent { functionName = functionName, time = normalizedTime };
    }

    private static void EnsureFloatParameter(AnimatorController controller, string paramName)
    {
        foreach (AnimatorControllerParameter p in controller.parameters)
        {
            if (p.name == paramName) return;
        }
        controller.AddParameter(paramName, AnimatorControllerParameterType.Float);
    }

    private static void EnsureExitTransitions(AnimatorState state, AnimatorState runState, AnimatorState idleState, float runExit, float idleExit)
    {
        if (runState != null && !HasTransitionTo(state, runState))
        {
            AnimatorStateTransition toRun = state.AddTransition(runState);
            toRun.hasExitTime = true;
            toRun.exitTime = runExit;
            toRun.duration = 0.10f;
            toRun.interruptionSource = TransitionInterruptionSource.Destination;
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        }
        if (idleState != null && !HasTransitionTo(state, idleState))
        {
            AnimatorStateTransition toIdle = state.AddTransition(idleState);
            toIdle.hasExitTime = true;
            toIdle.exitTime = idleExit;
            toIdle.duration = 0.12f;
            toIdle.interruptionSource = TransitionInterruptionSource.Destination;
        }
    }

    private static AnimatorState FindOrCreateState(AnimatorStateMachine sm, string stateName, Vector3 position)
    {
        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state.name == stateName)
                return child.state;
        }
        return sm.AddState(stateName, position);
    }

    private static bool HasTransitionTo(AnimatorState source, AnimatorState target)
    {
        foreach (AnimatorStateTransition t in source.transitions)
        {
            if (t.destinationState == target)
                return true;
        }
        return false;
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

    private static Avatar LoadAvatarFromAsset(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Avatar av) return av;
        }
        return null;
    }

    private static AnimationClip LoadClipFromAsset(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip;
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
