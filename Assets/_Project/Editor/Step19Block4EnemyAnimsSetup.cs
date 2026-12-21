using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class Step19Block4EnemyAnimsSetup
{
    private const string CustomEnemyAnimFolder = "Assets/_Project/Animations/Enemy/Custom";
    private const string EnemyRiggedPath = "Assets/_Project/Models/Player/Enemy_Skeleton_Rigged.fbx";
    private const string ArcherPrefabPath = "Assets/_Project/Prefabs/Enemy_Skeleton_Archer.prefab";

    private const string IdleFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Idle.fbx";
    private const string TeleNormalFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Telegraph_Normal.fbx";
    private const string SlashFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Attack_Slash.fbx";
    private const string TeleHeavyFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Telegraph_Heavy.fbx";
    private const string AttackHeavyFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Attack_Heavy.fbx";
    private const string ParryStaggerFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Skeleton_Parry_Stagger.fbx";
    private const string ArcherDrawFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Archer_Aim_Draw.fbx";
    private const string ArcherReleaseFbx = CustomEnemyAnimFolder + "/Enemy_Skeleton@Archer_Shoot_Release.fbx";

    [MenuItem("Tools/KatanaDungeon/Aplicar Lavado de Cara Bloque 4 (Enemigos y Arquero)")]
    public static void ApplyBlock4EnemyAnimations()
    {
        AssetDatabase.Refresh();

        Avatar enemyAvatar = LoadAvatarFromAsset(EnemyRiggedPath);
        if (enemyAvatar == null)
        {
            Debug.LogError($"[Bloque 4 Anims] No se encontro Avatar en {EnemyRiggedPath}.");
            return;
        }

        // 1. Configurar los 8 FBX exclusivos de enemigos como Humanoid + sus Animation Events exactos
        AnimationClip idleClip = ConfigureClipFbx(IdleFbx, enemyAvatar, "Skeleton_Idle", loop: true, events: null);
        AnimationClip teleNormalClip = ConfigureClipFbx(TeleNormalFbx, enemyAvatar, "Skeleton_Telegraph_Normal", loop: false, events: null);
        AnimationClip slashClip = ConfigureClipFbx(SlashFbx, enemyAvatar, "Skeleton_Attack_Slash", loop: false, events: new[]
        {
            MakeEvent("AE_EnableHitbox", 0.11f),
            MakeEvent("AE_DisableHitbox", 0.29f),
            MakeEvent("AE_AttackEnd", 0.78f),
        });

        AnimationClip teleHeavyClip = ConfigureClipFbx(TeleHeavyFbx, enemyAvatar, "Skeleton_Telegraph_Heavy", loop: false, events: null);
        AnimationClip heavyClip = ConfigureClipFbx(AttackHeavyFbx, enemyAvatar, "Skeleton_Attack_Heavy", loop: false, events: new[]
        {
            MakeEvent("AE_EnableHitbox", 0.13f),
            MakeEvent("AE_DisableHitbox", 0.30f),
            MakeEvent("AE_AttackEnd", 0.78f),
        });

        AnimationClip parryStaggerClip = ConfigureClipFbx(ParryStaggerFbx, enemyAvatar, "Skeleton_Parry_Stagger", loop: true, events: null);
        AnimationClip archerDrawClip = ConfigureClipFbx(ArcherDrawFbx, enemyAvatar, "Archer_Aim_Draw", loop: false, events: null);
        AnimationClip archerReleaseClip = ConfigureClipFbx(ArcherReleaseFbx, enemyAvatar, "Archer_Shoot_Release", loop: false, events: null);

        if (idleClip == null || teleNormalClip == null || slashClip == null ||
            teleHeavyClip == null || heavyClip == null || parryStaggerClip == null ||
            archerDrawClip == null || archerReleaseClip == null)
        {
            Debug.LogError("[Bloque 4 Anims] Faltan clips en Assets/_Project/Animations/Enemy/Custom/. Espera a que Unity importe los 8 FBX.");
            return;
        }

        // 2. Localizar AC_Enemy.controller automaticamente
        AnimatorController enemyController = FindEnemyAnimatorController();
        if (enemyController == null)
        {
            Debug.LogError("[Bloque 4 Anims] No se encontro AC_Enemy.controller en el proyecto.");
            return;
        }

        // 3. Actualizar todos los estados y transiciones de AC_Enemy
        AnimatorStateMachine sm = enemyController.layers[0].stateMachine;
        AnimatorState idleState = FindOrCreateState(sm, "Idle", new Vector3(240, 100, 0));
        AnimatorState runState = FindOrCreateState(sm, "Run", new Vector3(240, 200, 0));

        AnimatorState teleNormalState = FindOrCreateState(sm, "Telegraph_Normal", new Vector3(520, -40, 0));
        AnimatorState attackState = FindOrCreateState(sm, "Attack", new Vector3(760, -40, 0));

        AnimatorState teleHeavyState = FindOrCreateState(sm, "Telegraph_Heavy", new Vector3(520, 40, 0));
        AnimatorState attackHeavyState = FindOrCreateState(sm, "Attack_Heavy", new Vector3(760, 40, 0));

        AnimatorState parryStaggerState = FindOrCreateState(sm, "Parry_Stagger", new Vector3(520, 140, 0));

        AnimatorState archerDrawState = FindOrCreateState(sm, "Archer_Aim_Draw", new Vector3(520, 240, 0));
        AnimatorState archerReleaseState = FindOrCreateState(sm, "Archer_Shoot_Release", new Vector3(760, 240, 0));

        idleState.motion = idleClip;
        idleState.speed = 1.0f;

        teleNormalState.motion = teleNormalClip;
        teleNormalState.speed = 1.10f;

        attackState.motion = slashClip;
        attackState.speed = 1.05f;

        teleHeavyState.motion = teleHeavyClip;
        teleHeavyState.speed = 1.00f;

        attackHeavyState.motion = heavyClip;
        attackHeavyState.speed = 1.02f;

        parryStaggerState.motion = parryStaggerClip;
        parryStaggerState.speed = 1.0f;

        archerDrawState.motion = archerDrawClip;
        archerDrawState.speed = 1.02f;

        archerReleaseState.motion = archerReleaseClip;
        archerReleaseState.speed = 1.08f;

        EnsureExitTransitions(attackState, runState, idleState, 0.78f, 0.88f);
        EnsureExitTransitions(attackHeavyState, runState, idleState, 0.80f, 0.90f);
        EnsureExitTransitions(archerReleaseState, runState, idleState, 0.72f, 0.88f);

        EditorUtility.SetDirty(enemyController);

        // 4. Alinear EnemyBowHolder en Enemy_Skeleton_Archer.prefab para que el arco quede 100% VERTICAL al apuntar!
        AlignArcherBowInPrefab();

        AssetDatabase.SaveAssets();

        Debug.Log(
            "[Lavado de Cara — Bloque 4] ¡Animaciones propias de Enemigos y Arquero aplicadas en AC_Enemy!\n" +
            "- Guardia no-muerta (Skeleton_Idle).\n" +
            "- Telegrafiado corporal claro: Espada abierta lateral (Parry!) vs. Espada alzada sobre el craneo (Imparable Rojo -> Dash!).\n" +
            "- Postura rota en bucle (Parry_Stagger) con pecho abierto esperando tu Riposte.\n" +
            "- Arquero Esqueleto ahora tensa su arco vertical al frente (Archer_Aim_Draw) y dispara con retroceso real (Archer_Shoot_Release).\n" +
            "¡Dale a Play en Arena_Mazmorra y disfruta del nuevo combate completo!"
        );
    }

    private static void AlignArcherBowInPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ArcherPrefabPath) == null)
            return;

        GameObject contents = PrefabUtility.LoadPrefabContents(ArcherPrefabPath);
        if (contents == null)
            return;

        try
        {
            Transform modelTr = contents.transform.Find("Enemy_Skeleton_Rigged");
            if (modelTr == null)
                return;

            Transform leftHand = FindDeepChild(modelTr, "mixamorig:LeftHand");
            if (leftHand == null)
                leftHand = FindDeepChild(modelTr, "LeftHand");
            if (leftHand == null)
                return;

            Transform bowHolder = leftHand.Find("EnemyBowHolder");
            if (bowHolder == null)
                return;

            // En pose T: leftHand.up apunta hacia los dedos (+Y_hand); al extender el brazo hacia el jugador,
            // el frente del arco (+Z) queda apuntando recto al jugador y las palas (+Y) quedan 100% VERTICALES!
            Vector3 bowForward = leftHand.up;
            Vector3 bowUp = modelTr.up;
            bowHolder.position = leftHand.position + bowForward * 0.06f;
            bowHolder.rotation = Quaternion.LookRotation(bowForward, bowUp);
            bowHolder.localScale = Vector3.one;

            Transform bowMesh = bowHolder.Find("Enemy_Bow_Worn");
            if (bowMesh != null)
            {
                bowMesh.localPosition = Vector3.zero;
                bowMesh.localRotation = Quaternion.identity;
                bowMesh.localScale = Vector3.one * 1.05f;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, ArcherPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static AnimatorController FindEnemyAnimatorController()
    {
        string[] guids = AssetDatabase.FindAssets("AC_Enemy t:AnimatorController", new[] { "Assets/_Project" });
        if (guids != null && guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ctrl != null)
                return ctrl;
        }
        return AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Animations/Nueva carpeta/AC_Enemy.controller");
    }

    private static AnimationClip ConfigureClipFbx(string assetPath, Avatar sourceAvatar, string clipName, bool loop, AnimationEvent[] events)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Bloque 4 Anims] No se encontro FBX: {assetPath}");
            return null;
        }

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
        return new AnimationEvent
        {
            functionName = functionName,
            time = normalizedTime
        };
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
            if (child.name == targetName)
                return child;

            Transform found = FindDeepChild(child, targetName);
            if (found != null)
                return found;
        }
        return null;
    }

    private static Avatar LoadAvatarFromAsset(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Avatar av)
                return av;
        }
        return null;
    }

    private static AnimationClip LoadClipFromAsset(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
    }
}
