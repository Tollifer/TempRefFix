using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace TempRefFix;

public class TempRefFix
{
    private sealed class OriginalSurfaceArea(float value)
    {
        public float Value { get; } = value;
    }
    
    private static readonly ConditionalWeakTable<SimTemperatureTransfer, OriginalSurfaceArea>
        OriginalSurfaceAreas = new();

    private static readonly MethodInfo UnregisterMethod =
        AccessTools.Method(typeof(SimTemperatureTransfer), "SimUnregister");

    private static readonly MethodInfo RegisterMethod =
        AccessTools.Method(typeof(SimTemperatureTransfer), "SimRegister");
    
    private static void UpdateSurfaceAreas(RefrigeratorController.StatesInstance instance)
    {
        if (instance.storage == null)
            return;

        float isolateBelowTemperature = instance.def.simulatedInternalTemperature
                                        + instance.def.activeCoolingStartBuffer;

        foreach (GameObject item in instance.storage.items)
        {
            if (item == null)
                continue;

            SimTemperatureTransfer transfer = item.GetComponent<SimTemperatureTransfer>();
            PrimaryElement primaryElement = item.GetComponent<PrimaryElement>();
            if (transfer == null || primaryElement == null)
                continue;

            OriginalSurfaceArea original = OriginalSurfaceAreas.GetValue(
                transfer,
                component => new OriginalSurfaceArea(component.SurfaceArea));
            float targetSurfaceArea = primaryElement.Temperature < isolateBelowTemperature
                ? 0f
                : original.Value;
            if (Mathf.Approximately(transfer.SurfaceArea, targetSurfaceArea))
                continue;

            UnregisterMethod.Invoke(transfer, null);
            transfer.SurfaceArea = targetSurfaceArea;
            RegisterMethod.Invoke(transfer, null);
        }
    }

    [HarmonyPatch]
    public class RefrigeratorPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            string[] configNames =
            [
                nameof(RefrigeratorController.StatesInstance.SetEnergySaver),
                nameof(RefrigeratorController.StatesInstance.RefreshTemperatureAdjuster)
            ];

            foreach (string name in configNames)
            {
                yield return AccessTools.Method(typeof(RefrigeratorController.StatesInstance), name);
            }
        }
        
        public static void Postfix(
            RefrigeratorController.StatesInstance __instance)
        {
            UpdateSurfaceAreas(__instance);
        }
    }
    
    [HarmonyPatch(typeof(Storage), "ApplyStoredItemModifiers")]
    public class StorageItemRemovedPatch
    {
        public static void Postfix(GameObject go, bool is_stored)
        {
            if (is_stored || go == null)
                return;

            SimTemperatureTransfer transfer = go.GetComponent<SimTemperatureTransfer>();
            if (transfer == null
                || !OriginalSurfaceAreas.TryGetValue(transfer, out OriginalSurfaceArea original)
                || Mathf.Approximately(transfer.SurfaceArea, original.Value))
                return;

            UnregisterMethod.Invoke(transfer, null);
            transfer.SurfaceArea = original.Value;
            RegisterMethod.Invoke(transfer, null);
        }
    }
}