using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine.UIElements;

namespace RiseOn.Debug {
    public sealed class DebugInput<T> {
        internal DebugInput(VisualElement element, Func<T> read) { Element = element; this.read = read; }
        private readonly Func<T> read;
        public VisualElement Element { get; }
        public T Value => read();
    }

    // Generated calls are public because contributions compile in their owner's assembly.
    public static class DebugWidgets {
        public static DebugInput<T> Input<T>(string label, string member, Func<IReadOnlyList<DebugChoice<T>>> choices, bool preview) {
            var key = DebugPrefs.Key("form:" + member);
            var value = preview ? default : DebugPrefs.Read(key, default(T));
            var element = Field(label, value, next => { value = next; if (!preview) DebugPrefs.Write(key, next); }, choices, null, null, preview);
            element.SetEnabled(!preview);
            var root = new VisualElement(); root.Add(element);
            if (!preview && choices != null) {
                var status = new Label(); root.Add(status);
                root.schedule.Execute(() => {
                    try { SetValue(element, value, choices); element.SetEnabled(true); status.text = ""; }
                    catch (Exception error) { element.SetEnabled(false); status.text = label + ": " + error; }
                }).Every(250);
            }
            return new(root, () => {
                if (choices != null && !(choices() ?? throw new InvalidOperationException("Choices provider returned null: " + label)).Any(choice => EqualityComparer<T>.Default.Equals(choice.Value, value))) throw new InvalidOperationException("Select an available value for " + label + ".");
                return value;
            });
        }
        public static VisualElement Option<T>(string label, Func<T> getter, Action<T> setter, Func<DebugResult> availability, Func<IReadOnlyList<DebugChoice<T>>> choices, float? min, float? max, bool preview) {
            var root = new VisualElement();
            var status = new Label();
            VisualElement control = null;
            var updating = false;
            if (preview) { root.Add(setter == null ? new Label(label + ": (Play value)") : Field(label, default(T), _ => { }, choices, min, max, true)); root.SetEnabled(false); return root; }
            void Refresh() {
                try {
                    var ready = availability?.Invoke() ?? DebugResult.Success();
                    status.text = ready.Outcome is DebugOutcome.Succeeded ? "" : ready.Message;
                    if (ready.Outcome is not DebugOutcome.Succeeded) { control?.SetEnabled(false); return; }
                    updating = true;
                    var value = getter();
                    if (control == null) {
                        control = setter == null ? new Label(label + ": " + value) : Field(label, value, next => {
                            if (updating) return;
                            try {
                                var now = availability?.Invoke() ?? DebugResult.Success();
                                if (now.Outcome is not DebugOutcome.Succeeded) { status.text = now.Message; return; }
                                setter(next); status.text = "";
                            } catch (Exception error) { status.text = error.ToString(); }
                        }, choices, min, max);
                        root.Insert(0, control);
                    } else if (setter == null) ((Label)control).text = label + ": " + value;
                    else SetValue(control, value, choices);
                    control.SetEnabled(true);
                } catch (Exception error) { status.text = error.ToString(); control?.SetEnabled(false); }
                finally { updating = false; }
            }
            root.Add(status); Refresh(); root.schedule.Execute(Refresh).Every(250);
            return root;
        }
        public static VisualElement Action(string label, string member, Func<Task<DebugResult>> action, Func<DebugResult> availability, string confirmation, bool preview) {
            var root = new VisualElement(); var result = new Label();
            var execution = preview ? new DebugExecution() : DebugExecution.For(member);
            var confirm = new VisualElement();
            confirm.style.display = DisplayStyle.None;
            var button = new Button { text = label };
            async void Execute() {
                confirm.style.display = DisplayStyle.None; button.SetEnabled(false);
                var outcome = await execution.Run(action, availability);
                result.text = outcome.Outcome + ": " + outcome.Message;
                if (root.panel != null) button.SetEnabled(!execution.Running);
            }
            confirm.Add(new Label(confirmation));
            confirm.Add(new Button(Execute) { text = "Confirm" });
            confirm.Add(new Button(() => confirm.style.display = DisplayStyle.None) { text = "Cancel" });
            button.clicked += () => { if (string.IsNullOrWhiteSpace(confirmation)) Execute(); else confirm.style.display = DisplayStyle.Flex; };
            root.Add(button); root.Add(confirm); root.Add(result);
            if (preview) root.SetEnabled(false);
            else {
                Refresh(button, execution, availability, result);
                root.schedule.Execute(() => Refresh(button, execution, availability, result)).Every(250);
            }
            return root;

            static void Refresh(Button button, DebugExecution execution, Func<DebugResult> availability, Label result) {
                try {
                    var ready = availability?.Invoke() ?? DebugResult.Success();
                    button.SetEnabled(!execution.Running && ready.Outcome is DebugOutcome.Succeeded);
                    if (ready.Outcome is not DebugOutcome.Succeeded) result.text = ready.Message;
                    else if (execution.Result is DebugResult outcome) result.text = outcome.Outcome + ": " + outcome.Message;
                } catch (Exception error) { button.SetEnabled(false); result.text = error.ToString(); }
            }
        }
        private static VisualElement Field<T>(string label, T value, Action<T> changed, Func<IReadOnlyList<DebugChoice<T>>> choices, float? min, float? max, bool preview = false) {
            if (choices != null) {
                if (preview) return new PopupField<string>(label, new List<string> { "Play choices" }, 0);
                var values = ReadChoices(choices, label);
                var labels = values.Select(c => c.Label).ToList();
                var index = -1;
                for (var i = 0; i < values.Count; ++i) if (EqualityComparer<T>.Default.Equals(value, values[i].Value)) index = i;
                var field = new PopupField<string>(label, labels, index);
                if (index < 0) field.SetValueWithoutNotify("Unavailable value: " + value);
                field.userData = values;
                field.RegisterValueChangedCallback(e => { var next = field.index; var current = (IReadOnlyList<DebugChoice<T>>)field.userData; if (next >= 0 && next < current.Count) changed(current[next].Value); });
                return field;
            }
            if (typeof(T) == typeof(bool)) return Bind(new Toggle(label), value, changed);
            if (typeof(T) == typeof(int)) return min.HasValue ? Bind(new SliderInt(label, (int)min.Value, (int)max.Value), value, changed) : Bind(new IntegerField(label), value, changed);
            if (typeof(T) == typeof(float)) return min.HasValue ? Bind(new Slider(label, min.Value, max.Value), value, changed) : Bind(new FloatField(label), value, changed);
            if (typeof(T) == typeof(string)) return Bind(new TextField(label), value, changed);
            throw new InvalidOperationException("Unsupported Debug field: " + label);

            static VisualElement Bind<TItem, TValue>(BaseField<TValue> field, TItem value, Action<TItem> changed) {
                field.SetValueWithoutNotify((TValue)(object)value);
                field.RegisterValueChangedCallback(e => changed((TItem)(object)e.newValue));
                return field;
            }
        }

