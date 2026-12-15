using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class Step8GameFeelSetup
{
    private const string VfxMatFolder = "Assets/_Project/Materials/VFX";
    private const string AudioFolder = "Assets/_Project/Audio";
    private const string SparkTexPath = "Assets/_Project/Materials/VFX/Tex_VFX_SparkDot.png";

    [MenuItem("Tools/KatanaDungeon/Configurar Paso 8 (Game Feel)")]
    public static void ConfigureStep8GameFeel()
    {
        EnsureFolder("Assets/_Project/Materials", "VFX");
        AssetDatabase.Refresh();

        // 1. Textura radial suave + materiales URP (Alpha blending para alto contraste sobre suelo claro y mazmorra oscura)
        Texture2D sparkTex = EnsureSparkTexture();
        Material parrySparkMat = CreateOrUpdateVfxMaterial("Mat_VFX_ParrySpark", "#FFCC22", sparkTex, additive: false);
        Material hitSparkMat = CreateOrUpdateVfxMaterial("Mat_VFX_HitSpark", "#FF6E1A", sparkTex, additive: false);
        Material playerHurtMat = CreateOrUpdateVfxMaterial("Mat_VFX_PlayerHurt", "#E61E2A", sparkTex, additive: false);
        Material katanaTrailMat = CreateOrUpdateVfxMaterial("Mat_VFX_KatanaTrail", "#FFFFFF", null, additive: false);
        Material dashTrailMat = CreateOrUpdateVfxMaterial("Mat_VFX_DashTrail", "#24C8FF", null, additive: false);

        // 2. Garantizar AudioListener en Main Camera
        if (Camera.main != null && Camera.main.GetComponent<AudioListener>() == null)
        {
            Undo.AddComponent<AudioListener>(Camera.main.gameObject);
        }

        // 3. Configurar CinemachineImpulseListener en FreeLook Camera (sacudida de camara Cinemachine 3)
        bool listenerConfigured = ConfigureCameraImpulseListener();

        // 4. Configurar KatanaTrail en Katana_Hero + DashTrail en Player
        PlayerCombat playerCombat = Object.FindAnyObjectByType<PlayerCombat>();
        PlayerMovement playerMovement = Object.FindAnyObjectByType<PlayerMovement>();
        TrailRenderer katanaTrail = SetupKatanaTrail(playerCombat, katanaTrailMat);
        SetupDashTrail(playerMovement, dashTrailMat);

        // 5. Crear o actualizar GameFeelManager en la escena
        CombatFeedbackManager existing = Object.FindAnyObjectByType<CombatFeedbackManager>();
        GameObject managerGo;
        if (existing != null)
        {
            managerGo = existing.gameObject;
        }
        else
        {
            managerGo = new GameObject("GameFeelManager");
            Undo.RegisterCreatedObjectUndo(managerGo, "Create GameFeelManager");
        }

        HitstopController hitstop = managerGo.GetComponent<HitstopController>() ?? Undo.AddComponent<HitstopController>(managerGo);
        CombatVFXController vfx = managerGo.GetComponent<CombatVFXController>() ?? Undo.AddComponent<CombatVFXController>(managerGo);
        CombatAudioController audio = managerGo.GetComponent<CombatAudioController>() ?? Undo.AddComponent<CombatAudioController>(managerGo);
        CinemachineImpulseSource impulse = managerGo.GetComponent<CinemachineImpulseSource>() ?? Undo.AddComponent<CinemachineImpulseSource>(managerGo);
        CombatFeedbackManager feedback = managerGo.GetComponent<CombatFeedbackManager>() ?? Undo.AddComponent<CombatFeedbackManager>(managerGo);

        // Configurar CinemachineImpulseSource
        Undo.RecordObject(impulse, "Configure CinemachineImpulseSource");
        impulse.ImpulseDefinition = new CinemachineImpulseDefinition
        {
            ImpulseChannel = 1,
            ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump,
            CustomImpulseShape = new AnimationCurve(),
            ImpulseDuration = 0.18f,
            ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform,
            DissipationDistance = 100f,
            DissipationRate = 0.25f,
            PropagationSpeed = 343f
        };
        impulse.DefaultVelocity = new Vector3(0f, -0.35f, 0f);
        EditorUtility.SetDirty(impulse);

        // Crear los 3 sistemas de particulas reutilizables bajo GameFeelManager
        ParticleSystem parryPs = CreateOrUpdateSparkSystem(
            managerGo.transform, "ParrySparkVFX", parrySparkMat,
            startColorA: new Color(1.0f, 0.98f, 0.78f, 1f),
            startColorB: new Color(1.0f, 0.72f, 0.14f, 1f),
            endColor: new Color(1.0f, 0.42f, 0.05f, 0f),
            minSpeed: 6.5f, maxSpeed: 14.5f,
            minSize: 0.05f, maxSize: 0.12f,
            minLife: 0.16f, maxLife: 0.34f,
            gravity: 1.2f, stretchScale: 2.6f
        );

        ParticleSystem hitPs = CreateOrUpdateSparkSystem(
            managerGo.transform, "HitSparkVFX", hitSparkMat,
            startColorA: new Color(1.0f, 0.94f, 0.80f, 1f),
            startColorB: new Color(1.0f, 0.48f, 0.14f, 1f),
            endColor: new Color(0.85f, 0.14f, 0.08f, 0f),
            minSpeed: 4.5f, maxSpeed: 10.5f,
            minSize: 0.04f, maxSize: 0.09f,
            minLife: 0.12f, maxLife: 0.26f,
            gravity: 1.5f, stretchScale: 2.2f
        );

        ParticleSystem hurtPs = CreateOrUpdateSparkSystem(
            managerGo.transform, "PlayerHurtVFX", playerHurtMat,
            startColorA: new Color(1.0f, 0.25f, 0.22f, 1f),
            startColorB: new Color(0.75f, 0.06f, 0.10f, 1f),
            endColor: new Color(0.45f, 0.02f, 0.04f, 0f),
            minSpeed: 3.5f, maxSpeed: 8.5f,
            minSize: 0.05f, maxSize: 0.11f,
            minLife: 0.14f, maxLife: 0.30f,
            gravity: 1.8f, stretchScale: 1.8f
        );

        // Conectar VFX en CombatVFXController
        SerializedObject vfxSO = new SerializedObject(vfx);
        vfxSO.FindProperty("parrySparkVfx").objectReferenceValue = parryPs;
        vfxSO.FindProperty("hitSparkVfx").objectReferenceValue = hitPs;
        vfxSO.FindProperty("playerHurtVfx").objectReferenceValue = hurtPs;
        vfxSO.FindProperty("katanaTrail").objectReferenceValue = katanaTrail;
        vfxSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(vfx);

        // Conectar los 9 clips .wav en CombatAudioController
        int loadedClips = WireAudioClips(audio);

        // Conectar modulos en CombatFeedbackManager
        SerializedObject fbSO = new SerializedObject(feedback);
        fbSO.FindProperty("hitstopController").objectReferenceValue = hitstop;
        fbSO.FindProperty("vfxController").objectReferenceValue = vfx;
        fbSO.FindProperty("audioController").objectReferenceValue = audio;
        fbSO.FindProperty("impulseSource").objectReferenceValue = impulse;
        fbSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(feedback);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(managerGo.scene);
        EditorSceneManager.SaveOpenScenes();

        Debug.Log(
            $"[Step8Setup] ¡Paso 8 (Game Feel) configurado con exito! " +
            $"Hitstop + 3 sistemas de chispas URP + Estela Katana/Dash + " +
            $"{loadedClips}/9 clips de audio + Camera Shake Cinemachine ({(listenerConfigured ? "activo" : "sin camara encontrada")}). " +
            "Pulsa Play para sentir el combate con Parry, chispas, hitstop, camara y sonido."
        );
    }

    private static bool ConfigureCameraImpulseListener()
    {
        CinemachineCamera cmCam = Object.FindAnyObjectByType<CinemachineCamera>();
        if (cmCam == null)
            return false;

        CinemachineImpulseListener listener = cmCam.GetComponent<CinemachineImpulseListener>();
        if (listener == null)
            listener = Undo.AddComponent<CinemachineImpulseListener>(cmCam.gameObject);

        Undo.RecordObject(listener, "Configure CinemachineImpulseListener");
        listener.ChannelMask = -1; // Escucha todos los canales de impulso
        listener.Gain = 1.0f;
        listener.Use2DDistance = false;
        listener.UseCameraSpace = true;
        EditorUtility.SetDirty(listener);
        return true;
    }

    private static TrailRenderer SetupKatanaTrail(PlayerCombat playerCombat, Material trailMat)
    {
        if (playerCombat == null || playerCombat.PrimaryWeaponHitbox == null)
            return null;

        Transform katanaTr = playerCombat.PrimaryWeaponHitbox.transform;
        Transform trailTr = katanaTr.Find("KatanaTrailPoint");
        GameObject trailGo;
        if (trailTr == null)
        {
            trailGo = new GameObject("KatanaTrailPoint");
            Undo.RegisterCreatedObjectUndo(trailGo, "Create KatanaTrailPoint");
            trailGo.transform.SetParent(katanaTr, false);
        }
        else
        {
            trailGo = trailTr.gameObject;
        }

        // Ubicar el punto de estela a ~78% de la hoja usando los bounds reales de la malla
        Vector3 localTipPos = new Vector3(0f, 0.88f, 0f);
        MeshFilter mf = katanaTr.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            Vector3 sz = b.size;
            if (sz.z >= sz.y && sz.z >= sz.x)
                localTipPos = new Vector3(b.center.x, b.center.y, b.center.z >= 0f ? b.max.z * 0.82f : b.min.z * 0.82f);
            else if (sz.x >= sz.y && sz.x >= sz.z)
                localTipPos = new Vector3(b.center.x >= 0f ? b.max.x * 0.82f : b.min.x * 0.82f, b.center.y, b.center.z);
            else
                localTipPos = new Vector3(b.center.x, b.center.y >= 0f ? b.max.y * 0.82f : b.min.y * 0.82f, b.center.z);
        }

        Undo.RecordObject(trailGo.transform, "Position KatanaTrailPoint");
        trailGo.transform.localPosition = localTipPos;
        trailGo.transform.localRotation = Quaternion.identity;

        TrailRenderer tr = trailGo.GetComponent<TrailRenderer>();
        if (tr == null)
            tr = Undo.AddComponent<TrailRenderer>(trailGo);

        Undo.RecordObject(tr, "Configure Katana TrailRenderer");
        tr.time = 0.14f;
        tr.minVertexDistance = 0.03f;
        tr.startWidth = 0.24f;
        tr.endWidth = 0.02f;
        tr.emitting = false;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        if (trailMat != null)
            tr.sharedMaterial = trailMat;

        EditorUtility.SetDirty(tr);
        return tr;
    }

    private static void SetupDashTrail(PlayerMovement playerMovement, Material dashTrailMat)
    {
        if (playerMovement == null)
            return;

        Transform playerTr = playerMovement.transform;
        Transform dashTr = playerTr.Find("DashTrail");
        GameObject dashGo;
        if (dashTr == null)
        {
            dashGo = new GameObject("DashTrail");
            Undo.RegisterCreatedObjectUndo(dashGo, "Create DashTrail");
            dashGo.transform.SetParent(playerTr, false);
        }
        else
        {
            dashGo = dashTr.gameObject;
        }

        Undo.RecordObject(dashGo.transform, "Position DashTrail");
        dashGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        dashGo.transform.localRotation = Quaternion.identity;

        TrailRenderer tr = dashGo.GetComponent<TrailRenderer>();
        if (tr == null)
            tr = Undo.AddComponent<TrailRenderer>(dashGo);

        Undo.RecordObject(tr, "Configure Dash TrailRenderer");
        tr.time = 0.22f;
        tr.minVertexDistance = 0.04f;
        tr.startWidth = 0.42f;
        tr.endWidth = 0.04f;
        tr.emitting = false;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        if (dashTrailMat != null)
            tr.sharedMaterial = dashTrailMat;

        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.65f, 0.95f, 1.0f), 0.0f),
                new GradientColorKey(new Color(0.20f, 0.55f, 0.95f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.65f, 0.0f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        tr.colorGradient = g;
        EditorUtility.SetDirty(tr);

        SerializedObject moveSO = new SerializedObject(playerMovement);
        moveSO.FindProperty("dashTrail").objectReferenceValue = tr;
        moveSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(playerMovement);
    }

    private static int WireAudioClips(CombatAudioController audio)
    {
        SerializedObject so = new SerializedObject(audio);
        int count = 0;

        void Assign(string propName, string fileName)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{fileName}");
            if (clip != null)
            {
                so.FindProperty(propName).objectReferenceValue = clip;
                count++;
            }
            else
            {
                Debug.LogWarning($"[Step8Setup] No se encontro el clip de audio: {AudioFolder}/{fileName}");
            }
        }

        Assign("katanaWhooshClip", "sfx_katana_whoosh.wav");
        Assign("riposteWhooshClip", "sfx_riposte_whoosh.wav");
        Assign("hitSlashClip", "sfx_hit_slash.wav");
        Assign("hitHeavyClip", "sfx_hit_heavy.wav");
        Assign("parryClangClip", "sfx_parry_clang.wav");
        Assign("parryStanceClip", "sfx_parry_stance.wav");
        Assign("dashWhooshClip", "sfx_dash_whoosh.wav");
        Assign("playerHurtClip", "sfx_player_hurt.wav");
        Assign("enemyDeathClip", "sfx_enemy_death.wav");

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);
        return count;
    }

    private static ParticleSystem CreateOrUpdateSparkSystem(
        Transform parent,
        string objName,
        Material mat,
        Color startColorA,
        Color startColorB,
        Color endColor,
        float minSpeed,
        float maxSpeed,
        float minSize,
        float maxSize,
        float minLife,
        float maxLife,
        float gravity,
        float stretchScale)
    {
        Transform existing = parent.Find(objName);
        GameObject go;
        if (existing == null)
        {
            go = new GameObject(objName);
            Undo.RegisterCreatedObjectUndo(go, $"Create {objName}");
            go.transform.SetParent(parent, false);
        }
        else
        {
            go = existing.gameObject;
        }

        ParticleSystem ps = go.GetComponent<ParticleSystem>();
        if (ps == null)
            ps = Undo.AddComponent<ParticleSystem>(go);

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = new ParticleSystem.MinMaxGradient(startColorA, startColorB);
        main.gravityModifier = gravity;
        main.maxParticles = 128;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false; // Emitimos bajo demanda con ps.Emit(count)

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.08f;

        ParticleSystem.ColorOverLifetimeModule colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(startColorA, 0.0f),
                new GradientColorKey(startColorB, 0.35f),
                new GradientColorKey(endColor, 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(1.0f, 0.0f),
                new GradientAlphaKey(0.85f, 0.50f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        ParticleSystem.SizeOverLifetimeModule sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 1.0f),
            new Keyframe(0.55f, 0.72f),
            new Keyframe(1f, 0.0f)
        );
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0.18f;
        drag.limit = 1.5f;

        ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.06f;
            rend.lengthScale = stretchScale;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            if (mat != null)
                rend.sharedMaterial = mat;
        }

        EditorUtility.SetDirty(ps);
        return ps;
    }

    private static Texture2D EnsureSparkTexture()
    {
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(SparkTexPath);
        if (existing != null)
            return existing;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = alpha * alpha * (3f - 2f * alpha); // smoothstep brillante al centro
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);

        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), SparkTexPath);
        File.WriteAllBytes(fullPath, png);
        AssetDatabase.ImportAsset(SparkTexPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(SparkTexPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(SparkTexPath);
    }

    private static Material CreateOrUpdateVfxMaterial(string name, string hex, Texture2D mainTex, bool additive)
    {
        string path = $"{VfxMatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (ColorUtility.TryParseHtmlString(hex, out Color col))
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        }

        if (mainTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
        }

        // Configurar modo Transparente en URP Particles Unlit (segun BaseShaderGUI)
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f); // 2 = Additive, 0 = Alpha
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
