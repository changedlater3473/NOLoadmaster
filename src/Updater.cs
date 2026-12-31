using System;
using System.Collections;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace Loadmaster
{
    internal enum UpdateMode { Off, Ask, Auto }

    /// <summary>Asks GitHub once per start of the game whether there is a newer release, and fetches it when the player says so.</summary>
    internal sealed class Updater : MonoBehaviour
    {
        internal enum Step { Nothing, Found, Loading, Ready, Failed }

        internal static Step Now { get; private set; }
        internal static Release? Found { get; private set; }

        private static Updater? _me;
        private static string _dll = "";

        internal static void Start(ConfigFile config, Version mine, string dll)
        {
            ConfigEntry<UpdateMode> mode = config.Bind("Updates", "Mode", UpdateMode.Ask,
                "Ask: look for a new version on github.com when the game starts, and show a button for it. Auto: also install it without asking; it counts from the next start. Off: never connect.");
            _dll = dll;
            Release.Tidy(dll);
            if (mode.Value == UpdateMode.Off) return;
            var go = new GameObject("Loadmaster updater") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            _me = go.AddComponent<Updater>();
            _me.StartCoroutine(_me.Look(Release.Three(mine), mode.Value == UpdateMode.Auto));
        }

        internal static void Install()
        {
            if (_me != null && Found != null && (Now == Step.Found || Now == Step.Failed)) _me.StartCoroutine(_me.Fetch(Found));
        }

        private IEnumerator Look(Version mine, bool install)
        {
            using UnityWebRequest ask = UnityWebRequest.Get(Release.Latest);
            ask.timeout = 20;
            ask.SetRequestHeader("Accept", "application/vnd.github+json");
            yield return ask.SendWebRequest();
            if (ask.result != UnityWebRequest.Result.Success)
            {
                Plugin.Log?.LogInfo($"[Loadmaster] could not look for updates: {ask.error}");
                yield break;
            }
            try
            {
                Release latest = Release.Read(ask.downloadHandler.text);
                if (latest.Version <= mine)
                {
                    Plugin.Log?.LogInfo($"[Loadmaster] {mine} is up to date");
                    yield break;
                }
                Plugin.Log?.LogInfo($"[Loadmaster] {latest.Version} is available");
                Found = latest;
                Now = Step.Found;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[Loadmaster] did not understand the answer about updates: {e.Message}");
                yield break;
            }
            if (install) Install();
        }

        private IEnumerator Fetch(Release release)
        {
            Now = Step.Loading;
            using UnityWebRequest get = UnityWebRequest.Get(release.Url);
            get.timeout = 60;
            yield return get.SendWebRequest();
            try
            {
                if (get.result != UnityWebRequest.Result.Success) throw new Exception(get.error);
                release.Install(get.downloadHandler.data, _dll);
                Now = Step.Ready;
                Plugin.Log?.LogInfo($"[Loadmaster] {release.Version} installed, it counts from the next start");
            }
            catch (Exception e)
            {
                Now = Step.Failed;
                Plugin.Log?.LogError($"[Loadmaster] update failed, the old version stays: {e.Message}");
            }
        }
    }
}
