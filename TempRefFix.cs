using System;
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
        OSACache = new();
    
    private static readonly ConditionalWeakTable<Storage, StrongBox<bool>>
        StorageCache = new();
    
    private static readonly Action<SimTemperatureTransfer> UnregisterMethod =
        AccessTools.MethodDelegate<Action<SimTemperatureTransfer>>(
            AccessTools.Method(typeof(SimTemperatureTransfer), "SimUnregister"));
    
    private static readonly Action<SimTemperatureTransfer> RegisterMethod =
        AccessTools.MethodDelegate<Action<SimTemperatureTransfer>>(
            AccessTools.Method(typeof(SimTemperatureTransfer), "SimRegister"));

    private static readonly Action<SimulatedTemperatureAdjuster, SimTemperatureTransfer> AdjRegMethod =
        AccessTools.MethodDelegate<Action<SimulatedTemperatureAdjuster, SimTemperatureTransfer>>(
            AccessTools.Method(typeof(SimulatedTemperatureAdjuster), "Register"));
    
    private static readonly AccessTools.FieldRef<SimulatedTemperatureAdjuster, Storage> StorageRef = 
        AccessTools.FieldRefAccess<SimulatedTemperatureAdjuster, Storage>("storage");
    
    private static readonly AccessTools.FieldRef<SimulatedTemperatureAdjuster, bool> ActiveRef =
        AccessTools.FieldRefAccess<SimulatedTemperatureAdjuster, bool>("active");
    
    private static bool IsRefrigerator(Storage storage)
    {
        if (storage == null)
            return false;

        return StorageCache.GetValue(
            storage,
            store => new StrongBox<bool>(store.gameObject.GetDef<RefrigeratorController.Def>() != null)).Value;
    }
    
    private static void UpdateSurfaceAreas(SimulatedTemperatureAdjuster adjuster, GameObject item, bool isolated)
    {
        if (item == null)
            return;

        SimTemperatureTransfer transfer = item.GetComponent<SimTemperatureTransfer>();
        if (transfer == null)
            return;
        
        OriginalSurfaceArea original = OSACache.GetValue(
            transfer,
            component => new OriginalSurfaceArea(component.SurfaceArea));
        float targetSurfaceArea = isolated ? 0f : original.Value;

        if (!Mathf.Approximately(transfer.SurfaceArea, targetSurfaceArea))
        {
            UnregisterMethod(transfer);
            transfer.SurfaceArea = targetSurfaceArea;
            RegisterMethod(transfer);
            if (isolated && adjuster != null)
            {
                AdjRegMethod(adjuster, transfer);
            }
        }
    }
    
    private static void UpdateAllItems(SimulatedTemperatureAdjuster __instance, bool isolated)
    {
        Storage storage = StorageRef(__instance);
        if (!IsRefrigerator(storage))
            return;
        
        foreach (GameObject item in storage.items)
        {
            UpdateSurfaceAreas(__instance, item, isolated);
        }
    }
    
    [HarmonyPatch(typeof(SimulatedTemperatureAdjuster), "OnStorageChanged")]
    public class OnStorageChangedPatch
    {
        public static void Postfix(SimulatedTemperatureAdjuster __instance, object data)
        {
            if (data is not GameObject item)
                return;

            Storage storage = StorageRef(__instance);
            if (!IsRefrigerator(storage))
                return;
            
            bool active = ActiveRef(__instance);
            bool shouldIsolate = active && storage.items.Contains(item);
            
            UpdateSurfaceAreas(__instance, item, shouldIsolate);
        }
    }
    
    [HarmonyPatch(typeof(SimulatedTemperatureAdjuster), "OnActivechanged")]
    public class OnActivechangedPatch
    {
        public static void Postfix(SimulatedTemperatureAdjuster __instance)
        {
            UpdateAllItems(__instance, ActiveRef(__instance));
        }
    }
    
    [HarmonyPatch(typeof(SimulatedTemperatureAdjuster), nameof(SimulatedTemperatureAdjuster.CleanUp))]
    public class CleanUpPatch
    {
        public static void Prefix(SimulatedTemperatureAdjuster __instance)
        {
            UpdateAllItems(__instance, false);
        }
    }
}