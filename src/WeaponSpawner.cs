using System;
using System.Collections.Generic;
using _200_Dev.Entities;
using _200_Dev.Items.Tools;
using _200_Dev.Utility;
using Entities.Player;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Items;
using Mirror;
using UnityEngine;

namespace InvokyrHostArmory
{
    internal enum WeaponKind
    {
        HunterGun,
        Flamethrower
    }

    internal static class WeaponSpawner
    {
        private static SOTool _cachedGun;
        private static SOTool _cachedFlamethrower;

        public static void ClearCache()
        {
            _cachedGun = null;
            _cachedFlamethrower = null;
        }

        public static SOTool FindWeaponTool(WeaponKind kind)
        {
            if (kind == WeaponKind.HunterGun && _cachedGun != null && _cachedGun.prefab != null)
            {
                return _cachedGun;
            }
            if (kind == WeaponKind.Flamethrower && _cachedFlamethrower != null && _cachedFlamethrower.prefab != null)
            {
                return _cachedFlamethrower;
            }

            SOTool found = SearchInAvailableTools(kind) ?? SearchInAllLoadedTools(kind);
            if (found != null)
            {
                if (kind == WeaponKind.HunterGun)
                {
                    _cachedGun = found;
                }
                else
                {
                    _cachedFlamethrower = found;
                }
            }
            return found;
        }

