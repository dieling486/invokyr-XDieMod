using System.Collections.Generic;
using _200_Dev.Entities;
using Entities.Player.Behaviours.Throw;
using Items;
using Mirror;
using UnityEngine;

namespace InvokyrHostArmory
{
    internal static class DiceSpawner
    {
        private static SODiceTool PickRandomDie()
        {
            var lookup = SOItemLookup.Instance;
            var dice = lookup != null ? lookup.diceTools : null;
            if (dice == null)
            {
                return null;
            }

            var seen = new HashSet<ulong>();
            var pool = new List<SODiceTool>();
            for (int i = 0; i < dice.Count; i++)
            {
                SODiceTool data = dice[i];
                // The native post-throw check rejects board-only dice on the floor.
                if (data == null || data.prefab == null || data.useRequireHitBoard)
                {
                    continue;
                }
                var faces = data.diceRotationInfos;
                if (faces != null && faces.Length > 0 && seen.Add(data.Id))
                {
                    pool.Add(data);
                }
            }

            return pool.Count == 0 ? null : pool[System.Random.Shared.Next(pool.Count)];
        }

        public static string RollRandom()
        {
            if (!NetworkServer.active)
            {
                return "Only the host can roll dice.";
            }
            var host = EntityManager.Me;
            var camera = Camera.main;
            var owner = host != null ? host.connectionToClient : null;
            if (owner == null || camera == null)
            {
                return "Start or load a game first.";
            }

            SODiceTool data = PickRandomDie();
            if (data == null)
            {
                return "No dice available for a ground roll.";
            }

            var view = camera.transform;
            var forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = host.transform.forward;
            }
            Vector3 position = view.position + forward * 2f - Vector3.up * 0.15f;
            GameObject instance = Object.Instantiate(data.prefab, position, Random.rotationUniform);
            if (instance == null)
            {
                return "Could not create a die.";
            }

            bool launched = false;
            NetworkIdentity identity = null;
            try
            {
                identity = instance.GetComponent<NetworkIdentity>();
                var die = instance.GetComponent<DiceTool>();
                if (identity == null || die == null || die.Collider == null || die.rb == null)
                {
                    return "Invalid dice prefab.";
                }

                // SrvGmDropDice and ToolExtensionDiceThrower.SrvThrow both initialize
                // the die before spawning it with the local player's connection.
                die.DiceData = data;
                die.SrvSetAvailable(false);
                die.HitBoard = false;
                NetworkServer.Spawn(instance, owner);
                if (identity.netId == 0 || identity.connectionToClient?.connectionId != owner.connectionId)
                {
                    return "Could not assign the die to the host.";
                }

                // Use the native dice thrower so the effect belongs to the host,
                // independently of the last player to take a turn on the board.
                die.CliEnableTransformReplication();
                die.SrvStartAutonomousRoll(host);
                Vector3 velocity = forward * 0.35f + Vector3.down * 0.5f;
                ThrowBase.LaunchWithImpulse(die, velocity * die.rb.mass, Vector3.zero);
                launched = true;
                Plugin.Logger.LogInfo($"Native dice drop: {data.name}, netId={die.netId}, kinematic={die.rb.isKinematic}, trigger={die.Collider.isTrigger}");
                return $"Rolling: {data.name}";
            }
            finally
            {
                if (!launched && instance != null)
                {
                    if (identity != null && identity.netId != 0)
                    {
                        NetworkServer.Destroy(instance);
                    }
                    else
                    {
                        Object.Destroy(instance);
                    }
                }
            }
        }
    }
}
