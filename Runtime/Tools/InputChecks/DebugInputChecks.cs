using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace RiseOn.Debug {
    internal static class DebugInputChecks {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { SceneManager.sceneLoaded -= Loaded; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() { if (DebugSdk.BuildType is not DebugBuildType.Final) SceneManager.sceneLoaded += Loaded; }
        private static void Loaded(Scene scene, LoadSceneMode mode) {
            foreach (var system in Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None)) {
                var modules = system.GetComponents<BaseInputModule>().Where(m => m.isActiveAndEnabled).ToArray();
                if (modules.Length is 0) UnityEngine.Debug.LogError("The existing EventSystem has no enabled input module. Configure the game's module; Debug does not install a fallback.", system);
                foreach (var input in modules.OfType<InputSystemUIInputModule>()) if (input.point?.action == null || input.leftClick?.action == null) UnityEngine.Debug.LogError("The existing InputSystemUIInputModule is missing Point or Left Click actions. Configure the game's module.", input);
            }
        }
    }
}