        private static IReadOnlyList<DebugChoice<T>> ReadChoices<T>(Func<IReadOnlyList<DebugChoice<T>>> provider, string label) {
            var values = provider() ?? throw new InvalidOperationException("Choices provider returned null: " + label);
            var labels = values.Select(c => c.Label).ToArray();
            if (labels.Any(string.IsNullOrWhiteSpace) || labels.Distinct(StringComparer.Ordinal).Count() != labels.Length) throw new InvalidOperationException("Choices require nonempty unique labels: " + label);
            return values;
        }
        private static void SetValue<T>(VisualElement field, T value, Func<IReadOnlyList<DebugChoice<T>>> provider = null) {
            if (field is not PopupField<string> && field is INotifyValueChanged<T> typed) typed.SetValueWithoutNotify(value);
            else if (field is PopupField<string> popup && field.userData is IReadOnlyList<DebugChoice<T>> choices) {
                if (provider != null) {
                    choices = ReadChoices(provider, popup.label); field.userData = choices;
                    var labels = choices.Select(c => c.Label).ToList();
                    if (!popup.choices.SequenceEqual(labels)) popup.choices = labels;
                }
                for (var i = 0; i < choices.Count; ++i) if (EqualityComparer<T>.Default.Equals(value, choices[i].Value)) { popup.SetValueWithoutNotify(choices[i].Label); return; }
                popup.SetValueWithoutNotify("Unavailable value: " + value);
            }
        }
    }
}