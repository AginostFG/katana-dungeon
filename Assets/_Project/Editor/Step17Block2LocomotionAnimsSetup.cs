using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class Step17Block2LocomotionAnimsSetup
{
    private const string CustomAnimFolder = "Assets/_Project/Animations/Player/Custom";
    private const string PlayerAnimatorPath = "Assets/_Project/Animations/Player/AC_Player.controller";
    private const string PlayerRiggedPath = "Assets/_Project/Models/Player/Player_Hero_Rigged.fbx";

    private const string IdleFbx = CustomAnimFolder + "/Player_Hero@Katana_Idle.fbx";
    private const string RunFwdFbx = CustomAnimFolder + "/Player_Hero@Katana_Run_Fwd.fbx";
    private const string StrafeLeftFbx = CustomAnimFolder + "/Player_Hero@Katana_Strafe_Left.fbx";
    private const string StrafeRightFbx = CustomAnimFolder + "/Player_Hero@Katana_Strafe_Right.fbx";
    private const string RunBackFbx = CustomAnimFolder + "/Player_Hero@Katana_Run_Back.fbx";
    private const string DashFbx = CustomAnimFolder + "/Player_Hero@Katana_Dash.fbx";

    private const string BlendTreeName = "Locomotion_Move_2D";

    [MenuItem("Tools/KatanaDungeon/Aplicar Lavado de Cara Bloque 2 (Locomocion, Blend Tree y Dash)")]
    public static void ApplyBlock2LocomotionAnimations()
    {
        AssetDatabase.Refresh();

        Avatar heroAvatar = LoadAvatarFromAsset(PlayerRiggedPath);
        if (heroAvatar == null)
        {
            Debug.LogError($"[Bloque 2 Anims] No se encontro Avatar en {PlayerRiggedPath}.");
            return;
        }

        // 1. Configurar los 5 FBX nuevos como Humanoid (CopyFromOther)
        AnimationClip idleClip = LoadClipFromAsset(IdleFbx);
        AnimationClip runFwdClip = ConfigureClipFbx(RunFwdFbx, heroAvatar, "Katana_Run_Fwd", loop: true);
        AnimationClip strafeLeftClip = ConfigureClipFbx(StrafeLeftFbx, heroAvatar, "Katana_Strafe_Left", loop: true);
        AnimationClip strafeRightClip = ConfigureClipFbx(StrafeRightFbx, heroAvatar, "Katana_Strafe_Right", loop: true);
        AnimationClip runBackClip = ConfigureClipFbx(RunBackFbx, heroAvatar, "Katana_Run_Back", loop: true);
        AnimationClip dashClip = ConfigureClipFbx(DashFbx, heroAvatar, "Katana_Dash", loop: false);

        if (runFwdClip == null || strafeLeftClip == null || strafeRightClip == null || runBackClip == null || dashClip == null)
        {
            Debug.LogError("[Bloque 2 Anims] Faltan clips en Assets/_Project/Animations/Player/Custom/. Espera a que Unity importe los 5 FBX y vuelve a intentar.");
            return;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerAnimatorPath);
        if (controller == null)
        {
            Debug.LogError($"[Bloque 2 Anims] No se encontro {PlayerAnimatorPath}.");
            return;
        }

        // 2. Asegurar parametros MoveX y MoveY en AC_Player (manteniendo Speed para compatibilidad total)
        EnsureFloatParameter(controller, "Speed");
        EnsureFloatParameter(controller, "MoveX");
        EnsureFloatParameter(controller, "MoveY");

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = FindOrCreateState(sm, "Great Sword Idle", new Vector3(240, 110, 0));
        AnimatorState runState = FindOrCreateState(sm, "Great Sword Run", new Vector3(240, 210, 0));
        AnimatorState dashState = FindOrCreateState(sm, "Katana_Dash", new Vector3(520, -60, 0));

        // 3. Reconstruir BlendTree 2D direccional limpio dentro del estado Great Sword Run
        RemoveOldBlendTreeSubAsset(controller, BlendTreeName);

        BlendTree moveTree = new BlendTree
        {
            name = BlendTreeName,
            blendType = BlendTreeType.FreeformDirectional2D,
            blendParameter = "MoveX",
            blendParameterY = "MoveY",
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(moveTree, controller);

        if (idleClip != null)
            AddTreeChild(moveTree, idleClip, new Vector2(0f, 0f), 1.0f);

        AddTreeChild(moveTree, runFwdClip, new Vector2(0f, 1f), 1.18f);
        AddTreeChild(moveTree, runBackClip, new Vector2(0f, -1f), 1.12f);
        AddTreeChild(moveTree, strafeLeftClip, new Vector2(-1f, 0f), 1.15f);
        AddTreeChild(moveTree, strafeRightClip, new Vector2(1f, 0f), 1.15f);

        runState.motion = moveTree;
        runState.speed = 1.0f;

        // Afinar velocidad de transicion Idle <-> Run para respuesta seca y fluida
        RefineTransitionDuration(idleState, runState, 0.08f);
        RefineTransitionDuration(runState, idleState, 0.10f);

        // 4. Configurar estado Katana_Dash con salida fluida a Run o Idle tras el impulso
        dashState.motion = dashClip;
        dashState.speed = 1.25f;

        if (!HasTransitionTo(dashState, runState))
        {
            AnimatorStateTransition toRun = dashState.AddTransition(runState);
            toRun.hasExitTime = true;
            toRun.exitTime = 0.54f;
            toRun.duration = 0.08f;
            toRun.interruptionSource = TransitionInterruptionSource.Destination;
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        }

        if (!HasTransitionTo(dashState, idleState))
        {
            AnimatorStateTransition toIdle = dashState.AddTransition(idleState);
            toIdle.hasExitTime = true;
            toIdle.exitTime = 0.78f;
            toIdle.duration = 0.10f;
            toIdle.interruptionSource = TransitionInterruptionSource.Destination;
        }

        EditorUtility.SetDirty(moveTree);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        Debug.Log(
            "[Lavado de Cara — Bloque 2] ¡Locomocion y Dash integrados en AC_Player!\n" +
            "- Sprint atletico con katana a 1 mano (Katana_Run_Fwd).\n" +
            "- Blend Tree 2D direccional (MoveX / MoveY) con Strafe Izq./Der. y Retroceso tactico en Lock-On.\n" +
            "- Animacion propia de Dash rasante (Katana_Dash) conectada a Shift/Espacio sin parpadeo al cancelar combos.\n" +
            "¡Dale a Play y prueba correr libre, esquivar con Dash y rodear enemigos con Lock-On (Tab)!"
        );
    }

    private static void AddTreeChild(BlendTree tree, Motion motion, Vector2 pos, float timeScale)
    {
        ChildMotion[] existing = tree.children;
        ChildMotion[] next = new ChildMotion[existing.Length + 1];
        for (int i = 0; i < existing.Length; i++)
            next[i] = existing[i];

        next[existing.Length] = new ChildMotion
        {
            motion = motion,
            position = pos,
            timeScale = timeScale,
            directBlendParameter = "Speed"
        };
        tree.children = next;
    }

    private static void RemoveOldBlendTreeSubAsset(AnimatorController controller, string treeName)
    {
        string path = AssetDatabase.GetAssetPath(controller);
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is BlendTree bt && bt.name == treeName)
                Object.DestroyImmediate(bt, true);
        }
    }

    private static void EnsureFloatParameter(AnimatorController controller, string paramName)
    {
        AnimatorControllerParameter[] list = controller.parameters;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i].name == paramName)
                return;
        }
        controller.AddParameter(paramName, AnimatorControllerParameterType.Float);
    }

    private static void RefineTransitionDuration(AnimatorState from, AnimatorState to, float duration)
    {
        if (from == null || to == null)
            return;

        AnimatorStateTransition[] transitions = from.transitions;
        for (int i = 0; i < transitions.Length; i++)
        {
            if (transitions[i].destinationState == to)
            {
                transitions[i].duration = duration;
                transitions[i].hasFixedDuration = true;
            }
        }
    }

    private static AnimationClip ConfigureClipFbx(string assetPath, Avatar sourceAvatar, string clipName, bool loop)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Bloque 2 Anims] No se encontro FBX: {assetPath}");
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
            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();
        return LoadClipFromAsset(assetPath);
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