        private static SOTool SearchInAvailableTools(WeaponKind kind)
        {
            try
            {
                ItemManager mgr = ItemManager.Instance;
                if (mgr == null || mgr.AvailableTools == null)
                {
                    return null;
                }
                var list = mgr.AvailableTools;
                for (int i = 0; i < list.Count; i++)
                {
                    if (MatchesWeapon(list[i], kind))
                    {
                        return list[i];
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Error scanning ItemManager.AvailableTools: {e.Message}");
            }
            return null;
        }

        private static SOTool SearchInAllLoadedTools(WeaponKind kind)
        {
            try
            {
                Il2CppArrayBase<SOTool> all = Resources.FindObjectsOfTypeAll<SOTool>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (MatchesWeapon(all[i], kind))
                    {
                        return all[i];
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Error scanning Resources SOTool assets: {e.Message}");
            }
            return null;
        }

        private static bool MatchesWeapon(SOTool tool, WeaponKind kind)
        {
            if (tool == null || tool.prefab == null)
            {
                return false;
            }
            try
            {
                if (kind == WeaponKind.HunterGun)
                {
                    return tool.prefab.GetComponentInChildren<HunterGunTool>(true) != null;
                }
                if (kind == WeaponKind.Flamethrower)
                {
                    return tool.prefab.GetComponentInChildren<FlamethrowerTool>(true) != null;
                }
            }
            catch
            {
            }
            return false;
        }

        public static List<PlayerEntity> GetAllPlayers()
        {
            var result = new List<PlayerEntity>();
            try
            {
                var nativeList = new Il2CppSystem.Collections.Generic.List<PlayerEntity>();
                EntityManager.GetAllPlayersNoAlloc(nativeList);
                for (int i = 0; i < nativeList.Count; i++)
                {
                    PlayerEntity p = nativeList[i];
                    if (p != null)
                    {
                        result.Add(p);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Could not query players: {e.Message}");
            }
            return result;
        }

        public static string SpawnInFrontOfHost(WeaponKind kind, int quantity)
        {
            if (!NetworkServer.active)
            {
                return "Only the host can spawn weapons.";
            }

            ItemDropManager dropManager = NetworkSingleton<ItemDropManager>.instance;
            if (dropManager == null)
            {
                return "Not in a run yet. Start or load a game first.";
            }

            SOTool tool = FindWeaponTool(kind);
            if (tool == null)
            {
                return $"Could not find {DisplayName(kind)} asset. Load into a game first.";
            }

            if (!TryGetHostSpawnFrame(out Vector3 origin, out Vector3 forward, out Vector3 right, out float dist))
            {
                return "No player camera found.";
            }

            quantity = Math.Clamp(quantity, 1, 10);
            int spawned = 0;
            for (int i = 0; i < quantity; i++)
            {
                float offset = (i - (quantity - 1) / 2f) * 0.35f;
                Vector3 pos = origin + forward * dist + right * offset + Vector3.down * 0.3f;
                if (SpawnSingle(dropManager, tool, pos))
                {
                    spawned++;
                }
            }

            return spawned > 0
                ? $"Spawned {spawned} x {DisplayName(kind)}."
                : $"The game refused to spawn {DisplayName(kind)}.";
        }

        public static string SpawnKitInFrontOfHost()
        {
            if (!NetworkServer.active)
            {
                return "Only the host can spawn weapons.";
            }

            ItemDropManager dropManager = NetworkSingleton<ItemDropManager>.instance;
            if (dropManager == null)
            {
                return "Not in a run yet. Start or load a game first.";
            }

            SOTool gun = FindWeaponTool(WeaponKind.HunterGun);
            SOTool flamer = FindWeaponTool(WeaponKind.Flamethrower);
            if (gun == null && flamer == null)
            {
                return "Could not find Hunter Gun or Flamethrower assets.";
            }

            if (!TryGetHostSpawnFrame(out Vector3 origin, out Vector3 forward, out Vector3 right, out float dist))
            {
                return "No player camera found.";
            }

            int playerCount = Math.Max(1, GetAllPlayers().Count);
            int gunsSpawned = 0;
            int flamersSpawned = 0;

            for (int i = 0; i < playerCount; i++)
            {
                float offset = (i - (playerCount - 1) / 2f) * 0.45f;
                if (gun != null)
                {
                    Vector3 gunPos = origin + forward * dist + right * offset + Vector3.down * 0.3f;
                    if (SpawnSingle(dropManager, gun, gunPos))
                    {
                        gunsSpawned++;
                    }
                }
                if (flamer != null)
                {
                    Vector3 flamerPos = origin + forward * (dist + 0.35f) + right * offset + Vector3.down * 0.3f;
                    if (SpawnSingle(dropManager, flamer, flamerPos))
                    {
                        flamersSpawned++;
                    }
                }
            }

            return $"Kit for {playerCount} player(s): spawned {gunsSpawned} Gun(s) + {flamersSpawned} Flamethrower(s).";
        }

        public static string DropKitAtEachPlayer()
        {
            if (!NetworkServer.active)
            {
                return "Only the host can spawn weapons.";
            }

            ItemDropManager dropManager = NetworkSingleton<ItemDropManager>.instance;
            if (dropManager == null)
            {
                return "Not in a run yet. Start or load a game first.";
            }

            SOTool gun = FindWeaponTool(WeaponKind.HunterGun);
            SOTool flamer = FindWeaponTool(WeaponKind.Flamethrower);
            if (gun == null && flamer == null)
            {
                return "Could not find Hunter Gun or Flamethrower assets.";
            }

            List<PlayerEntity> players = GetAllPlayers();
            if (players.Count == 0)
            {
                return "No players found in the lobby.";
            }

            int playersServed = 0;
            foreach (PlayerEntity player in players)
            {
                if (player == null || player.transform == null)
                {
                    continue;
                }
                Vector3 basePos = player.transform.position;
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f)
                {
                    fwd = Vector3.forward;
                }
                fwd = fwd.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);

                float dropDist = Physics.Raycast(basePos + Vector3.up * 0.8f, fwd, 1.1f) ? 0.3f : 0.75f;
                bool any = false;
                if (gun != null && SpawnSingle(dropManager, gun, basePos + fwd * dropDist - right * 0.25f + Vector3.up * 0.35f))
                {
                    any = true;
                }
                if (flamer != null && SpawnSingle(dropManager, flamer, basePos + fwd * dropDist + right * 0.25f + Vector3.up * 0.35f))
                {
                    any = true;
                }
                if (any)
                {
                    playersServed++;
                }
            }

            return playersServed > 0
                ? $"Dropped Hunter Gun + Flamethrower at {playersServed} player(s)."
                : "Could not drop kits at any player.";
        }

        private static bool TryGetHostSpawnFrame(out Vector3 origin, out Vector3 forward, out Vector3 right, out float dist)
        {
            origin = Vector3.zero;
            forward = Vector3.forward;
            right = Vector3.right;
            dist = 1.2f;

            Camera main = Camera.main;
            if (main == null)
            {
                return false;
            }

            Transform tr = main.transform;
            origin = tr.position;
            forward = tr.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = tr.up;
            }
            forward = forward.normalized;
            right = Vector3.Cross(Vector3.up, forward);
            dist = Mathf.Clamp(Plugin.SpawnDistance.Value, 0.3f, 5f);
            if (Physics.Raycast(origin, forward, dist + 0.3f))
            {
                dist = 0.35f;
            }
            return true;
        }

        private static bool SpawnSingle(ItemDropManager dropManager, SOTool tool, Vector3 pos)
        {
            try
            {
                var rot = new Il2CppSystem.Nullable<Quaternion>(Quaternion.identity);
                if (dropManager.SrvSpawnToolOnGround(tool, pos, rot) != null)
                {
                    return true;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"SrvSpawnToolOnGround failed for {tool.name}, trying direct spawn: {e.Message}");
            }

            try
            {
                GameObject go = UnityEngine.Object.Instantiate(tool.prefab, pos, Quaternion.identity);
                if (go == null)
                {
                    return false;
                }
                if (go.GetComponent<NetworkIdentity>() == null)
                {
                    UnityEngine.Object.Destroy(go);
                    Plugin.Logger.LogWarning($"{tool.name} prefab has no NetworkIdentity; cannot network-spawn.");
                    return false;
                }
                NetworkServer.Spawn(go);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"Direct spawn failed for {tool.name}: {e}");
                return false;
            }
        }

        public static string DisplayName(WeaponKind kind)
        {
            return kind == WeaponKind.HunterGun ? "Hunter Gun" : "Flamethrower";
        }
    }
}
