using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Step7ParrySetup
{
    private const string CharMatFolder = "Assets/_Project/Materials/Characters";
    private const string PlayerAnimFolder = "Assets/_Project/Animations/Player";
    private const string PlayerAnimatorPath = "Assets/_Project/Animations/Player/AC_Player.controller";
    private const string PlayerRiggedPath = "Assets/_Project/Models/Player/Player_Hero_Rigged.fbx";
    private const string ParryStateName = "Great Sword Blocking";

    [MenuItem("Tools/KatanaDungeon/Configurar Paso 7 (Sistema de Parry)")]
    public static void ConfigureStep7Parry()
    {
        EnsureFolder("Assets/_Project/Materials", "Characters");

        Material parryMat = CreateOrUpdateEmissiveMaterial(
            "Mat_ParryActive", "#3CE6FF", "#22D4FF", 2.2f
        );
        Material staggerMat = CreateOrUpdateEmissiveMaterial(
            "Mat_ParryStagger", "#FFE033", "#FFCC11", 2.6f
        );

        // 1. Configurar PlayerParry + indicador visual de ventana activa en Player
        PlayerCombat playerCombat = Object.FindAnyObjectByType<PlayerCombat>();
        if (playerCombat == null)
        {
            Debug.LogError("[Step7Setup] No se encontro PlayerCombat en la escena actual.");
            return;
        }

        GameObject playerGo = playerCombat.gameObject;
        PlayerParry playerParry = playerGo.GetComponent<PlayerParry>();
        if (playerParry == null)
            playerParry = Undo.AddComponent<PlayerParry>(playerGo);

        Transform parryIndTr = playerGo.transform.Find("ParryIndicator");
        GameObject parryIndGo;
        if (parryIndTr == null)
        {
            parryIndGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Undo.RegisterCreatedObjectUndo(parryIndGo, "Create ParryIndicator");
            parryIndGo.name = "ParryIndicator";
            parryIndGo.transform.SetParent(playerGo.transform, false);
            parryIndGo.transform.localPosition = new Vector3(0f, 1.28f, 0.45f);
            parryIndGo.transform.localScale = new Vector3(0.24f, 0.24f, 0.05f);

            Collider col = parryIndGo.GetComponent<Collider>();
            if (col != null)
                Object.DestroyImmediate(col);
        }
        else
        {
            parryIndGo = parryIndTr.gameObject;
            Undo.RecordObject(parryIndGo.transform, "Refine ParryIndicator size");
            parryIndGo.transform.localPosition = new Vector3(0f, 1.28f, 0.45f);
            parryIndGo.transform.localScale = new Vector3(0.24f, 0.24f, 0.05f);
        }

        Renderer parryRend = parryIndGo.GetComponent<Renderer>();
        if (parryRend != null && parryMat != null)
            parryRend.sharedMaterial = parryMat;

        parryIndGo.SetActive(false);

        SerializedObject parrySO = new SerializedObject(playerParry);
        parrySO.FindProperty("parryIndicator").objectReferenceValue = parryIndGo;
        parrySO.ApplyModifiedProperties();
        EditorUtility.SetDirty(playerParry);

        // 2. Configurar indicador dorado de Parry Stagger en cada EnemyAI de la escena
        EnemyAI[] enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
        foreach (EnemyAI enemy in enemies)
        {
            Transform staggerTr = enemy.transform.Find("StaggerIndicator");
            GameObject staggerGo;
            if (staggerTr == null)
            {
                staggerGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(staggerGo, "Create StaggerIndicator");
                staggerGo.name = "StaggerIndicator";
                staggerGo.transform.SetParent(enemy.transform, false);
                staggerGo.transform.localPosition = new Vector3(0f, 2.22f, 0f);
                staggerGo.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                staggerGo.transform.localScale = Vector3.one * 0.26f;

                Collider col = staggerGo.GetComponent<Collider>();
                if (col != null)
                    Object.DestroyImmediate(col);
            }
            else
            {
                staggerGo = staggerTr.gameObject;
            }

            Renderer stagRend = staggerGo.GetComponent<Renderer>();
            if (stagRend != null && staggerMat != null)
                stagRend.sharedMaterial = staggerMat;

            staggerGo.SetActive(false);

            SerializedObject aiSO = new SerializedObject(enemy);
            aiSO.FindProperty("staggerIndicator").objectReferenceValue = staggerGo;
            aiSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(enemy);
        }

        // 3. Conectar animacion de Parry (Player_Hero@Great Sword Blocking.fbx o cualquier *Block*.fbx) en AC_Player
        bool wiredBlockClip = TryWireOptionalBlockAnimation();

        // 4. Ajustar camara al hombro estilo Resident Evil Requiem
        bool cameraAdjusted = ConfigureResidentEvilShoulderCamera(playerGo.transform);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(playerGo.scene);
        EditorSceneManager.SaveOpenScenes();

        string animNote = wiredBlockClip
            ? $" Se conecto la animacion '{ParryStateName}' en AC_Player."
            : " (No se encontro clip *Block*.fbx en Assets/_Project/Animations/Player/).";
        string camNote = cameraAdjusted
            ? " Camara al hombro acercada al estilo Resident Evil Requiem."
            : " (No se encontro FreeLook Camera en la escena para ajustar la camara).";

        Debug.Log(
            $"[Step7Setup] ¡Paso 7 (Sistema de Parry) actualizado en Player y {enemies.Length} enemigo(s)!{animNote}{camNote}"
        );
    }

    [MenuItem("Tools/KatanaDungeon/Ajustar Camara al Hombro (Estilo RE Requiem)")]
    public static void MenuConfigureResidentEvilCamera()
    {
        PlayerCombat playerCombat = Object.FindAnyObjectByType<PlayerCombat>();
        Transform playerRoot = playerCombat != null ? playerCombat.transform : null;
        if (ConfigureResidentEvilShoulderCamera(playerRoot))
        {
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[Step7Setup] Camara al hombro estilo Resident Evil Requiem aplicada y escena guardada.");
        }
        else
        {
            Debug.LogWarning("[Step7Setup] No se encontro 'FreeLook Camera' en la escena actual.");
        }
    }

    private static bool ConfigureResidentEvilShoulderCamera(Transform playerRoot)
    {
        // 1. Ajustar altura de CameraTarget a la altura de pecho/hombro del heroe (1.46 m)
        if (playerRoot != null)
        {
            Transform camTarget = playerRoot.Find("CameraTarget");
            if (camTarget != null)
            {
                Undo.RecordObject(camTarget, "Adjust CameraTarget height for RE Requiem OTS");
                camTarget.localPosition = new Vector3(0f, 1.46f, 0f);
                EditorUtility.SetDirty(camTarget);
            }
        }

        // 2. Localizar la camara virtual de Cinemachine 3 (FreeLook Camera o cualquier CinemachineCamera)
        GameObject camGo = GameObject.Find("FreeLook Camera");
        Component cmCamera = null;
        Component orbitalFollow = null;
        Component rotComposer = null;

        if (camGo == null)
        {
            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (mb != null && mb.GetType().Name == "CinemachineCamera")
                {
                    camGo = mb.gameObject;
                    break;
                }
            }
        }

        if (camGo == null)
            return false;

        foreach (Component comp in camGo.GetComponents<Component>())
        {
            if (comp == null) continue;
            string typeName = comp.GetType().Name;
            if (typeName == "CinemachineCamera") cmCamera = comp;
            else if (typeName == "CinemachineOrbitalFollow") orbitalFollow = comp;
            else if (typeName == "CinemachineRotationComposer") rotComposer = comp;
        }

        bool modified = false;

        // Lente cinematografica mas cerrada (FOV 52°, NearClip 0.1 para evitar recortes del hombro)
        if (cmCamera != null)
        {
            Undo.RecordObject(cmCamera, "RE Requiem Lens Settings");
            SerializedObject so = new SerializedObject(cmCamera);
            SetFloatProp(so, "Lens.FieldOfView", 52f);
            SetFloatProp(so, "Lens.NearClipPlane", 0.1f);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(cmCamera);
            modified = true;
        }

        // Orbita cercana al hombro (~1.85 m en lugar de 4 m) y altura de ojos/hombro
        if (orbitalFollow != null)
        {
            Undo.RecordObject(orbitalFollow, "RE Requiem Orbital Distance");
            SerializedObject so = new SerializedObject(orbitalFollow);

            SetFloatProp(so, "Orbits.Top.Radius", 1.55f);
            SetFloatProp(so, "Orbits.Top.Height", 1.35f);

            SetFloatProp(so, "Orbits.Center.Radius", 1.85f);
            SetFloatProp(so, "Orbits.Center.Height", 0.14f);

            SetFloatProp(so, "Orbits.Bottom.Radius", 1.35f);
            SetFloatProp(so, "Orbits.Bottom.Height", -0.58f);

            SetFloatProp(so, "VerticalAxis.Value", 10f);
            SetFloatProp(so, "VerticalAxis.Center", 10f);
            SetVector2Prop(so, "VerticalAxis.Range", new Vector2(-12f, 42f));

            // Damping mas firme y responsivo para combate cercano y parries
            SetVector3Prop(so, "TrackerSettings.PositionDamping", new Vector3(0.12f, 0.15f, 0.12f));

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(orbitalFollow);
            modified = true;
        }

        // Composicion sobre el hombro derecho: heroe en el tercio inferior-izquierdo de pantalla
        if (rotComposer != null)
        {
            Undo.RecordObject(rotComposer, "RE Requiem Shoulder Framing");
            SerializedObject so = new SerializedObject(rotComposer);
            SetVector2Prop(so, "Composition.ScreenPosition", new Vector2(-0.20f, 0.06f));
            SetVector2Prop(so, "Damping", new Vector2(0.15f, 0.15f));
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(rotComposer);
            modified = true;
        }

        EditorSceneManager.MarkSceneDirty(camGo.scene);
        return modified;
    }

    private static void SetFloatProp(SerializedObject so, string propPath, float val)
    {
        SerializedProperty p = so.FindProperty(propPath);
        if (p != null) p.floatValue = val;
    }

    private static void SetVector2Prop(SerializedObject so, string propPath, Vector2 val)
    {
        SerializedProperty p = so.FindProperty(propPath);
        if (p != null) p.vector2Value = val;
    }

    private static void SetVector3Prop(SerializedObject so, string propPath, Vector3 val)
    {
        SerializedProperty p = so.FindProperty(propPath);
        if (p != null) p.vector3Value = val;
    }

    private static bool TryWireOptionalBlockAnimation()
    {
        string[] guids = AssetDatabase.FindAssets("Block t:Model", new[] { PlayerAnimFolder });
        if (guids == null || guids.Length == 0)
            return false;

        string clipFbxPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        if (string.IsNullOrEmpty(clipFbxPath))
            return false;

        ModelImporter importer = AssetImporter.GetAtPath(clipFbxPath) as ModelImporter;
        if (importer != null)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            Avatar playerAvatar = LoadAvatarFromAsset(PlayerRiggedPath);
            if (playerAvatar != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = playerAvatar;
            }

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;

            if (clips != null && clips.Length > 0)
            {
                clips[0].loopTime = false;
                clips[0].lockRootRotation = true;
                clips[0].lockRootHeightY = true;
                clips[0].lockRootPositionXZ = true;
                clips[0].keepOriginalOrientation = true;
                clips[0].keepOriginalPositionY = true;
                clips[0].keepOriginalPositionXZ = true;
                importer.clipAnimations = clips;
            }

            importer.SaveAndReimport();
        }

        AnimationClip blockClip = LoadClipFromAsset(clipFbxPath);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerAnimatorPath);
        if (blockClip == null || controller == null)
            return false;

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState blockState = null;
        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state.name == ParryStateName)
            {
                blockState = child.state;
                break;
            }
        }

        if (blockState == null)
            blockState = sm.AddState(ParryStateName, new Vector3(520, -140, 0));

        blockState.motion = blockClip;

        // Añadir transiciones de salida limpias hacia Run / Idle si aun no existen
        AnimatorState idleState = null;
        AnimatorState runState = null;
        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state.name == "Great Sword Idle") idleState = child.state;
            else if (child.state.name == "Great Sword Run") runState = child.state;
        }

        if (runState != null && !HasTransitionTo(blockState, runState))
        {
            AnimatorStateTransition toRun = blockState.AddTransition(runState);
            toRun.hasExitTime = true;
            toRun.exitTime = 0.72f;
            toRun.duration = 0.10f;
            toRun.interruptionSource = TransitionInterruptionSource.Destination;
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        }

        if (idleState != null && !HasTransitionTo(blockState, idleState))
        {
            AnimatorStateTransition toIdle = blockState.AddTransition(idleState);
            toIdle.hasExitTime = true;
            toIdle.exitTime = 0.85f;
            toIdle.duration = 0.12f;
            toIdle.interruptionSource = TransitionInterruptionSource.Destination;
        }

        EditorUtility.SetDirty(controller);
        return true;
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

    private static Material CreateOrUpdateEmissiveMaterial(string name, string hex, string emissiveHex, float emissionIntensity)
    {
        string path = $"{CharMatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (urpLit != null && mat.shader != urpLit)
        {
            mat.shader = urpLit;
        }

        if (ColorUtility.TryParseHtmlString(hex, out Color baseCol))
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
        }

        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.65f);

        if (ColorUtility.TryParseHtmlString(emissiveHex, out Color emCol))
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", emCol * emissionIntensity);
        }

        EditorUtility.SetDirty(mat);
        return mat;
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

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
