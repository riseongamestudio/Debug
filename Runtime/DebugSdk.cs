using System;
using UnityEngine;

namespace RiseOn.Debug {
    public enum DebugBuildType { Final = 0, Tester = 1, Marketing = 2 }
    public enum DebugFeature { Commands = 0, Console = 1, Performance = 2 }

    public static class DebugSdk {
        public static DebugBuildType BuildType => DebugCompiled.BuildType;
        public static bool IsEnabled(DebugFeature feature) {
            return feature switch {
                DebugFeature.Commands => DebugCompiled.Commands,
                DebugFeature.Console => DebugCompiled.Console,
                DebugFeature.Performance => DebugCompiled.Performance,
                _ => throw new ArgumentOutOfRangeException(nameof(feature), feature, null)
            };
        }
    }


}