using UnityEditor;
using UnityEngine;

namespace MovementTemplate.EditorTools
{
    /// <summary>
    /// The profiles, Player prefab and test arena are generated, so a fresh copy of the project may not have them.
    /// Offers to build them once per editor session while any of them is missing.
    /// </summary>
    [InitializeOnLoad]
    static class MovementTemplateFirstRun
    {
        const string AskedKey = "MovementTemplate.AskedToBuild";

        static MovementTemplateFirstRun()
        {
            if (Application.isBatchMode || SessionState.GetBool(AskedKey, false)) return;
            EditorApplication.update += AskWhenReady;
        }

        static void AskWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.update -= AskWhenReady;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(MovementTemplateBuilder.PlayerPrefabPath) != null
                && AssetDatabase.LoadAssetAtPath<SceneAsset>(TestArenaBuilder.ScenePath) != null)
                return;

            SessionState.SetBool(AskedKey, true);
            if (EditorUtility.DisplayDialog("Movement Template",
                    "The Player prefab or the test arena scene is missing. Build them now?\n\n"
                    + "You can also do this later from Tools > Movement Template > Build Everything.",
                    "Build now", "Later"))
                MovementTemplateBuilder.BuildEverything();
        }
    }
}
