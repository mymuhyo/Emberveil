using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Stops a build whose graphics settings are broken, and keeps the offline game free of network access.</summary>
    public sealed class BuildGuard : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            for (int i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) == null)
                    throw new BuildFailedException($"Quality level '{QualitySettings.names[i]}' has no render pipeline asset.");
        }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            const string android = "http://schemas.android.com/apk/res/android", tools = "http://schemas.android.com/tools";
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(file);
            XmlElement root = manifest.DocumentElement;
            foreach (string permission in new[] { "INTERNET", "ACCESS_NETWORK_STATE" })
            {
                string name = "android.permission." + permission;
                foreach (XmlElement old in root.SelectNodes("uses-permission"))
                    if (old.GetAttribute("name", android) == name) root.RemoveChild(old);
                // "remove" also drops the permission when a library asks for it.
                XmlElement rule = manifest.CreateElement("uses-permission");
                rule.SetAttribute("name", android, name);
                rule.SetAttribute("node", tools, "remove");
                root.AppendChild(rule);
            }
            manifest.Save(file);
        }
    }
}
