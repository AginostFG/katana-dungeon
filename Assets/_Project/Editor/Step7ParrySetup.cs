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
            parryIndGo.transform.localPosition = new Vector3(0f, 1.25f, 0.52f);
            parryIndGo.transform.localScale = new Vector3(0.45f, 0.45f, 0.08f);

            Collider col = parryIndGo.GetComponent<Collider>();
            if (col != null)
                Object.DestroyImmediate(col);
        }
        else
        {
            parryIndGo = parryIndTr.gameObject;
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

        // 3. Opcional: si el usuario descargo una animacion de bloqueo (*Block*.fbx), conectarla en AC_Player
        bool wiredBlockClip = TryWireOptionalBlockAnimation();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(playerGo.scene);
        EditorSceneManager.SaveOpenScenes();

        string animNote = wiredBlockClip
            ? $" Se conecto automaticamente el estado '{ParryStateName}' en AC_Player."
            : " (Sin animacion de bloqueo descargada aun: el Parry funciona igual con feedback visual cian/dorado).";

        Debug.Log(
            $"[Step7Setup] ¡Paso 7 (Sistema de Parry) configurado en Player y {enemies.Length} enemigo(s)!{animNote} " +
            "Pulsa Play: Clic Derecho justo antes del golpe del esqueleto para hacer Parry, y luego Clic Izquierdo para Contraataque."
        );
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
        EditorUtility.SetDirty(controller);
        return true;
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
