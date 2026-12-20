using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

internal static class SetupActionChecks {
    // Execute the real adapter without starting Unity. Production AssetDatabase/compiler
    // integration is exercised separately by the package's Editor tests.
    internal static void Run() {
        var root = Directory.GetCurrentDirectory();
        var source = File.ReadAllText(Path.Combine(root, "Editor/DebugSetupAction.cs"));
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("DebugSetupActionChecks-" + Guid.NewGuid().ToString("N"),
            new[] { CSharpSyntaxTree.ParseText(source), CSharpSyntaxTree.ParseText(Fixture) }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success) throw new InvalidOperationException(string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        var assembly = Assembly.Load(stream.ToArray());
        try { Console.WriteLine(assembly.GetType("RiseOn.Debug.Editor.Fixture").GetMethod("Run").Invoke(null, null)); }
        catch (TargetInvocationException error) { throw error.InnerException ?? error; }
    }
    const string Fixture = @"
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace RiseOn.Core.Editor {
 public enum ActionKind { Mutation, Edit }
 public sealed class EmptyActionInput { }
 public static class ActionInput { public static T Parse<T>(string json) where T:new() {
  using var document=JsonDocument.Parse(json ?? ""{}"");
  if(document.RootElement.ValueKind!=JsonValueKind.Object || document.RootElement.EnumerateObject().Any()) throw new ArgumentException(); return new T();
 } }
 public sealed class ActionDescriptor { public string id,description,sideEffects; public ActionKind kind; public bool headless,requiresRequestId,requiresRecompile; }
 public sealed class FileChange { public string path,beforeHash,afterHash,operation; public FileChange(string p,string b,string a,string o){path=p;beforeHash=b;afterHash=a;operation=o;} }
 public sealed class ActionPlan { public string actionId,inputJson,revision,preparationJson; public List<FileChange> changes; public bool requiresRecompile; public string[] warnings; }
 public sealed class ActionResult { public string status,errorCode,message; public bool changed,requiresRecompile; public List<FileChange> changes; }
 public interface ICoreAction { ActionDescriptor Descriptor {get;} ActionPlan Preview(string json); ActionResult Apply(ActionPlan plan,string revision); }
}
namespace RiseOn.Debug.Editor {
 using RiseOn.Core.Editor;
 internal sealed class DebugSetupBackend:IDebugSetupBackend {
  public string Revision=>""r""; public string State=>""s""; public bool Playing=>false;
  public List<FileChange> Preview(string id)=>throw new Exception(""Unexpected production backend"");
  public void Apply(string id)=>throw new Exception(""Unexpected production backend""); public List<FileChange> Readback(List<FileChange> changes)=>changes;
 }
 public static class Fixture {
  sealed class Backend:IDebugSetupBackend {
   internal string revision=""r"",state=""s""; internal int writes; internal bool playing; internal Action preview; internal Exception failure;
   internal List<FileChange> changes=new(){new(""Assets/Debug.input"",""old"",""new"",""update"")};
   public string Revision=>revision; public string State=>state; public bool Playing=>playing;
   public List<FileChange> Preview(string id){preview?.Invoke(); return changes.Select(c=>new FileChange(c.path,c.beforeHash,c.afterHash,c.operation)).ToList();}
   public void Apply(string id){writes++;if(failure!=null)throw failure;} public List<FileChange> Readback(List<FileChange> changes)=>changes;
  }
  public static string Run(){int checks=0;
   void Check(bool valid){if(!valid)throw new Exception(""Debug setup action control failed: ""+checks);checks++;}
   var b=new Backend();var a=new DebugSetupAction(DebugSetupAction.ApplyCatalog,b);var p=a.Preview(""{}"");
   Check(b.writes==0 && p.requiresRecompile && a.Descriptor.headless && a.Descriptor.requiresRequestId);
   Check(a.Apply(p,p.revision).status==""applied"" && b.writes==1);
   foreach(var edit in new[]{""revision"",""state"",""output"",""list"",""preparation"",""action""}){
    b=new Backend();a=new DebugSetupAction(DebugSetupAction.ApplyCatalog,b);p=a.Preview(""{}"");
    if(edit==""revision"")b.revision=""changed"";if(edit==""state"")b.state=""changed"";
    if(edit==""output"")b.changes[0].beforeHash=""changed"";if(edit==""list"")p.changes.Clear();
    if(edit==""preparation"")p.preparationJson=""changed"";if(edit==""action"")p.actionId=DebugSetupAction.Create;
    Check(a.Apply(p,p.revision).status==(edit==""action""?""invalidInput"":""stalePlan"") && b.writes==0);
   }
   b=new Backend();a=new DebugSetupAction(DebugSetupAction.PreviewCatalog,b);p=a.Preview(""{}"");
   Check(a.Apply(p,p.revision).status==""previewed"" && b.writes==0 && !p.requiresRecompile);
   b=new Backend();b.changes.Clear();a=new DebugSetupAction(DebugSetupAction.ApplyCatalog,b);p=a.Preview(""{}"");
   Check(a.Apply(p,p.revision).status==""noOp"" && b.writes==0 && !p.requiresRecompile);
   b=new Backend();a=new DebugSetupAction(DebugSetupAction.ApplyCatalog,b);p=a.Preview(""{}"");b.playing=true;
   Check(a.Apply(p,p.revision).status==""unsupportedMode"" && b.writes==0);
   b=new Backend();a=new DebugSetupAction(DebugSetupAction.ApplyCatalog,b);b.preview=()=>b.state=""changed"";
   bool refused=false;try{a.Preview(""{}"");}catch(InvalidOperationException){refused=true;}Check(refused && b.writes==0);
   foreach(var error in new Exception[]{new IOException(""PRIVATE""),new InvalidOperationException(""PRIVATE"")}){
    b=new Backend{failure=error};a=new DebugSetupAction(DebugSetupAction.ApplyCatalog,b);p=a.Preview(""{}"");var result=a.Apply(p,p.revision);
    Check(!result.message.Contains(""PRIVATE"") && result.status==(error is IOException?""writeFailed"":""needsInput""));
   }
   return ""Debug setup action checks passed: ""+checks;
  }
 }
}";
}