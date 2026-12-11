# Contracts and flags

The game/SDK integration dev reads `DebugSdk.BuildType` before init and automatically applies the owner's policy. Production assembly only references `RiseOn.Debug` , not Tools. The three features Commands/Console/Performance only say compiled capabilities, not open menu or ready SDK.

 `DebugFlags.<Key>` is const according to compilation; Combine runtime state at the call site.  `DebugFlagKey` has a stable ID number. Dev adds `DebugFlagActivator` to the initial active object and selects the key; Awake calls SetActive once. Flag false does not strip game objects/code/assets. Components do not run Awake on objects that are not active. Inherited components have protected virtual Awake.

Key rename via settings keeps ID; If you delete the key you are using, you must edit callers/components before applying flags and tools. Serialized key lacks object/scene message, does not turn into false. Final holds the contract, flags, enum and components; no facade opens tools no-op.

[About README](../README.md)
