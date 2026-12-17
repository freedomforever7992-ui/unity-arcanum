#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

public class AddFolderPickerActivity : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 999;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        const string ns = "http://schemas.android.com/apk/res/android";
        const string activityName = "com.arcanum.importer.FolderPickerActivity";

        string manifestPath = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(manifestPath)) return;

        var doc = new XmlDocument();
        doc.Load(manifestPath);

        var app = doc.SelectSingleNode("/manifest/application");
        if (app == null) return;

        foreach (XmlNode n in app.SelectNodes("activity"))
        {
            var a = n.Attributes["name", ns];
            if (a != null && a.Value == activityName) return;
        }

        var act = doc.CreateElement("activity");
        void Set(string k, string v)
        {
            var at = doc.CreateAttribute("android", k, ns);
            at.Value = v;
            act.Attributes.Append(at);
        }
        Set("name", activityName);
        Set("exported", "false");
        Set("theme", "@android:style/Theme.Translucent.NoTitleBar");
        Set("configChanges", "orientation|screenSize|keyboardHidden");

        app.AppendChild(act);
        doc.Save(manifestPath);
    }
}
#endif
