using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace InvokyrHostArmory
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BasePlugin
    {
        public const string PluginGuid = "com.custom.invokyr.hostarmory";
        public const string PluginName = "InvokyrHostArmory";
        public const string PluginVersion = "1.3.0";

        internal static ManualLogSource Logger;

        internal static ConfigEntry<string> ToggleKey;
        internal static ConfigEntry<float> SpawnDistance;
        internal static ConfigEntry<bool> AmmoEnabled;
        internal static WeaponConfig Gun;
        internal static WeaponConfig Flamethrower;

        internal sealed class WeaponConfig
        {
            public ConfigEntry<bool> Infinite;
            public ConfigEntry<float> Multiplier;
        }

        public override void Load()
        {
            Logger = base.Log;

            ToggleKey = Config.Bind("General", "ToggleKey", "F6", new ConfigDescription(
                "Key that opens and closes the Host Armory menu (Unity Input System key name, e.g. F1-F12, Insert, Home).",
                null, new ConfigurationManagerAttributes { DispName = "Menu Toggle Key", Order = 30 }));

            SpawnDistance = Config.Bind("General", "SpawnDistance", 1.2f, new ConfigDescription(
                "Distance in meters in front of the host where spawned weapons appear.",
                new AcceptableValueRange<float>(0.3f, 5f),
                new ConfigurationManagerAttributes { DispName = "Spawn Distance (m)", Order = 20 }));

            AmmoEnabled = Config.Bind("General", "AmmoEnabled", true, new ConfigDescription(
                "Master switch for Hunter Gun & Flamethrower ammo patches. Host-authoritative: only the host needs the mod.",
                null, new ConfigurationManagerAttributes { DispName = "Enable Ammo Mod", Order = 10 }));

            Gun = BindWeapon("Gun", "shots", "Hunter Gun");
            Flamethrower = BindWeapon("Flamethrower", "fuel", "Flamethrower");

            AmmoPatches.Apply(new Harmony(PluginGuid));
            AddComponent<ArmoryBehaviour>();

            Logger.LogInfo($"{PluginName} {PluginVersion} loaded. Press {ToggleKey.Value} in a hosted game to open the Armory menu.");
        }

        private WeaponConfig BindWeapon(string section, string unit, string display)
        {
            return new WeaponConfig
            {
                Infinite = Config.Bind(section, "Infinite", true, new ConfigDescription(
                    $"{display} never runs out of {unit}.",
                    null, new ConfigurationManagerAttributes { DispName = $"{display}: Infinite {unit}", Order = 2 })),
                Multiplier = Config.Bind(section, "Multiplier", 1f, new ConfigDescription(
                    $"Multiplies the {display.ToLowerInvariant()}'s {unit} capacity (2 = twice as much).",
                    new AcceptableValueRange<float>(AmmoMath.MinMultiplier, AmmoMath.MaxMultiplier),
                    new ConfigurationManagerAttributes { DispName = $"{display}: {unit} Multiplier", Order = 1 }))
            };
        }
    }
}
