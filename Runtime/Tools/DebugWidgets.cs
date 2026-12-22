using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine.UIElements;
using KeyCode = UnityEngine.KeyCode;
using TouchScreenKeyboard = UnityEngine.TouchScreenKeyboard;
using TouchScreenKeyboardType = UnityEngine.TouchScreenKeyboardType;

namespace RiseOn.Debug {
    public sealed class DebugInput<T> {
        internal DebugInput(VisualElement element, Func<T> read) { Element = element; this.read = read; }
        private readonly Func<T> read;
        public VisualElement Element { get; }
        public T Value => read();
    }

    // Generated calls are public because contributions compile in their owner's assembly.
    public static class DebugWidgets {
        internal sealed class Status : VisualElement {
            private readonly Label summary = new();
            private readonly Foldout disclosure = new() { text = "Details", value = false };
            private readonly TextField detail = new() { multiline = true, isReadOnly = true };
            internal Status() {
                AddToClassList("debug-status"); summary.AddToClassList("debug-status-summary");
                disclosure.AddToClassList("debug-status-disclosure"); detail.AddToClassList("debug-detail");
                detail.verticalScrollerVisibility = ScrollerVisibility.Auto;
                Add(summary); disclosure.Add(detail); Add(disclosure); Set(null);
            }
            internal void Set(string message, bool failed = false, string details = null) {
                message ??= "";
                var newline = message.IndexOf('\n');
                var firstLine = (newline < 0 ? message : message.Substring(0, newline)).TrimEnd('\r');
                var shortened = firstLine;
                if (firstLine.Length > 160) {
                    var boundaries = StringInfo.ParseCombiningCharacters(firstLine);
                    var boundary = Array.FindLastIndex(boundaries, index => index <= 157);
                    // Older runtimes can expose joiners as separate text elements.
                    while (boundary > 0 && (firstLine[boundaries[boundary] - 1] is '\u200d' || firstLine[boundaries[boundary]] is '\u200d')) --boundary;
                    shortened = firstLine.Substring(0, boundaries[boundary]) + "...";
                }
                details ??= shortened != message ? message : "";
                summary.text = shortened;
                if (detail.value != details) detail.SetValueWithoutNotify(details);
                disclosure.style.display = string.IsNullOrEmpty(details) ? DisplayStyle.None : DisplayStyle.Flex;
                style.display = string.IsNullOrEmpty(message) && string.IsNullOrEmpty(details) ? DisplayStyle.None : DisplayStyle.Flex;
                EnableInClassList("debug-status-error", failed);
            }
        }
        public static DebugInput<T> Input<T>(string label, string member, Func<IReadOnlyList<DebugChoice<T>>> choices, bool preview, DebugInputKind input = DebugInputKind.Auto) {
            var key = DebugPrefs.Key("form:" + member);
            var value = preview ? default : DebugPrefs.Read(key, default(T));
            var element = Field(label, value, next => { value = next; if (!preview) DebugPrefs.Write(key, next); }, choices, null, null, preview, input);
            element.SetEnabled(!preview);
            var root = new VisualElement(); root.AddToClassList("debug-widget"); root.Add(element);
            if (!preview && choices != null) {
                var status = new Status(); root.Add(status);
                root.schedule.Execute(() => {
                    try { SetValue(element, value, choices); element.SetEnabled(true); status.Set(null); }
                    catch (Exception error) { element.SetEnabled(false); status.Set(label + ": " + error.Message, true, error.ToString()); }
                }).Every(250);
            }
            return new(root, () => {
                if (choices != null && !(choices() ?? throw new InvalidOperationException("Choices provider returned null: " + label)).Any(choice => EqualityComparer<T>.Default.Equals(choice.Value, value))) throw new InvalidOperationException("Select an available value for " + label + ".");
                return value;
            });
        }
        public static VisualElement Option<T>(string label, Func<T> getter, Action<T> setter, Func<DebugResult> availability, Func<IReadOnlyList<DebugChoice<T>>> choices, float? min, float? max, bool preview, DebugInputKind input = DebugInputKind.Auto) {
            var root = new VisualElement(); root.AddToClassList("debug-widget");
            var status = new Status();
            VisualElement control = null;
            var updating = false;
            if (preview) { var placeholder = setter == null ? new Label(label + ": (Play value)") : Field(label, default(T), _ => { }, choices, min, max, true, input); if (setter == null) placeholder.AddToClassList("debug-value"); root.Add(placeholder); root.SetEnabled(false); return root; }
            void Refresh() {
                try {
                    var ready = availability?.Invoke() ?? DebugResult.Success();
                    status.Set(ready.Outcome is DebugOutcome.Succeeded ? null : ready.Message);
                    if (ready.Outcome is not DebugOutcome.Succeeded) { control?.SetEnabled(false); return; }
                    updating = true;
                    var value = getter();
                    if (control == null) {
                        control = setter == null ? new Label(label + ": " + value) : Field(label, value, next => {
                            if (updating) return;
                            try {
                                var now = availability?.Invoke() ?? DebugResult.Success();
                                if (now.Outcome is not DebugOutcome.Succeeded) { status.Set(now.Message); return; }
                                setter(next); status.Set(null);
                            } catch (Exception error) { status.Set(error.Message, true, error.ToString()); }
                        }, choices, min, max, false, input);
                        if (setter == null) control.AddToClassList("debug-value");
                        root.Insert(0, control);
                    } else if (setter == null) ((Label)control).text = label + ": " + value;
                    // Polling must not reset the caret, IME composition or an incomplete number.
                    else if (!IsEditing(control)) SetValue(control, value, choices);
                    control.SetEnabled(true);
                } catch (Exception error) { status.Set(error.Message, true, error.ToString()); control?.SetEnabled(false); }
                finally { updating = false; }
            }
            root.Add(status); Refresh(); root.schedule.Execute(Refresh).Every(250);
            return root;
        }
        private sealed class Command : VisualElement {
            internal Button Button;
            internal Action Submit;
        }

