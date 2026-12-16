using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RiseOn.Proposition;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Debug.Editor {
    [Serializable, TypeRegistryItem("Build type is")]
    internal sealed class BuildTypeIs : global::RiseOn.Proposition.Proposition {
        [SerializeField] internal DebugBuildType type;
        public override bool Evaluate() { throw new InvalidOperationException("BuildTypeIs requires Debug's compile-time translator; it cannot evaluate runtime state."); }
    }
    [Serializable] internal sealed class DebugFlag {
        [HideInInspector] public int id;
        public string key = "NewFlag";
        [ShowInInspector, SerializeReference, HideLabel, AllowedPropositionTypes(typeof(BuildTypeIs), typeof(PropositionFormula), typeof(PropositionNot), typeof(PropositionTrue), typeof(PropositionFalse), typeof(PropositionExternal), typeof(PropositionSO))]
        public IProposition condition = new BuildTypeIs { type = DebugBuildType.Tester };
    }
    [Serializable] internal sealed class DebugFeatures { public bool commands = true; public bool console = true; public bool performance = true; internal string Bits => (commands ? "1" : "0") + (console ? "1" : "0") + (performance ? "1" : "0"); }



    internal static class DebugFlagCompiler {
        internal readonly struct Value {
            internal Value(bool value, string expression) { Result = value; Expression = expression; }
            internal bool Result { get; }
            internal string Expression { get; }
        }
        internal static Value Translate(IProposition proposition, DebugBuildType type) { return Visit(proposition, type, "root", new HashSet<IProposition>()); }
        private static Value Visit(IProposition node, DebugBuildType type, string path, HashSet<IProposition> visiting) {
            if (node == null || node is UnityEngine.Object obj && obj == null) throw new InvalidOperationException(path + ": missing proposition/source.");
            if (!visiting.Add(node)) throw new InvalidOperationException(path + ": cycle at " + node.GetType().FullName);
            try {
                switch (node) {
                    case BuildTypeIs leaf:
                        if (leaf.type is not (DebugBuildType.Final or DebugBuildType.Tester or DebugBuildType.Marketing)) throw new InvalidOperationException(path + ": invalid build type.");
                        return new(type == leaf.type, "(buildType is DebugBuildType." + leaf.type + ")");
                    case PropositionTrue: return new(true, "true");
                    case PropositionFalse: return new(false, "false");
                    case PropositionNot not: var operand = Visit(not.Proposition, type, path + ".Not", visiting); return new(!operand.Result, "!(" + operand.Expression + ")");
                    case PropositionExternal external: return Visit(external.Source, type, path + ".External", visiting);
                    case PropositionSO asset: return Visit(asset.Proposition, type, path + "." + asset.name, visiting);
                    case PropositionFormula formula:
                        if (formula.Operands == null || formula.Connective == null) throw new InvalidOperationException(path + ": missing connective/operands.");
                        var values = formula.Operands.Select((child, i) => Visit(child, type, path + ".Operands[" + i + "]", visiting)).ToArray();
                        var hits = values.Count(v => v.Result);
                        var sum = values.Length is 0 ? "0" : string.Join(" + ", values.Select(v => "(" + v.Expression + " ? 1 : 0)"));
                        return formula.Connective switch {
                            ConnectiveAnd => new(values.All(v => v.Result), values.Length is 0 ? "true" : "(" + string.Join(" && ", values.Select(v => v.Expression)) + ")"),
                            ConnectiveOr => new(values.Any(v => v.Result), values.Length is 0 ? "false" : "(" + string.Join(" || ", values.Select(v => v.Expression)) + ")"),
                            ConnectiveAtLeast least => new(hits >= least.Count, "(" + sum + " >= " + least.Count + ")"),
                            ConnectiveAtMost most => new(hits <= most.Count, "(" + sum + " <= " + most.Count + ")"),
                            _ => throw new InvalidOperationException(path + ": unsupported connective " + formula.Connective.GetType().FullName)
                        };
                    default: throw new InvalidOperationException(path + ": unsupported runtime proposition " + node.GetType().FullName);
                }
            } finally { visiting.Remove(node); }
        }
    }
}