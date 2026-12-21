using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Step16Block1CombatAnimsSetup
{
    private const string CustomAnimFolder = "Assets/_Project/Animations/Player/Custom";
    private const string PlayerAnimatorPath = "Assets/_Project/Animations/Player/AC_Player.controller";
    private const string PlayerRiggedPath = "Assets/_Project/Models/Player/Player_Hero_Rigged.fbx";
    private const string UpperBodyMaskPath = "Assets/_Project/Animations/Player/Mask_Player_UpperBody.mask";

    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string GymScenePath = "Assets/_Project/Scenes/Gym_Combate.unity";

    private const string IdleFbx = CustomAnimFolder + "/Player_Hero@Katana_Idle.fbx";
    private const string ParryRaiseFbx = CustomAnimFolder + "/Player_Hero@Katana_Parry_Raise.fbx";
    private const string ParryDeflectFbx = CustomAnimFolder + "/Player_Hero@Katana_Parry_Deflect.fbx";
    private const string Slash1Fbx = CustomAnimFolder + "/Player_Hero@Katana_Slash_1.fbx";
    private const string Slash2Fbx = CustomAnimFolder + "/Player_Hero@Katana_Slash_2.fbx";
    private const string Slash3Fbx = CustomAnimFolder + "/Player_Hero@Katana_Slash_3.fbx";
    private const string RiposteFbx = CustomAnimFolder + "/Player_Hero@Katana_Riposte.fbx";
    private const string HitReactFbx = CustomAnimFolder + "/Player_Hero@Katana_HitReact.fbx";

    [MenuItem("Tools/KatanaDungeon/Aplicar Lavado de Cara Bloque 1 (Combate Core Jugador)")]
    public static void ApplyBlock1CombatAnimations()
    {
        AssetDatabase.Refresh();

        Avatar heroAvatar = LoadAvatarFromAsset(PlayerRiggedPath);
        if (heroAvatar == null)
        {
            Debug.LogError($"[Bloque 1 Anims] No se encontro Avatar en {PlayerRiggedPath}.");
            return;
        }

        // 1. Configurar los 8 FBX nuevos como Humanoid (CopyFromOther) + sus Animation Events exactos
        AnimationClip idleClip = ConfigureClipFbx(IdleFbx, heroAvatar, "Katana_Idle", loop: true, events: null);
        AnimationClip parryRaiseClip = ConfigureClipFbx(ParryRaiseFbx, heroAvatar, "Katana_Parry_Raise", loop: false, events: null);
        AnimationClip parryDeflectClip = ConfigureClipFbx(ParryDeflectFbx, heroAvatar, "Katana_Parry_Deflect", loop: false, events: null);

        AnimationClip slash1Clip = ConfigureClipFbx(Slash1Fbx, heroAvatar, "Katana_Slash_1", loop: false, events: new[]
        {
            MakeEvent("AE_EnableHitbox", 0.17f),
            MakeEvent("AE_DisableHitbox", 0.31f),
            MakeEvent("AE_OpenComboWindow", 0.34f),
            MakeEvent("AE_AttackEnd", 0.72f),
        });

        AnimationClip slash2Clip = ConfigureClipFbx(Slash2Fbx, heroAvatar, "Katana_Slash_2", loop: false, events: new[]
        {
            MakeEvent("AE_EnableHitbox", 0.15f),
            MakeEvent("AE_DisableHitbox", 0.30f),
            MakeEvent("AE_OpenComboWindow", 0.33f),
            MakeEvent("AE_AttackEnd", 0.74f),
        });

        AnimationClip slash3Clip = ConfigureClipFbx(Slash3Fbx, heroAvatar, "Katana_Slash_3", loop: false, events: new[]
        {
            MakeEvent("AE_EnableHitbox", 0.21f),
            MakeEvent("AE_DisableHitbox", 0.35f),
            MakeEvent("AE_AttackEnd", 0.76f),
        });

        AnimationClip riposteClip = ConfigureClipFbx(RiposteFbx, heroAvatar, "Katana_Riposte", loop: false, events: new[]
        {
            MakeEvent("AE_EnableHitbox", 0.16f),
            MakeEvent("AE_DisableHitbox", 0.33f),
            MakeEvent("AE_AttackEnd", 0.72f),
        });

        AnimationClip hitReactClip = ConfigureClipFbx(HitReactFbx, heroAvatar, "Katana_HitReact", loop: false, events: null);

        if (idleClip == null || parryRaiseClip == null || parryDeflectClip == null ||
            slash1Clip == null || slash2Clip == null || slash3Clip == null ||
            riposteClip == null || hitReactClip == null)
        {
            Debug.LogError("[Bloque 1 Anims] Faltan clips en Assets/_Project/Animations/Player/Custom/. Verifica que Unity haya terminado de importar los 8 FBX.");
            return;
        }

        // 2. Crear AvatarMask UpperBody para Hit React no bloqueante
        AvatarMask upperMask = CreateOrUpdateUpperBodyMask();

        // 3. Actualizar AC_Player.controller (preservando nombres de estados Idle/Run/Blocking para 100% compatibilidad)
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerAnimatorPath);
        if (controller == null)
        {
            Debug.LogError($"[Bloque 1 Anims] No se encontro {PlayerAnimatorPath}.");
            return;
        }

        UpdatePlayerAnimatorController(
            controller,
            idleClip, parryRaiseClip, parryDeflectClip,
            slash1Clip, slash2Clip, slash3Clip, riposteClip,
            hitReactClip, upperMask
        );

        // 4. Actualizar PlayerCombat y PlayerParry en Arena_Mazmorra (y Gym_Combate si existe)
        string originalScenePath = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.SaveOpenScenes();

        int scenesUpdated = 0;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) != null)
        {
            if (UpdatePlayerInScene(ArenaScenePath))
                scenesUpdated++;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GymScenePath) != null)
        {
            if (UpdatePlayerInScene(GymScenePath))
                scenesUpdated++;
        }

        // Volver a dejar abierta Arena_Mazmorra (o la escena original del usuario)
        string reopenPath = !string.IsNullOrEmpty(originalScenePath) ? originalScenePath : ArenaScenePath;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(reopenPath) != null)
            EditorSceneManager.OpenScene(reopenPath, OpenSceneMode.Single);

        AssetDatabase.SaveAssets();

        Debug.Log(
            $"[Lavado de Cara — Bloque 1] ¡Aplicado con exito en AC_Player y {scenesUpdated} escena(s)!\n" +
            "- Idle Chudan-no-kamae (Katana_Idle) activo tambien en MainMenu.\n" +
            "- Parry activo (Katana_Parry_Raise) + Reaccion de Choque/Desvio (Katana_Parry_Deflect).\n" +
            "- Combo fluido de 3 tajos (Katana_Slash_1 -> 2 -> 3) + Riposte dedicado (Katana_Riposte) con todos sus Animation Events.\n" +
            "- Hit React en capa UpperBody (sin congelar movimiento ni bloquear Parry/Dash).\n" +
            "¡Dale a Play y prueba el nuevo ritmo de combate!"
        );
    }

    private static void UpdatePlayerAnimatorController(
        AnimatorController controller,
        AnimationClip idleClip,
        AnimationClip parryRaiseClip,
        AnimationClip parryDeflectClip,
        AnimationClip slash1Clip,
        AnimationClip slash2Clip,
        AnimationClip slash3Clip,
        AnimationClip riposteClip,
        AnimationClip hitReactClip,
        AvatarMask upperMask)
    {
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = FindOrCreateState(sm, "Great Sword Idle", new Vector3(240, 110, 0));
        AnimatorState runState = FindOrCreateState(sm, "Great Sword Run", new Vector3(240, 210, 0));
        AnimatorState parryRaiseState = FindOrCreateState(sm, "Great Sword Blocking", new Vector3(520, -160, 0));
        AnimatorState parryDeflectState = FindOrCreateState(sm, "Katana_Parry_Deflect", new Vector3(780, -160, 0));

        AnimatorState slash1State = FindOrCreateState(sm, "Katana_Slash_1", new Vector3(520, 40, 0));
        AnimatorState slash2State = FindOrCreateState(sm, "Katana_Slash_2", new Vector3(520, 120, 0));
        AnimatorState slash3State = FindOrCreateState(sm, "Katana_Slash_3", new Vector3(520, 200, 0));
        AnimatorState riposteState = FindOrCreateState(sm, "Katana_Riposte", new Vector3(520, 290, 0));

        idleState.motion = idleClip;
        idleState.speed = 1.0f;

        parryRaiseState.motion = parryRaiseClip;
        parryRaiseState.speed = 1.08f;

        parryDeflectState.motion = parryDeflectClip;
        parryDeflectState.speed = 1.05f;

        // Velocidades calibradas para snap explosivo estilo Sekiro / Ghost of Tsushima
        slash1State.motion = slash1Clip;
        slash1State.speed = 1.12f;
        slash1State.tag = "Attack";

        slash2State.motion = slash2Clip;
        slash2State.speed = 1.14f;
        slash2State.tag = "Attack";

        slash3State.motion = slash3Clip;
        slash3State.speed = 1.08f;
        slash3State.tag = "Attack";

        riposteState.motion = riposteClip;
        riposteState.speed = 1.15f;
        riposteState.tag = "Attack";

        // Transiciones de salida limpias hacia Run (si el jugador pulsa WASD) o Idle
        EnsureCombatExitTransitions(parryRaiseState, runState, idleState, runExitTime: 0.68f, idleExitTime: 0.85f);
        EnsureCombatExitTransitions(parryDeflectState, runState, idleState, runExitTime: 0.66f, idleExitTime: 0.86f);
        EnsureCombatExitTransitions(slash1State, runState, idleState, runExitTime: 0.72f, idleExitTime: 0.86f);
        EnsureCombatExitTransitions(slash2State, runState, idleState, runExitTime: 0.72f, idleExitTime: 0.86f);
        EnsureCombatExitTransitions(slash3State, runState, idleState, runExitTime: 0.76f, idleExitTime: 0.88f);
        EnsureCombatExitTransitions(riposteState, runState, idleState, runExitTime: 0.72f, idleExitTime: 0.86f);

        // Capa 1 (UpperBody): Hit React limpio que sacude torso/brazos sin bloquear piernas ni acciones
        SetupHitReactLayer(controller, hitReactClip, upperMask);

        EditorUtility.SetDirty(controller);
    }

    private static void SetupHitReactLayer(AnimatorController controller, AnimationClip hitReactClip, AvatarMask upperMask)
    {
        int layerIndex = -1;
        AnimatorControllerLayer[] layers = controller.layers;
        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i].name == "HitReactLayer")
            {
                layerIndex = i;
                break;
            }
        }

        if (layerIndex < 0)
        {
            AnimatorStateMachine hrSm = new AnimatorStateMachine();
            hrSm.name = "HitReactLayer";
            hrSm.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(hrSm, controller);

            AnimatorControllerLayer newLayer = new AnimatorControllerLayer
            {
                name = "HitReactLayer",
                stateMachine = hrSm,
                defaultWeight = 1.0f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                avatarMask = upperMask
            };
            controller.AddLayer(newLayer);
            layerIndex = controller.layers.Length - 1;
        }

        layers = controller.layers;
        AnimatorControllerLayer hrLayer = layers[layerIndex];
        hrLayer.defaultWeight = 1.0f;
        hrLayer.blendingMode = AnimatorLayerBlendingMode.Override;
        hrLayer.avatarMask = upperMask;
        layers[layerIndex] = hrLayer;
        controller.layers = layers;

        AnimatorStateMachine sm = hrLayer.stateMachine;
        AnimatorState emptyState = FindOrCreateState(sm, "Empty", new Vector3(260, 120, 0));
        emptyState.motion = null;
        sm.defaultState = emptyState;

        AnimatorState reactState = FindOrCreateState(sm, "Katana_HitReact", new Vector3(520, 120, 0));
        reactState.motion = hitReactClip;
        reactState.speed = 1.15f;

        if (!HasTransitionTo(reactState, emptyState))
        {
            AnimatorStateTransition back = reactState.AddTransition(emptyState);
            back.hasExitTime = true;
            back.exitTime = 0.78f;
            back.duration = 0.14f;
        }
    }

    private static bool UpdatePlayerInScene(string scenePath)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        PlayerCombat combat = Object.FindAnyObjectByType<PlayerCombat>();
        if (combat == null)
            return false;

        SerializedObject cSO = new SerializedObject(combat);
        SerializedProperty comboProp = cSO.FindProperty("comboAttacks");
        comboProp.arraySize = 3;

        SetAttackData(comboProp.GetArrayElementAtIndex(0), "Katana_Slash_1", 20f, 4.6f, 0.16f, 0.05f, AttackHitboxType.Weapon);
        SetAttackData(comboProp.GetArrayElementAtIndex(1), "Katana_Slash_2", 26f, 5.4f, 0.17f, 0.05f, AttackHitboxType.Weapon);
        SetAttackData(comboProp.GetArrayElementAtIndex(2), "Katana_Slash_3", 38f, 6.8f, 0.22f, 0.05f, AttackHitboxType.Weapon);

        SerializedProperty counterProp = cSO.FindProperty("counterAttack");
        SetAttackData(counterProp, "Katana_Riposte", 50f, 9.2f, 0.22f, 0.04f, AttackHitboxType.Weapon);

        cSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(combat);

        PlayerParry parry = combat.GetComponent<PlayerParry>();
        if (parry != null)
        {
            SerializedObject pSO = new SerializedObject(parry);
            pSO.FindProperty("parryStateName").stringValue = "Great Sword Blocking";
            pSO.FindProperty("parryDeflectStateName").stringValue = "Katana_Parry_Deflect";
            pSO.FindProperty("parryBlendDuration").floatValue = 0.04f;
            pSO.FindProperty("parryDeflectBlendDuration").floatValue = 0.03f;
            pSO.FindProperty("parrySuccessAnimHold").floatValue = 0.28f;
            pSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(parry);
        }

        PlayerHealth health = combat.GetComponent<PlayerHealth>();
        if (health != null)
        {
            SerializedObject hSO = new SerializedObject(health);
            hSO.FindProperty("hitReactStateName").stringValue = "Katana_HitReact";
            hSO.FindProperty("hitReactLayerIndex").intValue = 1;
            hSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(health);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    private static void SetAttackData(
        SerializedProperty prop, string stateName, float damage,
        float lungeSpeed, float lungeDuration, float transitionDuration, AttackHitboxType hitboxType)
    {
        prop.FindPropertyRelative("stateName").stringValue = stateName;
        prop.FindPropertyRelative("damage").floatValue = damage;
        prop.FindPropertyRelative("lungeSpeed").floatValue = lungeSpeed;
        prop.FindPropertyRelative("lungeDuration").floatValue = lungeDuration;
        prop.FindPropertyRelative("transitionDuration").floatValue = transitionDuration;
        prop.FindPropertyRelative("hitboxType").enumValueIndex = (int)hitboxType;
    }

    private static AvatarMask CreateOrUpdateUpperBodyMask()
    {
        AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
        }

        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);

        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);

        EditorUtility.SetDirty(mask);
        return mask;
    }

    private static AnimationClip ConfigureClipFbx(string assetPath, Avatar sourceAvatar, string clipName, bool loop, AnimationEvent[] events)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Bloque 1 Anims] No se encontro FBX: {assetPath}");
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

    private static void EnsureCombatExitTransitions(AnimatorState state, AnimatorState runState, AnimatorState idleState, float runExitTime, float idleExitTime)
    {
        if (runState != null && !HasTransitionTo(state, runState))
        {
            AnimatorStateTransition toRun = state.AddTransition(runState);
            toRun.hasExitTime = true;
            toRun.exitTime = runExitTime;
            toRun.duration = 0.08f;
            toRun.interruptionSource = TransitionInterruptionSource.Destination;
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        }

        if (idleState != null && !HasTransitionTo(state, idleState))
        {
            AnimatorStateTransition toIdle = state.AddTransition(idleState);
            toIdle.hasExitTime = true;
            toIdle.exitTime = idleExitTime;
            toIdle.duration = 0.10f;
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
