#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChemistryLab.EditorTools
{
    public sealed class ChemVRReactionVfxResources : IPreprocessBuildWithReport
    {
        private const string SourceRoot = "Assets/ChemVRAssets/VFX/Profiles";
        private const string ResourceRoot = "Assets/Resources/ChemVR/VFX/Profiles";

        public int callbackOrder => -100;

        [MenuItem("ChemVR/Visual Quality/Sync Reaction VFX Resources", priority = 15)]
        public static void SyncFromMenu()
        {
            int synced = SyncProfiles();
            Debug.Log($"[ChemVR][VFX] Runtime reaction profiles synced: {synced}.");
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            int synced = SyncProfiles();
            Debug.Log($"[ChemVR][VFX] Build resource check complete: {synced} reaction profiles.");
        }

        private static int SyncProfiles()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Resources/ChemVR");
            EnsureFolder("Assets/Resources/ChemVR/VFX");
            EnsureFolder(ResourceRoot);

            string[] guids = AssetDatabase.FindAssets("t:ReactionVfxProfile", new[] { SourceRoot });
            int synced = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string sourcePath = AssetDatabase.GUIDToAssetPath(guids[i]);
                string resourcePath = ResourceRoot + "/" + Path.GetFileName(sourcePath);
                var source = AssetDatabase.LoadAssetAtPath<ChemistryLab.VFX.ReactionVfxProfile>(sourcePath);
                var destination = AssetDatabase.LoadAssetAtPath<ChemistryLab.VFX.ReactionVfxProfile>(resourcePath);
                if (destination == null)
                {
                    if (!AssetDatabase.CopyAsset(sourcePath, resourcePath))
                        throw new IOException("Failed to add runtime reaction profile: " + resourcePath);
                }
                else
                {
                    EditorUtility.CopySerialized(source, destination);
                    EditorUtility.SetDirty(destination);
                }
                synced++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return synced;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif
