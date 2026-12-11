using System;
using System.Collections.Generic;
using _200_Dev.Items.Tools;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Items;
using Mirror;
using UnityEngine;

namespace InvokyrHostArmory
{
    /// <summary>
    /// Host-authoritative ammo patches for HunterGunTool and FlamethrowerTool (both derive from Items.BatteryTool).
    /// Mirror syncs batteryLevel to all clients automatically, so only the host needs this mod.
    /// </summary>
    internal static class AmmoPatches
    {
        private static readonly Dictionary<string, float> BaseCapacity = new Dictionary<string, float>();

        public static void Apply(Harmony harmony)
        {
            Patch(harmony, nameof(BatteryTool.OnStartServer), prefix: nameof(OnStartServerPrefix));
            Patch(harmony, nameof(BatteryTool.SrvTryBeginBatteryUse), prefix: nameof(TryBeginPrefix));
            Patch(harmony, nameof(BatteryTool.SrvTryConsumeBattery), prefix: nameof(TryConsumePrefix));
            Patch(harmony, nameof(BatteryTool.Update), prefix: nameof(UpdatePrefix));
            Patch(harmony, nameof(BatteryTool.DeserializeSyncVars), postfix: nameof(DeserializePostfix));
        }

        private static void Patch(Harmony harmony, string method, string prefix = null, string postfix = null)
        {
            var target = AccessTools.Method(typeof(BatteryTool), method);
            if (target == null)
            {
                Plugin.Logger.LogError($"BatteryTool.{method} not found; game version may have changed.");
                return;
            }
            harmony.Patch(
                target,
                prefix: prefix == null ? null : new HarmonyMethod(typeof(AmmoPatches), prefix),
                postfix: postfix == null ? null : new HarmonyMethod(typeof(AmmoPatches), postfix));
        }

        private static Plugin.WeaponConfig ConfigFor(BatteryTool tool)
        {
            if (tool == null)
            {
                return null;
            }
            if (tool.TryCast<HunterGunTool>() != null)
            {
                return Plugin.Gun;
            }
            if (tool.TryCast<FlamethrowerTool>() != null)
            {
                return Plugin.Flamethrower;
            }
            return null;
        }

        private static bool HostApplies(BatteryTool tool, out Plugin.WeaponConfig config)
        {
            config = null;
            if (!Plugin.AmmoEnabled.Value || !NetworkServer.active)
            {
                return false;
            }
            config = ConfigFor(tool);
            return config != null;
        }

        private static bool IsInfinite(BatteryTool tool)
        {
            return HostApplies(tool, out var config) && config.Infinite.Value;
        }

        private static float GetOrRecordBaseCapacity(BatteryTool tool)
        {
            string key = tool.GetIl2CppType().FullName;
            if (!BaseCapacity.TryGetValue(key, out float baseCap))
            {
                baseCap = tool.batteryCapacity;
                BaseCapacity[key] = baseCap;
            }
            return baseCap;
        }

        private static void OnStartServerPrefix(BatteryTool __instance)
        {
            try
            {
                if (!HostApplies(__instance, out var config))
                {
                    return;
                }
                float baseCap = GetOrRecordBaseCapacity(__instance);
                bool discrete = __instance.drainMode == EBatteryDrainMode.Discrete;
                float scaled = AmmoMath.ScaledCapacity(baseCap, config.Multiplier.Value, discrete);
                if (scaled != __instance.batteryCapacity)
                {
                    __instance.batteryCapacity = scaled;
                    Plugin.Logger.LogInfo($"{__instance.GetIl2CppType().Name}: capacity {baseCap} -> {scaled}");
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"Scaling weapon ammo failed: {e}");
            }
        }

        private static bool TryBeginPrefix(BatteryTool __instance, ref bool __result)
        {
            try
            {
                if (!IsInfinite(__instance))
                {
                    return true;
                }
                if (__instance.SrvLevel < __instance.batteryCapacity)
                {
                    __instance.SrvSetBatteryLevel(__instance.batteryCapacity);
                }
                if (__instance.drainMode != EBatteryDrainMode.Discrete)
                {
                    return true; // Continuous (Flamethrower): allow start, UpdatePrefix blocks drain.
                }
                __result = true;
                return false;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"Infinite ammo hook failed: {e}");
                return true;
            }
        }

        private static bool TryConsumePrefix(BatteryTool __instance, ref bool __result)
        {
            if (!IsInfinite(__instance))
            {
                return true;
            }
            __result = true;
            return false;
        }

        private static bool UpdatePrefix(BatteryTool __instance)
        {
            return !IsInfinite(__instance);
        }

        private static void DeserializePostfix(BatteryTool __instance)
        {
            try
            {
                if (NetworkServer.active || __instance == null || ConfigFor(__instance) == null)
                {
                    return;
                }
                float capacity = AmmoMath.ClientCapacity(__instance.batteryCapacity, __instance.batteryLevel);
                if (capacity != __instance.batteryCapacity)
                {
                    __instance.batteryCapacity = capacity;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"Updating client ammo UI capacity failed: {e}");
            }
        }

        /// <summary>
        /// Immediately reapplies current multiplier settings and refills all active Hunter Guns and Flamethrowers in the scene.
        /// </summary>
        public static int RefillAndRescaleActiveWeapons()
        {
            if (!NetworkServer.active)
            {
                return -1;
            }

            int updated = 0;
            try
            {
                Il2CppArrayBase<BatteryTool> tools = UnityEngine.Object.FindObjectsOfType<BatteryTool>(true);
                for (int i = 0; i < tools.Length; i++)
                {
                    BatteryTool tool = tools[i];
                    if (tool == null || tool.gameObject == null || !tool.gameObject.scene.IsValid() || tool.netId == 0)
                    {
                        continue;
                    }
                    Plugin.WeaponConfig config = ConfigFor(tool);
                    if (config == null)
                    {
                        continue;
                    }
                    float baseCap = GetOrRecordBaseCapacity(tool);
                    bool discrete = tool.drainMode == EBatteryDrainMode.Discrete;
                    float targetCap = Plugin.AmmoEnabled.Value
                        ? AmmoMath.ScaledCapacity(baseCap, config.Multiplier.Value, discrete)
                        : baseCap;

                    tool.batteryCapacity = targetCap;
                    tool.SrvSetBatteryLevel(targetCap);
                    updated++;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"Failed to refill active weapons: {e}");
            }
            return updated;
        }
    }
}
