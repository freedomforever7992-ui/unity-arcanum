using System;
using UnityEngine;

namespace Arcanum.Runtime
{
    /// <summary>
    /// Starts the Android Storage Access Framework folder picker and imports a complete
    /// legitimate Arcanum installation into the app's private persistent storage.
    /// Attach this component to a scene GameObject; it assigns the callback name used by
    /// the Android bridge.
    /// </summary>
    public sealed class AndroidGameDataImporter : MonoBehaviour
    {
        private const string CallbackObjectName = "ArcanumDataImporter";
        private const string AndroidActivityClass = "com.arcanum.importer.FolderPickerActivity";

        public event Action<string> ProgressChanged;
        public event Action<string> ImportCompleted;
        public event Action<string> ImportFailed;

        private void Awake()
        {
            gameObject.name = CallbackObjectName;
        }

        public void BeginImport()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                string destination = System.IO.Path.Combine(
                    Application.persistentDataPath, "GameData", "Arcanum");

                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setClassName", activity, AndroidActivityClass);
                    intent.Call<AndroidJavaObject>("putExtra", "target_dir", destination);
                    activity.Call("startActivity", intent);
                }
            }
            catch (Exception exception)
            {
                ImportFailed?.Invoke("Impossible de lancer le sélecteur Android : " + exception.Message);
            }
#else
            ImportFailed?.Invoke("Le sélecteur de dossier est disponible uniquement dans une version Android.");
#endif
        }

        // Called by UnityPlayer.UnitySendMessage from the native Android activity.
        public void OnImportProgress(string message) => ProgressChanged?.Invoke(message);
        public void OnImportCompleted(string path) => ImportCompleted?.Invoke(path);
        public void OnImportError(string message) => ImportFailed?.Invoke(message);
    }
}
