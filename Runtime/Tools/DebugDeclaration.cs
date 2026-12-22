using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    public enum DebugInputKind { Auto, Text, Digits, Integer, Decimal }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class DebugActionAttribute : Attribute {
        public DebugActionAttribute(string label) { Label = label; }
        public string Label { get; }
        public string Category { get; set; }
        public string Availability { get; set; }
        public string Confirmation { get; set; }
    }
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class DebugOptionAttribute : Attribute {
        public DebugOptionAttribute(string label) { Label = label; }
        public string Label { get; }
        public string Category { get; set; }
        public string Choices { get; set; }
        public DebugInputKind Input { get; set; }
        public string Availability { get; set; }
    }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class DebugElementAttribute : Attribute {
        public DebugElementAttribute(string label) { Label = label; }
        public string Label { get; }
        public string Category { get; set; }
        public string Availability { get; set; }
    }
    [AttributeUsage(AttributeTargets.Parameter)]
    public sealed class DebugParameterAttribute : Attribute {
        public string Choices { get; set; }
        public DebugInputKind Input { get; set; }
    }

    public enum DebugOutcome { Succeeded, Unavailable, Failed }
    public readonly struct DebugResult {
        private DebugResult(DebugOutcome outcome, string message) { Outcome = outcome; Message = message; }
        public DebugOutcome Outcome { get; }
        public string Message { get; }
        public static DebugResult Success(string message = "Succeeded") { return new(DebugOutcome.Succeeded, message); }
        public static DebugResult Unavailable(string reason) { return new(DebugOutcome.Unavailable, reason); }
        public static DebugResult Failed(string reason) { return new(DebugOutcome.Failed, reason); }
    }
    public readonly struct DebugChoice<T> {
        public DebugChoice(string label, T value) { Label = label; Value = value; }
        public string Label { get; }
        public T Value { get; }
    }

    internal sealed class DebugElementInfo {
        internal DebugElementInfo(string key, string label, string source, string kind, Func<bool, VisualElement> create, Func<DebugResult> availability, string availabilitySource, string category) {
            Key = key; Label = label; Source = source; Kind = kind; Create = create; Availability = availability; AvailabilitySource = availabilitySource; Category = category;
        }
        internal string Key { get; }
        internal string Label { get; }
        internal string Source { get; }
        internal string Category { get; }
        internal string Kind { get; }
        internal string AvailabilitySource { get; }
        internal Func<bool, VisualElement> Create { get; }
        internal Func<DebugResult> Availability { get; }
    }

    public static class DebugCatalog {
        private static readonly Dictionary<string, DebugElementInfo> entries = new(StringComparer.Ordinal);
        internal static IReadOnlyCollection<DebugElementInfo> Elements => entries.Values;
        // Called by generated hooks in owner assemblies, before the host's BeforeSceneLoad hook.
        public static void RegisterGenerated(string key, string label, string source, string kind, Func<bool, VisualElement> create, Func<DebugResult> availability, string availabilitySource, string category) {
#if UNITY_EDITOR
            if (category == null) {
                var assembly = System.Reflection.Assembly.Load(source);
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(assembly);
                category = package == null ? "Game" : package.displayName;
                if (category != null && category.StartsWith("RiseOn ", StringComparison.Ordinal)) category = category.Substring(7);
                if (string.IsNullOrWhiteSpace(category)) throw new InvalidOperationException(package.assetPath + "/package.json: Add a nonempty displayName for Debug declarations in " + source + ".");
            }
#endif
            entries[key] = new(key, label, source, kind, create, availability, availabilitySource, category);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { entries.Clear(); DebugExecution.Reset(); DebugLogs.Reset(); DebugToolsSdk.Reset(); }
    }

    internal sealed class DebugExecution {
        private static readonly Dictionary<string, DebugExecution> executions = new(StringComparer.Ordinal);
        internal static DebugExecution For(string member) {
            if (!executions.TryGetValue(member, out var execution)) executions.Add(member, execution = new DebugExecution());
            return execution;
        }
        internal static void Reset() { executions.Clear(); }
        internal bool Running { get; private set; }
        internal DebugResult? Result { get; private set; }
        internal async Task<DebugResult> Run(Func<Task<DebugResult>> action, Func<DebugResult> availability) {
            if (Running) return DebugResult.Unavailable("Already running");
            Running = true; Result = null;
            try {
                var ready = availability?.Invoke() ?? DebugResult.Success();
                if (ready.Outcome is not DebugOutcome.Succeeded) return Complete(this, ready);
                return Complete(this, await action());
            } catch (OperationCanceledException error) { return Complete(this, DebugResult.Failed("Canceled: " + error.Message)); }
            catch (Exception error) { return Complete(this, DebugResult.Failed(error.ToString())); }
            finally { Running = false; }

            static DebugResult Complete(DebugExecution context, DebugResult result) { context.Result = result; return result; }
        }
    }
}