        internal static bool ArrangeForm(VisualElement form, VisualElement row, DebugMenu.Sheet sheet, bool preview) {
            if (form.childCount < 2 || form[form.childCount - 1] is not Command command) return false;
            var single = form.childCount == 2;
            form.AddToClassList("debug-form");
            row.AddToClassList("debug-command-row");
            // Keep confirmation and results below the full row, even on narrow phones.
            form.Insert(form.childCount - 1, row);
            if (single) {
                row.AddToClassList("debug-command-single");
                var input = form[0];
                input.AddToClassList("debug-command-input");
                row.Add(input);
            }
            row.Add(command.Button);
            if (preview) { row.SetEnabled(false); return true; }
            foreach (var field in form.Query(className: "debug-field").ToList()) {
                if (field is TextField or IntegerField or FloatField) BindSubmit(field, command, sheet);
            }
            return true;
        }

        private static void BindSubmit(VisualElement field, Command command, DebugMenu.Sheet sheet) {
            TouchScreenKeyboard keyboard = null;
            // UI Toolkit clears touchScreenKeyboard before sending FocusOut on Done.
            field.RegisterCallback<FocusInEvent>(_ => keyboard = DebugMenu.Sheet.KeyboardFor(field));
            field.RegisterCallback<DetachFromPanelEvent>(_ => keyboard = null);
            field.RegisterCallback<FocusOutEvent>(evt => {
                var input = keyboard;
                keyboard = null;
                if (evt.relatedTarget != null || input == null || DebugMenu.Sheet.KeyboardFor(field) != null ||
                    input.status != TouchScreenKeyboard.Status.Done || !sheet.IsEditing(field)) return;
                // Let the numeric editor finish committing the last character before reading the form.
                field.schedule.Execute(() => { if (sheet.IsEditing(field)) command.Submit(); });
            }, TrickleDown.TrickleDown);
            field.RegisterCallback<KeyDownEvent>(evt => {
                if (evt.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter) || !sheet.IsEditing(field)) return;
                evt.StopPropagation();
                command.Submit();
            }, TrickleDown.TrickleDown);
        }

