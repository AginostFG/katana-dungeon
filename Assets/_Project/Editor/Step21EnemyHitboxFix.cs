using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

public static class Step21EnemyHitboxFix
{
    private const string EnemyRiggedPath = "Assets/_Project/Models/Player/Enemy_Skeleton_Rigged.fbx";
    private const string SlashFbxPath = "Assets/_Project/Animations/Enemy/Custom/Enemy_Skeleton@Skeleton_Attack_Slash.fbx";
    private const string HeavyFbxPath = "Assets/_Project/Animations/Enemy/Custom/Enemy_Skeleton@Skeleton_Attack_Heavy.fbx";
    private const string MeleePrefabPath = "Assets/_Project/Prefabs/Enemy_Skeleton.prefab";

    [MenuItem("Tools/KatanaDungeon/Corregir Hitbox y Alcance de Espada del Esqueleto")]
    public static void ApplyEnemyHitboxFix()
    {
        AssetDatabase.Refresh();

        // 1. Reimportar los 2 ataques cuerpo a cuerpo con ventanas de AE_EnableHitbox tempranas
        //    (F4 = 0.10-0.11 es el apice frontal del corte: activar en 0.06 garantiza que cubra todo el barrido!)
        Avatar enemyAvatar = LoadAvatarFromAsset(EnemyRiggedPath);
        AnimationClip slashClip = null;
        AnimationClip heavyClip = null;
        if (enemyAvatar != null)
        {
            slashClip = UpdateClipEvents(SlashFbxPath, enemyAvatar, "Skeleton_Attack_Slash", new[]
            {
                MakeEvent("AE_EnableHitbox", 0.06f),
                MakeEvent("AE_DisableHitbox", 0.30f),
                MakeEvent("AE_AttackEnd", 0.78f),
            });

            heavyClip = UpdateClipEvents(HeavyFbxPath, enemyAvatar, "Skeleton_Attack_Heavy", new[]
            {
                MakeEvent("AE_EnableHitbox", 0.06f),
                MakeEvent("AE_DisableHitbox", 0.26f),
                MakeEvent("AE_AttackEnd", 0.78f),
            });
        }

        // Re-vincular en AC_Enemy por seguridad
        AnimatorController meleeCtrl = FindEnemyAnimatorController();
        if (meleeCtrl != null)
        {
            AnimatorStateMachine sm = meleeCtrl.layers[0].stateMachine;
            foreach (ChildAnimatorState child in sm.states)
            {
                if (child.state.name == "Attack" && slashClip != null)
                    child.state.motion = slashClip;
                else if (child.state.name == "Attack_Heavy" && heavyClip != null)
                    child.state.motion = heavyClip;
            }
            EditorUtility.SetDirty(meleeCtrl);
        }

        // 2. Ampliar y centrar BoxCollider de Enemy_Sword_Worn + calibrar attackRange / lunge en Enemy_Skeleton.prefab
        bool prefabUpdated = UpdateMeleePrefab();

        // 3. Ajustar attackRange en los ScriptableObjects de Guerrero y Acechador para coincidir con el alcance real
        int statsUpdated = 0;
        if (UpdateEnemyStatsAttackRange("EnemyStats_Vanguard", 1.90f)) statsUpdated++;
        if (UpdateEnemyStatsAttackRange("EnemyStats_Flanker", 1.92f)) statsUpdated++;
        if (UpdateEnemyStatsAttackRange("EnemyStats_Champion", 2.15f)) statsUpdated++; // Escala 1.18x -> alcanza bien

        AssetDatabase.SaveAssets();

        Debug.Log(
            "[Fix Hitbox Esqueleto] ¡Calibracion completada!\n" +
            $"- Eventos AE_EnableHitbox adelantados a 0.06 en Slash y Heavy (cubren el apice F4 completo).\n" +
            $"- Enemy_Sword_Worn BoxCollider ampliado (0.42 x 0.42 x 1.14, center.z=-0.58) y EnemyAI con Lunge frontal: {(prefabUpdated ? "OK" : "Revisar")}.\n" +
            $"- Perfiles EnemyStatsSO calibrados ({statsUpdated}/3) + WeaponHitbox con barrido anti-tunneling (OverlapBox + LateUpdate).\n" +
            "¡Prueba en Play sin acercarte extra: el esqueleto ahora conecta sus golpes desde su distancia natural de ataque!"
        );
    }

    private static bool UpdateMeleePrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MeleePrefabPath) == null)
            return false;

        GameObject contents = PrefabUtility.LoadPrefabContents(MeleePrefabPath);
        if (contents == null)
            return false;

        try
        {
            // Asegurar que la espada tiene BoxCollider generoso y alineado a la hoja (-Z en malla importada)
            Transform swordTr = FindDeepChild(contents.transform, "Enemy_Sword_Worn");
            WeaponHitbox swordHitbox = null;
            if (swordTr != null)
            {
                BoxCollider box = swordTr.GetComponent<BoxCollider>();
                if (box != null)
                {
                    box.isTrigger = true;
                    box.enabled = false;
                    // Hoja real va de z=-0.10 a z=-0.90; extendemos levemente hasta -1.15 y ensanchamos a 0.42
                    // para cubrir todo el arco de corte sin huecos ni tunneling.
                    box.size = new Vector3(0.42f, 0.42f, 1.14f);
                    box.center = new Vector3(0f, 0f, -0.58f);
                }

                swordHitbox = swordTr.GetComponent<WeaponHitbox>();
            }

            EnemyAI ai = contents.GetComponent<EnemyAI>();
            if (ai != null)
            {
                SerializedObject so = new SerializedObject(ai);
                so.FindProperty("attackRange").floatValue = 1.90f;
                so.FindProperty("attackLungeSpeed").floatValue = 3.2f;
                so.FindProperty("attackLungeDuration").floatValue = 0.20f;
                so.FindProperty("attackLungeMinDistance").floatValue = 1.10f;
                if (swordHitbox != null)
                    so.FindProperty("attackHitbox").objectReferenceValue = swordHitbox;
                so.ApplyModifiedProperties();
            }

            NavMeshAgent agent = contents.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.stoppingDistance = 1.55f;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, MeleePrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static bool UpdateEnemyStatsAttackRange(string assetName, float newAttackRange)
    {
        string[] guids = AssetDatabase.FindAssets($"{assetName} t:EnemyStatsSO", new[] { "Assets/_Project" });
        if (guids == null || guids.Length == 0)
            return false;

        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        EnemyStatsSO soAsset = AssetDatabase.LoadAssetAtPath<EnemyStatsSO>(path);
        if (soAsset == null)
            return false;

        SerializedObject so = new SerializedObject(soAsset);
        SerializedProperty prop = so.FindProperty("attackRange");
        if (prop != null)
        {
            prop.floatValue = newAttackRange;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(soAsset);
            return true;
        }
        return false;
    }

    private static AnimationClip UpdateClipEvents(string assetPath, Avatar sourceAvatar, string clipName, AnimationEvent[] events)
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
            clips[0].loopTime = false;
            clips[0].lockRootRotation = true;
            clips[0].lockRootHeightY = true;
            clips[0].lockRootPositionXZ = true;
            clips[0].keepOriginalOrientation = true;
            clips[0].keepOriginalPositionY = true;
            clips[0].keepOriginalPositionXZ = true;
            clips[0].events = events;
            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
    }

    private static AnimationEvent MakeEvent(string functionName, float normalizedTime)
    {
        return new AnimationEvent { functionName = functionName, time = normalizedTime };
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
}
