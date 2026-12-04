using System;
using UnityEngine;
namespace RiseOn.Debug {
    [AddComponentMenu("RiseOn/Debug/Flag Activator")]
    public class DebugFlagActivator : MonoBehaviour {
        [SerializeField] protected DebugFlagKey flag;
        public DebugFlagKey Flag { get => flag; set => flag = value; }
        protected virtual void Awake() {
            try { gameObject.SetActive(DebugFlagLookup.Read(flag)); }
            catch (ArgumentOutOfRangeException error) { throw new InvalidOperationException($"Missing Debug flag {(int)flag} on {gameObject.name} ({gameObject.scene.path}).", error); }
        }
    }
}