using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

//---------------------------------------------------------
// Editor-only installer for the dashboard HUD.
//
// Builds the DashboardPresenter layout in the open MainVR
// scene and SAVES it, so the redesign is visible in Edit
// Mode and Play Mode.
//
// Runs automatically once after scripts compile, but only
// when:
//   • MainVR.unity is the open scene,
//   • the scene has no unsaved changes,
//   • Unity is not entering or in Play Mode,
//   • the layout has not been installed yet.
// It can also be run from Tools → Health Dashboard.
//
// Before modifying the scene it keeps a copy of the
// original at Assets/Scenes/MainVR_PreHUD_Backup.unity.
//
// A scene saved with an earlier HUD version is upgraded in
// place once (same conditions), after keeping a copy at
// Assets/Scenes/MainVR_HUDv1_Backup.unity.
//---------------------------------------------------------
[InitializeOnLoad]
public static class DashboardHudInstaller
{
    const string SCENE_PATH = "Assets/Scenes/MainVR.unity";
    const string BACKUP_PATH = "Assets/Scenes/MainVR_PreHUD_Backup.unity";
    const string ASSET_FOLDER = "Assets/Art/HUD";
    const string LINE_MATERIAL_PATH = ASSET_FOLDER + "/HudHologramLine.mat";
    const string GLOW_MATERIAL_PATH = ASSET_FOLDER + "/HudHologramGlow.mat";
    const string GLOW_TEXTURE_PATH = ASSET_FOLDER + "/HudRadialGlow.asset";
    const string TEXT_MATERIAL_PATH = ASSET_FOLDER + "/HudText_Mobile.mat";
    const string UPGRADE_BACKUP_PATH = "Assets/Scenes/MainVR_HUDv1_Backup.unity";

    static DashboardHudInstaller()
    {
        EditorApplication.delayCall += AutoInstall;
    }

    //=========================================================
    // AUTOMATIC (once)
    //=========================================================

    static void AutoInstall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        Scene scene = SceneManager.GetActiveScene();

        if (!scene.isLoaded || scene.path != SCENE_PATH)
            return;

        DashboardManager manager = FindManager();

        if (manager == null)
            return;

        DashboardPresenter existing = manager.GetComponent<DashboardPresenter>();

        if (existing != null && existing.LayoutBuilt && !existing.NeedsUpgrade)
            return;

        if (scene.isDirty)
        {
            Debug.LogWarning("[Dashboard HUD] MainVR has unsaved changes, so the HUD was not installed/upgraded automatically. " +
                             "Save the scene, then use Tools > Health Dashboard > Install HUD In Open Scene.");
            return;
        }