        public static VisualElement Action(string label, string member, Func<Task<DebugResult>> action, Func<DebugResult> availability, string confirmation, bool preview) {
            var root = new Command(); root.AddToClassList("debug-widget"); var result = new Status();
            var execution = preview ? new DebugExecution() : DebugExecution.For(member);
            var confirm = new VisualElement();
            confirm.AddToClassList("debug-confirmation");
            confirm.style.display = DisplayStyle.None;
            var button = root.Button = new Button { text = label }; button.AddToClassList("debug-action");
            async void Execute() {
                if (confirm.style.display.value == DisplayStyle.Flex) ShowConfirmation(false);
                button.SetEnabled(false);
                result.Set("Running...");
                var outcome = await execution.Run(action, availability);
                result.Set(outcome.Outcome + ": " + outcome.Message, outcome.Outcome is DebugOutcome.Failed);
                if (root.panel != null) button.SetEnabled(!execution.Running);
            }
            var prompt = new Label(confirmation); prompt.AddToClassList("debug-confirmation-text"); confirm.Add(prompt);
            var choices = new VisualElement(); choices.AddToClassList("debug-actions"); confirm.Add(choices);
            choices.Add(DebugIcon.Create("debug-confirm:" + member, DebugIcon.Mark.Check, "Confirm " + label, Execute, "Confirm"));
            var cancel = DebugIcon.Create("debug-cancel:" + member, DebugIcon.Mark.Close, "Cancel " + label, () => {
                ShowConfirmation(false); button.Focus();
            }, "Cancel");
            cancel.AddToClassList("debug-quiet"); choices.Add(cancel);
            void ShowConfirmation(bool show) {
                confirm.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                for (var parent = root.parent; parent != null; parent = parent.parent) {
                    if (!parent.ClassListContains("debug-cell")) continue;
                    parent.EnableInClassList("debug-confirming", show);
                    break;
                }
            }
            root.Submit = () => {
                root.GetFirstAncestorOfType<DebugMenu.Sheet>()?.FinishEditing();
                if (preview || !button.enabledInHierarchy || execution.Running) return;
                if (string.IsNullOrWhiteSpace(confirmation)) Execute();
                else { ShowConfirmation(true); cancel.Focus(); }
            };
            button.clicked += root.Submit;
            root.Add(button); root.Add(confirm); root.Add(result);
            if (preview) root.SetEnabled(false);
            else {
                Refresh(button, execution, availability, result);
                root.schedule.Execute(() => Refresh(button, execution, availability, result)).Every(250);
            }
            return root;

            static void Refresh(Button button, DebugExecution execution, Func<DebugResult> availability, Status result) {
                try {
                    var ready = availability?.Invoke() ?? DebugResult.Success();
                    button.SetEnabled(!execution.Running && ready.Outcome is DebugOutcome.Succeeded);
                    if (execution.Running) result.Set("Running...");
                    else if (ready.Outcome is not DebugOutcome.Succeeded) result.Set(ready.Message);
                    else if (execution.Result is DebugResult outcome) result.Set(outcome.Outcome + ": " + outcome.Message, outcome.Outcome is DebugOutcome.Failed);
                } catch (Exception error) { button.SetEnabled(false); result.Set(error.Message, true, error.ToString()); }
            }
        }
        private static VisualElement Field<T>(string label, T value, Action<T> changed, Func<IReadOnlyList<DebugChoice<T>>> choices, float? min, float? max, bool preview, DebugInputKind input) {
            if (choices != null) {
                if (preview) { var placeholder = new PopupField<string>(label, new List<string> { "Play choices" }, 0); placeholder.AddToClassList("debug-field"); placeholder.AddToClassList("debug-field-stacked"); return placeholder; }
                var values = ReadChoices(choices, label);
                var labels = values.Select(c => c.Label).ToList();
                var index = -1;
                for (var i = 0; i < values.Count; ++i) if (EqualityComparer<T>.Default.Equals(value, values[i].Value)) index = i;
                var field = new PopupField<string>(label, labels, index);
                field.AddToClassList("debug-field");
                field.AddToClassList("debug-field-stacked");
                if (index < 0) field.SetValueWithoutNotify("Unavailable value: " + value);
                field.userData = values;
                field.RegisterValueChangedCallback(e => { var next = field.index; var current = (IReadOnlyList<DebugChoice<T>>)field.userData; if (next >= 0 && next < current.Count) changed(current[next].Value); });
                return field;
            }
            if (typeof(T) == typeof(bool)) return Bind(new Toggle(label), value, changed);
            if (typeof(T) == typeof(int)) return min.HasValue ? Bind(new SliderInt(label, (int)min.Value, (int)max.Value), value, changed) : Bind(new IntegerField(label) { hideMobileInput = true, keyboardType = input == DebugInputKind.Integer ? TouchScreenKeyboardType.NumbersAndPunctuation : TouchScreenKeyboardType.NumberPad }, value, changed);
            if (typeof(T) == typeof(float)) return min.HasValue ? Bind(new Slider(label, min.Value, max.Value), value, changed) : Bind(new FloatField(label) { hideMobileInput = true, keyboardType = input == DebugInputKind.Decimal ? TouchScreenKeyboardType.DecimalPad : TouchScreenKeyboardType.NumbersAndPunctuation }, value, changed);
            if (typeof(T) == typeof(string)) return Bind(new TextField(label) { hideMobileInput = true, keyboardType = input == DebugInputKind.Digits ? TouchScreenKeyboardType.NumberPad : TouchScreenKeyboardType.Default }, value, changed);
            throw new InvalidOperationException("Unsupported Debug field: " + label);

            VisualElement Bind<TItem, TValue>(BaseField<TValue> field, TItem value, Action<TItem> changed) {
                field.SetValueWithoutNotify((TValue)(object)value);
                field.AddToClassList("debug-field");
                if (field is not Toggle) field.AddToClassList("debug-field-stacked");
                field.RegisterValueChangedCallback(e => {
                    // A keypad is a hint to the OS. Also check paste and hardware input.
                    if (input == DebugInputKind.Digits && (e.newValue is int number && number < 0 ||
                        e.newValue is string digits && digits.Any(c => c < '0' || c > '9'))) {
                        field.SetValueWithoutNotify(e.previousValue);
                        return;
                    }
                    changed((TItem)(object)e.newValue);
                });
                return field;
            }
        }

        private static IReadOnlyList<DebugChoice<T>> ReadChoices<T>(Func<IReadOnlyList<DebugChoice<T>>> provider, string label) {
            var values = provider() ?? throw new InvalidOperationException("Choices provider returned null: " + label);
            var labels = values.Select(c => c.Label).ToArray();
            if (labels.Any(string.IsNullOrWhiteSpace) || labels.Distinct(StringComparer.Ordinal).Count() != labels.Length) throw new InvalidOperationException("Choices require nonempty unique labels: " + label);
            return values;
        }
        private static bool IsEditing(VisualElement control) =>
            control is TextField or IntegerField or FloatField &&
            control.focusController?.focusedElement is VisualElement focus &&
            (focus == control || control.Contains(focus));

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