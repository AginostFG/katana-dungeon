using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Step5CombatSetup
{
    private const string Slash1Path = "Assets/_Project/Animations/Player/Kachujin G Rosales@Great Sword Slash.fbx";
    private const string Slash2Path = "Assets/_Project/Animations/Player/Kachujin G Rosales@Great Sword Slash2.fbx";
    private const string KickPath = "Assets/_Project/Animations/Player/Kachujin G Rosales@Great Sword Kick.fbx";
    private const string AnimatorPath = "Assets/_Project/Animations/Player/AC_Player.controller";

    [MenuItem("Tools/KatanaDungeon/Configurar Paso 5 (Combate)")]
    public static void ConfigureStep5()
    {
        // 1. Animation Events en los 3 FBX de ataque
        ConfigureClipEvents(Slash1Path, new (float frame, string fn)[]
        {
            (12f, "AE_EnableHitbox"),
            (20f, "AE_OpenComboWindow"),
            (21f, "AE_DisableHitbox"),
            (33f, "AE_AttackEnd")
        });

        ConfigureClipEvents(Slash2Path, new (float frame, string fn)[]
        {
            (16f, "AE_EnableHitbox"),
            (26f, "AE_OpenComboWindow"),
            (28f, "AE_DisableHitbox"),
            (46f, "AE_AttackEnd")
        });

        ConfigureClipEvents(KickPath, new (float frame, string fn)[]
        {
            (14f, "AE_EnableHitbox"),
            (23f, "AE_DisableHitbox"),
            (38f, "AE_AttackEnd")
        });

        // 2. Asegurar Tag = "Attack" en los 3 estados del Animator Controller
        EnsureAttackTagsInAnimator();

        // 3. Configurar componentes y referencias en la escena activa (Player + Hitboxes + Dummy)
        PlayerCombat playerCombat = Object.FindFirstObjectByType<PlayerCombat>();
        if (playerCombat == null)
        {
            Debug.LogError("[Step5CombatSetup] No se encontro ningun objeto con PlayerCombat en la escena activa.");
            return;
        }

        // 3a. Puente PlayerAnimationEvents en el hijo con Animator (Kachujin G Rosales)
        Animator animator = playerCombat.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (animator.GetComponent<PlayerAnimationEvents>() == null)
            {
                Undo.AddComponent<PlayerAnimationEvents>(animator.gameObject);
            }
        }
        else
        {
            Debug.LogWarning("[Step5CombatSetup] No se encontro Animator hijo en Player.");
        }

        // 3b. WeaponHitbox en KatanaHolder/Hoja (o Cube)
        WeaponHitbox weaponHitbox = SetupSwordHitbox(playerCombat.transform);

        // 3c. KickHitbox frontal en Player para el golpe 3 (patada)
        WeaponHitbox kickHitbox = SetupKickHitbox(playerCombat.transform);

        // 3d. Conectar referencias en PlayerCombat
        SerializedObject combatSO = new SerializedObject(playerCombat);
        combatSO.FindProperty("weaponHitbox").objectReferenceValue = weaponHitbox;
        combatSO.FindProperty("kickHitbox").objectReferenceValue = kickHitbox;
        combatSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(playerCombat);

        // 4. Crear TrainingDummy si no existe
        SetupTrainingDummy();

        // 5. Guardar escena y assets
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(playerCombat.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();

        Debug.Log("[Step5CombatSetup] Paso 5 configurado y guardado correctamente. Ya puedes pulsar Play y probar el combo 1-2-3 contra TrainingDummy.");
    }

    private static void ConfigureClipEvents(string assetPath, (float frame, string fn)[] eventSpecs)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Step5CombatSetup] No se encontro el FBX en: {assetPath}");
            return;
        }

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips == null || clips.Length == 0)
        {
            Debug.LogWarning($"[Step5CombatSetup] El FBX no tiene clips de animacion: {assetPath}");
            return;
        }

        ModelImporterClipAnimation clip = clips[0];
        float frameCount = Mathf.Max(1f, clip.lastFrame - clip.firstFrame);

        AnimationEvent[] events = new AnimationEvent[eventSpecs.Length];
        for (int i = 0; i < eventSpecs.Length; i++)
        {
            events[i] = new AnimationEvent
            {
                time = Mathf.Clamp01(eventSpecs[i].frame / frameCount),
                functionName = eventSpecs[i].fn
            };
        }

        clip.loopTime = false;
        clip.lockRootRotation = true;
        clip.lockRootHeightY = true;
        clip.lockRootPositionXZ = true;
        clip.keepOriginalOrientation = true;
        clip.keepOriginalPositionY = true;
        clip.keepOriginalPositionXZ = true;
        clip.events = events;

        clips[0] = clip;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    private static void EnsureAttackTagsInAnimator()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorPath);
        if (controller == null || controller.layers.Length == 0)
            return;

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        string[] attackStates = { "Great Sword Slash", "Great Sword Slash2", "Great Sword Kick" };
        bool dirty = false;

        foreach (ChildAnimatorState child in sm.states)
        {
            foreach (string targetName in attackStates)
            {
                if (child.state.name == targetName && child.state.tag != "Attack")
                {
                    child.state.tag = "Attack";
                    dirty = true;
                }
            }
        }

        if (dirty)
            EditorUtility.SetDirty(controller);
    }

    private static WeaponHitbox SetupSwordHitbox(Transform playerRoot)
    {
        Transform katanaHolder = FindDeepChild(playerRoot, "KatanaHolder");
        if (katanaHolder == null)
        {
            Debug.LogWarning("[Step5CombatSetup] No se encontro 'KatanaHolder' dentro de Player.");
            return null;
        }

        Transform blade = katanaHolder.Find("Hoja") ?? katanaHolder.Find("Cube");
        if (blade == null)
        {
            Debug.LogWarning("[Step5CombatSetup] No se encontro 'Hoja' ni 'Cube' dentro de KatanaHolder.");
            return null;
        }

        if (blade.name == "Cube")
        {
            Undo.RecordObject(blade.gameObject, "Rename Hoja");
            blade.name = "Hoja";
        }

        BoxCollider box = blade.GetComponent<BoxCollider>();
        if (box == null)
            box = Undo.AddComponent<BoxCollider>(blade.gameObject);

        Undo.RecordObject(box, "Configure Sword BoxCollider");
        box.isTrigger = true;
        box.enabled = false;
        box.center = Vector3.zero;
        // La hoja tiene escala (0.025, 1.05, 0.06); esto da un volumen generoso de ~0.10 x 1.10 x 0.18 m.
        box.size = new Vector3(4f, 1.05f, 3f);

        WeaponHitbox hitbox = blade.GetComponent<WeaponHitbox>();
        if (hitbox == null)
            hitbox = Undo.AddComponent<WeaponHitbox>(blade.gameObject);

        Rigidbody rb = blade.GetComponent<Rigidbody>();
        if (rb != null)
        {
            Undo.RecordObject(rb, "Configure Sword Rigidbody");
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        return hitbox;
    }

    private static WeaponHitbox SetupKickHitbox(Transform playerRoot)
    {
        Transform kickTransform = playerRoot.Find("KickHitbox");
        GameObject kickGo;

        if (kickTransform == null)
        {
            kickGo = new GameObject("KickHitbox");
            Undo.RegisterCreatedObjectUndo(kickGo, "Create KickHitbox");
            kickGo.transform.SetParent(playerRoot, false);
            kickGo.transform.localPosition = new Vector3(0f, 0.9f, 0.9f);
            kickGo.transform.localRotation = Quaternion.identity;
            kickGo.transform.localScale = Vector3.one;
        }
        else
        {
            kickGo = kickTransform.gameObject;
        }

        BoxCollider box = kickGo.GetComponent<BoxCollider>();
        if (box == null)
            box = Undo.AddComponent<BoxCollider>(kickGo);

        Undo.RecordObject(box, "Configure Kick BoxCollider");
        box.isTrigger = true;
        box.enabled = false;
        box.center = Vector3.zero;
        box.size = new Vector3(0.9f, 1f, 1.1f);

        WeaponHitbox hitbox = kickGo.GetComponent<WeaponHitbox>();
        if (hitbox == null)
            hitbox = Undo.AddComponent<WeaponHitbox>(kickGo);

        Rigidbody rb = kickGo.GetComponent<Rigidbody>();
        if (rb != null)
        {
            Undo.RecordObject(rb, "Configure Kick Rigidbody");
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        return hitbox;
    }

    private static void SetupTrainingDummy()
    {
        if (Object.FindFirstObjectByType<TrainingDummy>() != null)
            return;

        GameObject dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Undo.RegisterCreatedObjectUndo(dummy, "Create TrainingDummy");
        dummy.name = "TrainingDummy";
        dummy.transform.position = new Vector3(0f, 1f, 3f);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Obstaculos.mat");
        if (mat != null)
        {
            Renderer rend = dummy.GetComponent<Renderer>();
            if (rend != null)
                rend.sharedMaterial = mat;
        }

        Undo.AddComponent<TrainingDummy>(dummy);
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
}
