using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    internal static class DebugTheme {
        [DllImport("advapi32.dll", EntryPoint = "RegGetValueW", CharSet = CharSet.Unicode)]
        private static extern int ReadRegistry(IntPtr key, string path, string value, uint flags, IntPtr type, out int data, ref uint size);
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] private static extern bool RiseOnDebugIsDark();
#endif
        internal static bool IsDark {
            get {
#if UNITY_EDITOR
                return UnityEditor.EditorGUIUtility.isProSkin;
#else
                switch (Application.platform) {
                    case RuntimePlatform.Android:
                        using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                        using (var resources = activity.Call<AndroidJavaObject>("getResources"))
                        using (var configuration = resources.Call<AndroidJavaObject>("getConfiguration"))
                            return (configuration.Get<int>("uiMode") & 0x30) is 0x20;
#if UNITY_IOS
                    case RuntimePlatform.IPhonePlayer:
                        return RiseOnDebugIsDark();
#endif
                    case RuntimePlatform.WindowsPlayer:
                        uint size = 4;
                        var error = ReadRegistry(new IntPtr(unchecked((int)0x80000001)), @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0x10, IntPtr.Zero, out var light, ref size);
                        // Windows uses light mode before the user sets an app appearance preference.
                        if (error is 2) return false;
                        if (error is not 0) throw new System.ComponentModel.Win32Exception(error);
                        return light is 0;
                    default:
                        // Preserve the existing dark appearance on other Player platforms.
                        return true;
                }
#endif
            }
        }
        internal static void Apply(VisualElement root, bool dark) {
            root.AddToClassList("debug-theme");
            root.EnableInClassList("debug-dark", dark);
            root.EnableInClassList("debug-light", !dark);
        }
    }
}