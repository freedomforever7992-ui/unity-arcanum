using System;
using UnityEngine;

namespace Arcanum.Runtime
{
    /// <summary>
    /// Starts the Android Storage Access Framework folder picker and imports a complete
    /// legitimate Arcanum installation into the app's private persistent storage.
    /// A small first-run panel is created automatically when the original game data is absent.
    /// </summary>
    public sealed class AndroidGameDataImporter : MonoBehaviour
    {
        private const string CallbackObjectName = "ArcanumDataImporter";
        private const string AndroidActivityClass = "com.arcanum.importer.FolderPickerActivity";

        private string _status = "Sélectionnez le dossier contenant les fichiers originaux d'Arcanum.";
        private bool _importing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (FindObjectOfType<AndroidGameDataImporter>() == null)
            {
                var host = new GameObject(CallbackObjectName);
                DontDestroyOnLoad(host);
                host.AddComponent<AndroidGameDataImporter>();
            }
#endif
        }

        private void Awake()
        {
            gameObject.name = CallbackObjectName;
        }

        public void BeginImport()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_importing) return;
            _importing = true;
            _status = "Ouverture du sélecteur de dossiers Android…";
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
                _importing = false;
                OnImportError("Impossible de lancer le sélecteur Android : " + exception.Message);
            }
#else
            OnImportError("Le sélecteur de dossier est disponible uniquement dans une version Android.");
#endif
        }

        private void OnGUI()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (GameDataLocator.Find("arcanum1.dat") != null) return;

            float width = Mathf.Min(Screen.width - 40f, 760f);
            float height = 250f;
            var panel = new Rect((Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f, width, height);

            GUI.Box(panel, "ARCanum — Données du jeu");
            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 32, 18, 30),
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.Label(new Rect(panel.x + 24, panel.y + 48, width - 48, 92), _status, labelStyle);

            var buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Clamp(Screen.height / 28, 20, 32)
            };
            if (!_importing && GUI.Button(
                new Rect(panel.x + 35, panel.y + height - 82, width - 70, 56),
                "Choisir le dossier Arcanum", buttonStyle))
            {
                BeginImport();
            }
        #endif
        }

        // Called by UnityPlayer.UnitySendMessage from the native Android activity.
        public void OnImportProgress(string message)
        {
            _status = message;
        }

        public void OnImportCompleted(string path)
        {
            _importing = false;
            _status = "Importation terminée. Les données sont conservées sur cet appareil.";
        }

        public void OnImportError(string message)
        {
            _importing = false;
            _status = message;
        }
    }
}
