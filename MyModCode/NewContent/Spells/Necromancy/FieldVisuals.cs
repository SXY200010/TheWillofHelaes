using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.View.MapObjects;
using Kingmaker.Visual.Particles.FxSpawnSystem;
using UnityEngine;

namespace TheWillofHelaesSpells
{
    // The native gaze and flesh prefabs are authored for 30- and 20-foot fields.
    // Resize only the spawned instance. A pooled object restores its scale on return.
    [HarmonyPatch(typeof(AreaEffectView), "UpdateFxPosition")]
    internal static class FieldVisuals
    {
        private static readonly BlueprintGuid Symbol = BlueprintGuid.Parse(Id.LitSymbol);
        private static readonly BlueprintGuid Land = BlueprintGuid.Parse(Id.LandField);

        [HarmonyPostfix]
        private static void After(BlueprintAbilityAreaEffectReference ___m_Blueprint, IFxHandle ___m_SpawnedFx)
        {
            if (___m_Blueprint == null) return;
            var id = ___m_Blueprint.Guid;
            if (id != Symbol && id != Land) return;
            if (___m_SpawnedFx == null || !___m_SpawnedFx.IsSpawned || ___m_SpawnedFx.IsDestroyed) return;
            var fx = ___m_SpawnedFx.SpawnedObject;
            if (fx == null) return;
            var size = fx.GetComponent<FieldParticleSize>() ?? fx.AddComponent<FieldParticleSize>();
            size.Resize(id == Symbol ? 2f : 3f);
        }
    }

    public sealed class FieldParticleSize : MonoBehaviour
    {
        private bool applied;
        private Vector3 original;
        internal void Resize(float factor)
        {
            if (applied) return;
            original = transform.localScale;
            transform.localScale = new Vector3(original.x * factor, original.y, original.z * factor);
            applied = true;
        }

        private void OnDisable()
        {
            if (!applied) return;
            transform.localScale = original;
            applied = false;
        }
    }
}
