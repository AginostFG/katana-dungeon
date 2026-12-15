using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Step11BuildAndPackage
{
    private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string ArenaScenePath = "Assets/_Project/Scenes/Arena_Mazmorra.unity";
    private const string BuildRootFolder = "Builds";
    private const string BuildSubFolder = "KatanaDungeon_Win64";
    private const string ExeFileName = "KatanaDungeon.exe";
    private const string ZipFileName = "KatanaDungeon_VerticalSlice_Win64.zip";

    [MenuItem("Tools/KatanaDungeon/Compilar Build Windows (.exe) y Empaquetar .zip (Paso 11)")]
    public static void BuildWindowsAndZip()
    {
        // 1. Verificar que existe la escena principal del Vertical Slice y guardar cambios pendientes
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) == null)
        {
            Debug.LogError($"[Step11Build] No se encontro {ArenaScenePath}. Ejecuta primero el Paso 10.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        // 2. Configurar PlayerSettings limpios para el ejecutable de Windows
        PlayerSettings.companyName = "AginostFG";
        PlayerSettings.productName = "Katana Dungeon";
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution = true;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;

        // Asegurar que Arena_Mazmorra sea la Escena 0 del Build
        string[] scenesToBuild = CollectBuildScenes();

        // 3. Preparar carpeta de salida limpia fuera de Assets/ (ignorada por .gitignore)
        string projectRoot = Directory.GetCurrentDirectory();
        string buildsRoot = Path.Combine(projectRoot, BuildRootFolder);
        string buildDir = Path.Combine(buildsRoot, BuildSubFolder);
        string exePath = Path.Combine(buildDir, ExeFileName);
        string zipPath = Path.Combine(buildsRoot, ZipFileName);

        Directory.CreateDirectory(buildsRoot);
        if (Directory.Exists(buildDir))
            Directory.Delete(buildDir, recursive: true);
        Directory.CreateDirectory(buildDir);

        if (File.Exists(zipPath))
            File.Delete(zipPath);

        // 4. Compilar Build Standalone Windows 64-bit
        var options = new BuildPlayerOptions
        {
            scenes = scenesToBuild,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        Debug.Log($"[Step11Build] Iniciando compilacion Windows 64-bit en: {exePath} ...");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result != BuildResult.Succeeded)
        {
            Debug.LogError(
                $"[Step11Build] La compilacion fallo con resultado '{summary.result}' " +
                $"({summary.totalErrors} errores, {summary.totalWarnings} warnings). Revisa la Consola."
            );
            return;
        }

        // 5. Limpiar carpetas temporales *_DoNotShip antes de empaquetar para un .zip ligero y profesional
        CleanupDoNotShipFolders(buildDir);

        // 6. Añadir archivo LEEME_Controles.txt para los testers
        WriteTesterReadme(buildDir);

        // 7. Empaquetar toda la carpeta de la build en .zip listo para compartir
        ZipFile.CreateFromDirectory(buildDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: true);

        double exeFolderMb = GetDirectorySizeBytes(buildDir) / (1024.0 * 1024.0);
        double zipMb = new FileInfo(zipPath).Length / (1024.0 * 1024.0);

        Debug.Log(
            $"[Step11Build] ¡Build Windows y .zip completados con exito!\n" +
            $"  - Ejecutable: {exePath} ({exeFolderMb:0.0} MB descomprimido)\n" +
            $"  - Paquete ZIP: {zipPath} ({zipMb:0.0} MB)\n" +
            $"  - Tiempo de compilacion: {summary.totalTime.TotalSeconds:0.0} s"
        );

        EditorUtility.RevealInFinder(zipPath);
    }

    private static string[] CollectBuildScenes()
    {
        var list = new List<string>();
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath) != null)
            list.Add(MainMenuScenePath);
        list.Add(ArenaScenePath);

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].enabled && !string.IsNullOrEmpty(existing[i].path) && !list.Contains(existing[i].path))
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(existing[i].path) != null)
                    list.Add(existing[i].path);
            }
        }

        // Sincronizar EditorBuildSettings (MainMenu en indice 0 si existe, seguido de Arena_Mazmorra)
        var updated = new EditorBuildSettingsScene[list.Count];
        for (int i = 0; i < list.Count; i++)
            updated[i] = new EditorBuildSettingsScene(list[i], true);
        EditorBuildSettings.scenes = updated;

        return list.ToArray();
    }

    private static void CleanupDoNotShipFolders(string buildDir)
    {
        try
        {
            string[] dirs = Directory.GetDirectories(buildDir);
            foreach (string dir in dirs)
            {
                string name = Path.GetFileName(dir);
                if (name.Contains("DoNotShip") || name.Contains("DontShip"))
                {
                    Directory.Delete(dir, recursive: true);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Step11Build] No se pudo limpiar alguna carpeta DoNotShip: {ex.Message}");
        }
    }

    private static void WriteTesterReadme(string buildDir)
    {
        string readmePath = Path.Combine(buildDir, "LEEME_Controles.txt");
        string text =
            "======================================================\r\n" +
            "  KATANA DUNGEON - Vertical Slice (v0.1.0 - Win64)\r\n" +
            "======================================================\r\n\r\n" +
            "OBJETIVO:\r\n" +
            "  Derrota a los 3 Guerreros Esqueleto de la arena\r\n" +
            "  (Vanguardia, Flanco y el Campeon del Altar Norte).\r\n\r\n" +
            "CONTROLES:\r\n" +
            "  - WASD               : Moverse\r\n" +
            "  - Raton              : Girar camara al hombro\r\n" +
            "  - Clic Izquierdo     : Combo de 3 golpes / Contraataque\r\n" +
            "  - Clic Derecho       : Parry (desvio de ataque)\r\n" +
            "  - Shift o Espacio    : Dash con invulnerabilidad (cancela ataque/parry)\r\n" +
            "  - Esc o P            : Pausa\r\n" +
            "  - R (en fin partida) : Reinicio rapido\r\n\r\n" +
            "CONSEJO DE COMBATE:\r\n" +
            "  Observa la esfera naranja sobre la cabeza del enemigo\r\n" +
            "  y pulsa Clic Derecho justo antes de que su espada impacte\r\n" +
            "  para hacer un PARRY PERFECTO. Quedara aturdido en dorado:\r\n" +
            "  pulsa Clic Izquierdo para lanzar un CONTRAATAQUE critico.\r\n\r\n" +
            "COMO EJECUTAR:\r\n" +
            "  1. Descomprime toda la carpeta del .zip.\r\n" +
            "  2. Ejecuta 'KatanaDungeon.exe' (no saques el .exe de la carpeta).\r\n";

        File.WriteAllText(readmePath, text);
    }

    private static long GetDirectorySizeBytes(string folder)
    {
        long total = 0;
        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            total += new FileInfo(file).Length;
        return total;
    }
}