        if (existing != null && existing.NeedsUpgrade)
            Upgrade(scene, manager, existing);
        else
            Install(scene, manager);
    }

    //---------------------------------------------------------
    // Upgrades a saved HUD to the current layout version.
    //---------------------------------------------------------
    static void Upgrade(Scene scene, DashboardManager manager, DashboardPresenter presenter)
    {
        if (scene.path == SCENE_PATH && !File.Exists(UPGRADE_BACKUP_PATH))
        {
            if (!AssetDatabase.CopyAsset(SCENE_PATH, UPGRADE_BACKUP_PATH))
            {
                Debug.LogError("[Dashboard HUD] Could not back up the current scene; upgrade cancelled.");
                return;
            }
        }

        presenter.UpgradeLayout(CreateTextMaterial(manager), DashboardPresenter.FindViewCamera());

        EditorSceneManager.MarkSceneDirty(scene);

        if (EditorSceneManager.SaveScene(scene))
            Debug.Log("[Dashboard HUD] HUD upgraded and saved in " + scene.path +
                      ". Previous version kept at " + UPGRADE_BACKUP_PATH + ".");
        else
            Debug.LogError("[Dashboard HUD] HUD upgraded but the scene could not be saved.");
    }

    //---------------------------------------------------------
    // Mobile SDF copy of the dashboard font's material
    // (cheaper on Quest/Android; same atlas and settings).
    // Returns null if the shader is unavailable.
    //---------------------------------------------------------
    static Material CreateTextMaterial(DashboardManager manager)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(TEXT_MATERIAL_PATH);

        if (existing != null)
            return existing;

        TMP_FontAsset font = manager.heartRateText != null ? manager.heartRateText.font : null;
        Shader mobile = Shader.Find("TextMeshPro/Mobile/Distance Field");

        if (font == null || font.material == null || mobile == null)
            return null;

        EnsureAssetFolder();

        Material material = new Material(font.material);
        material.name = "HudText_Mobile";
        material.shader = mobile;

        AssetDatabase.CreateAsset(material, TEXT_MATERIAL_PATH);
        AssetDatabase.SaveAssets();

        return material;
    }

    static void EnsureAssetFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art"))
            AssetDatabase.CreateFolder("Assets", "Art");

        if (!AssetDatabase.IsValidFolder(ASSET_FOLDER))
            AssetDatabase.CreateFolder("Assets/Art", "HUD");
    }

    //=========================================================
    // MENU
    //=========================================================

    [MenuItem("Tools/Health Dashboard/Install HUD In Open Scene")]
    static void InstallFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Dashboard HUD", "Exit Play Mode first.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        DashboardManager manager = FindManager();

        if (manager == null)
        {
            EditorUtility.DisplayDialog("Dashboard HUD", "No DashboardManager found in the open scene.", "OK");
            return;
        }

        DashboardPresenter existing = manager.GetComponent<DashboardPresenter>();

        if (existing != null && existing.LayoutBuilt && !existing.NeedsUpgrade)
        {
            EditorUtility.DisplayDialog("Dashboard HUD", "The current HUD is already installed in this scene.", "OK");
            return;
        }

        if (scene.isDirty && !EditorUtility.DisplayDialog("Dashboard HUD",
                "The scene has unsaved changes. They will be saved together with the HUD. Continue?",
                "Install and save", "Cancel"))
            return;

        if (existing != null && existing.NeedsUpgrade)
            Upgrade(scene, manager, existing);
        else
            Install(scene, manager);
    }

    //=========================================================
    // INSTALL
    //=========================================================

    static void Install(Scene scene, DashboardManager manager)
    {
        // Keep the original scene (only if it is the saved
        // MainVR and no backup exists yet).
        if (scene.path == SCENE_PATH && !File.Exists(BACKUP_PATH))
        {
            if (!AssetDatabase.CopyAsset(SCENE_PATH, BACKUP_PATH))
            {
                Debug.LogError("[Dashboard HUD] Could not create the scene backup; installation cancelled.");
                return;
            }
        }

        Material lineMaterial;
        Material glowMaterial;

        if (!CreateHologramAssets(out lineMaterial, out glowMaterial))
        {
            Debug.LogError("[Dashboard HUD] Could not create hologram materials; installation cancelled.");
            return;
        }

        DashboardPresenter presenter = manager.GetComponent<DashboardPresenter>();

        if (presenter == null)
            presenter = manager.gameObject.AddComponent<DashboardPresenter>();

        presenter.BuildLayout(lineMaterial, glowMaterial, CreateTextMaterial(manager),
            DashboardPresenter.FindViewCamera());

        if (!presenter.LayoutBuilt)
        {
            Debug.LogError("[Dashboard HUD] Layout could not be built (DashboardManager references missing).");
            return;
        }

        // The heart model is a prefab (FBX) instance: record
        // its new scale/position as instance overrides so they
        // are saved.
        if (manager.heart != null)
        {
            foreach (Transform child in manager.heart.transform)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(child))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child);
            }
        }

        WireButtons(presenter);

        EditorSceneManager.MarkSceneDirty(scene);

        if (EditorSceneManager.SaveScene(scene))
            Debug.Log("[Dashboard HUD] HUD installed and saved in " + scene.path +
                      ". Original kept at " + BACKUP_PATH + ".");
        else
            Debug.LogError("[Dashboard HUD] HUD built but the scene could not be saved.");
    }

    //---------------------------------------------------------
    // Saves the buttons' clicks as persistent listeners to the
    // existing PublisherApi methods (visible in the Inspector).
    //---------------------------------------------------------
    static void WireButtons(DashboardPresenter presenter)
    {
        PublisherApi publisher = DashboardPresenter.FindPublisherApi();

        if (publisher == null)
        {
            Debug.LogWarning("[Dashboard HUD] No PublisherApi found; Start/Stop buttons are not wired.");
            return;
        }

        if (presenter.StartButton != null && presenter.StartButton.onClick.GetPersistentEventCount() == 0)
            UnityEventTools.AddPersistentListener(presenter.StartButton.onClick,
                new UnityAction(publisher.StartPublisher));

        if (presenter.StopButton != null && presenter.StopButton.onClick.GetPersistentEventCount() == 0)
            UnityEventTools.AddPersistentListener(presenter.StopButton.onClick,
                new UnityAction(publisher.StopPublisher));
    }

    //---------------------------------------------------------
    // Material and texture assets for the hologram, so the
    // saved scene references real assets.
    //---------------------------------------------------------
    static bool CreateHologramAssets(out Material lineMaterial, out Material glowMaterial)
    {
        lineMaterial = AssetDatabase.LoadAssetAtPath<Material>(LINE_MATERIAL_PATH);
        glowMaterial = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MATERIAL_PATH);

        if (lineMaterial != null && glowMaterial != null)
            return true;

        Shader shader = Shader.Find("Sprites/Default");

        if (shader == null)
            return false;

        EnsureAssetFolder();

        if (lineMaterial == null)
        {
            lineMaterial = new Material(shader);
            lineMaterial.name = "HudHologramLine";
            AssetDatabase.CreateAsset(lineMaterial, LINE_MATERIAL_PATH);
        }

        if (glowMaterial == null)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(GLOW_TEXTURE_PATH);

            if (texture == null)
            {
                texture = DashboardPresenter.CreateRadialTexture();
                AssetDatabase.CreateAsset(texture, GLOW_TEXTURE_PATH);
            }

            glowMaterial = new Material(shader);
            glowMaterial.name = "HudHologramGlow";
            glowMaterial.mainTexture = texture;
            glowMaterial.color = new Color(0.13f, 0.83f, 0.93f, 0.45f);
            AssetDatabase.CreateAsset(glowMaterial, GLOW_MATERIAL_PATH);
        }

        AssetDatabase.SaveAssets();
        return true;
    }

    static DashboardManager FindManager()
    {
        return Object.FindFirstObjectByType<DashboardManager>();
    }
}
