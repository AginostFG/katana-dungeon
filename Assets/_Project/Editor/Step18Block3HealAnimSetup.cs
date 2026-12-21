using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class Step18Block3HealAnimSetup
{
    private const string HealFbxPath = "Assets/_Project/Animations/Player/Custom/Player_Hero@Katana_Heal_Smash.fbx";
    private const string PlayerAnimatorPath = "Assets/_Project/Animations/Player/AC_Player.controller";
    private const string PlayerRiggedPath = "Assets/_Project/Models/Player/Player_Hero_Rigged.fbx";
    private const string FlaskModelPath = "Assets/_Project/Models/Environment/Prop_HealPickup.fbx";
    private const string HealSmashSfxPath = "Assets/_Project/Audio/sfx_heal_smash.wav";
    private const string HealVfxMatPath = "Assets/_Project/Materials/VFX/Mat_VFX_Heal.mat";

    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string GymScenePath = "Assets/_Project/Scenes/Gym_Combate.unity";

    [MenuItem("Tools/KatanaDungeon/Aplicar Lavado de Cara Bloque 3 (Curacion Estrellando Frasco)")]
    public static void ApplyBlock3HealAnimation()
    {
        AssetDatabase.Refresh();

        Avatar heroAvatar = LoadAvatarFromAsset(PlayerRiggedPath);
        if (heroAvatar == null)
        {
            Debug.LogError($"[Bloque 3 Anims] No se encontro Avatar en {PlayerRiggedPath}.");
            return;
        }

        // 1. Importar Katana_Heal_Smash.fbx como Humanoid + Animation Events (AE_HealImpact / AE_HealEnd)
        AnimationClip healClip = ConfigureHealClipFbx(heroAvatar);
        if (healClip == null)
        {
            Debug.LogError($"[Bloque 3 Anims] No se pudo cargar {HealFbxPath}. Espera a que Unity importe el FBX.");
            return;
        }

        // 2. Añadir estado Katana_Heal_Smash a AC_Player.controller
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerAnimatorPath);
        if (controller == null)
        {
            Debug.LogError($"[Bloque 3 Anims] No se encontro {PlayerAnimatorPath}.");
            return;
        }

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = FindOrCreateState(sm, "Great Sword Idle", new Vector3(240, 110, 0));
        AnimatorState runState = FindOrCreateState(sm, "Great Sword Run", new Vector3(240, 210, 0));
        AnimatorState healState = FindOrCreateState(sm, "Katana_Heal_Smash", new Vector3(780, -60, 0));

        healState.motion = healClip;
        healState.speed = 1.15f;

        if (!HasTransitionTo(healState, runState))
        {
            AnimatorStateTransition toRun = healState.AddTransition(runState);
            toRun.hasExitTime = true;
            toRun.exitTime = 0.72f;
            toRun.duration = 0.08f;
            toRun.interruptionSource = TransitionInterruptionSource.Destination;
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        }

        if (!HasTransitionTo(healState, idleState))
        {
            AnimatorStateTransition toIdle = healState.AddTransition(idleState);
            toIdle.hasExitTime = true;
            toIdle.exitTime = 0.88f;
            toIdle.duration = 0.10f;
            toIdle.interruptionSource = TransitionInterruptionSource.Destination;
        }

        EditorUtility.SetDirty(controller);

        // 3. Configurar frasco en mano izquierda, onda expansiva de suelo y SFX de cristal en Arena_Mazmorra (y Gym)
        string originalScenePath = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.SaveOpenScenes();

        GameObject flaskModel = AssetDatabase.LoadAssetAtPath<GameObject>(FlaskModelPath);
        AudioClip smashClip = AssetDatabase.LoadAssetAtPath<AudioClip>(HealSmashSfxPath);
        Material healMat = AssetDatabase.LoadAssetAtPath<Material>(HealVfxMatPath);

        int scenesUpdated = 0;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) != null)
        {
            if (ConfigureScene(ArenaScenePath, flaskModel, smashClip, healMat))
                scenesUpdated++;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GymScenePath) != null)
        {
            if (ConfigureScene(GymScenePath, flaskModel, smashClip, healMat))
                scenesUpdated++;
        }

        string reopenPath = !string.IsNullOrEmpty(originalScenePath) ? originalScenePath : ArenaScenePath;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(reopenPath) != null)
            EditorSceneManager.OpenScene(reopenPath, OpenSceneMode.Single);

        AssetDatabase.SaveAssets();

        Debug.Log(
            $"[Lavado de Cara — Bloque 3] ¡Curacion estrellando frasco lista en AC_Player y {scenesUpdated} escena(s)!\n" +
            "- Animacion Katana_Heal_Smash con eventos AE_HealImpact (F11) y AE_HealEnd (F16).\n" +
            "- Frasco esmeralda visible en la mano izquierda al alzarlo y desaparece al estrellarse.\n" +
            "- Onda expansiva radial en el suelo (HealGroundWaveVFX) + sonido de cristal y rafaga (sfx_heal_smash.wav).\n" +
            "¡Dale a Play, recibe un golpe y pulsa [E] para probarlo!"
        );
    }

    private static bool ConfigureScene(string scenePath, GameObject flaskModel, AudioClip smashClip, Material healMat)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        PlayerHealing healing = Object.FindAnyObjectByType<PlayerHealing>();
        if (healing == null)
            return false;

        // A) Adjuntar prop visual HealHandFlask a mixamorig:LeftHand del heroe
        GameObject handFlaskGo = null;
        Transform leftHand = FindDeepChild(healing.transform, "mixamorig:LeftHand");
        if (leftHand == null)
            leftHand = FindDeepChild(healing.transform, "LeftHand");

        if (leftHand != null && flaskModel != null)
        {
            Transform oldHolder = leftHand.Find("HealHandFlask");
            if (oldHolder != null)
                Object.DestroyImmediate(oldHolder.gameObject);

            handFlaskGo = PrefabUtility.InstantiatePrefab(flaskModel, leftHand) as GameObject;
            if (handFlaskGo != null)
            {
                handFlaskGo.name = "HealHandFlask";
                handFlaskGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                handFlaskGo.transform.localRotation = Quaternion.identity;
                handFlaskGo.transform.localScale = Vector3.one * 0.58f;

                Collider[] cols = handFlaskGo.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null)
                        Object.DestroyImmediate(cols[i]);
                }

                handFlaskGo.SetActive(false);
            }
        }

        SerializedObject hSO = new SerializedObject(healing);
        hSO.FindProperty("healStateName").stringValue = "Katana_Heal_Smash";
        hSO.FindProperty("handFlaskVisual").objectReferenceValue = handFlaskGo;
        hSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(healing);

        // B) Crear onda expansiva radial en el suelo (HealGroundWaveVFX) en CombatVFXController
        CombatVFXController vfx = Object.FindAnyObjectByType<CombatVFXController>();
        if (vfx != null)
        {
            Transform oldWave = vfx.transform.Find("HealGroundWaveVFX");
            if (oldWave != null)
                Object.DestroyImmediate(oldWave.gameObject);

            GameObject waveGo = new GameObject("HealGroundWaveVFX");
            waveGo.transform.SetParent(vfx.transform, false);

            ParticleSystem ps = waveGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.duration = 0.65f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.32f, 1.00f, 0.66f, 1f),
                new Color(0.92f, 1.00f, 0.55f, 1f)
            );
            main.gravityModifier = 0.08f;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = false;

            // EmitBurst orienta t.forward hacia Vector3.up, por lo que el plano XY local del Circle ya es horizontal al ras del suelo!
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.14f;
            shape.radiusThickness = 0.05f;
            shape.rotation = Vector3.zero;

            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.22f;
            drag.limit = 1.2f;

            ParticleSystem.SizeOverLifetimeModule sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.55f, 0.72f),
                new Keyframe(1f, 0.0f)
            ));

            ParticleSystemRenderer rend = waveGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
                if (healMat != null)
                    rend.sharedMaterial = healMat;
            }

            SerializedObject vSO = new SerializedObject(vfx);
            vSO.FindProperty("healGroundWaveVfx").objectReferenceValue = ps;
            vSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(vfx);
        }

        // C) Conectar sfx_heal_smash.wav en CombatAudioController
        CombatAudioController audio = Object.FindAnyObjectByType<CombatAudioController>();
        if (audio != null && smashClip != null)
        {
            SerializedObject aSO = new SerializedObject(audio);
            aSO.FindProperty("healFlaskClip").objectReferenceValue = smashClip;
            aSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(audio);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    private static AnimationClip ConfigureHealClipFbx(Avatar sourceAvatar)
    {
        ModelImporter importer = AssetImporter.GetAtPath(HealFbxPath) as ModelImporter;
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
            clips[0].name = "Katana_Heal_Smash";
            clips[0].loopTime = false;
            clips[0].lockRootRotation = true;
            clips[0].lockRootHeightY = true;
            clips[0].lockRootPositionXZ = true;
            clips[0].keepOriginalOrientation = true;
            clips[0].keepOriginalPositionY = true;
            clips[0].keepOriginalPositionXZ = true;
            clips[0].events = new[]
            {
                new AnimationEvent { functionName = "AE_HealImpact", time = 0.42f },
                new AnimationEvent { functionName = "AE_HealEnd", time = 0.68f },
            };
            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();
        return LoadClipFromAsset(HealFbxPath);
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
