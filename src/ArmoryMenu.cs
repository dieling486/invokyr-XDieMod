using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using User;

namespace InvokyrHostArmory
{
    internal static class ArmoryMenu
    {
        private sealed class MenuRow
        {
            public string Header;
            public Func<string> GetLabel;
            public Action OnActivate;
            public Action<int> OnAdjust;
        }

        private static readonly List<MenuRow> Rows = new List<MenuRow>();
        private static bool _rowsBuilt;
        private static bool _open;
        private static bool _blockedGameInput;
        private static bool _guiFailed;
        private static int _selected;
        private static int _quantity = 1;
        private static string _status = "";
        private static float _statusUntil;
        private static float _nextRepeat;
        private static Key _toggleKey = Key.F6;
        private static bool _toggleKeyParsed;

        private static void EnsureRows()
        {
            if (_rowsBuilt)
            {
                return;
            }
            _rowsBuilt = true;

            Rows.Add(new MenuRow { Header = "Spawn Items (Host -> Everyone)" });
            Rows.Add(new MenuRow
            {
                GetLabel = () => $"Spawn Hunter Gun   [x{_quantity}]",
                OnActivate = () => Say(WeaponSpawner.SpawnInFrontOfHost(WeaponKind.HunterGun, _quantity)),
                OnAdjust = delta => _quantity = Math.Clamp(_quantity + delta, 1, 10)
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => $"Spawn Flamethrower   [x{_quantity}]",
                OnActivate = () => Say(WeaponSpawner.SpawnInFrontOfHost(WeaponKind.Flamethrower, _quantity)),
                OnAdjust = delta => _quantity = Math.Clamp(_quantity + delta, 1, 10)
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => "Spawn Kit for Everyone Here (1 Gun + 1 Flamethrower / player)",
                OnActivate = () => Say(WeaponSpawner.SpawnKitInFrontOfHost())
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => "Drop Kit at Each Player (1 Gun + 1 Flamethrower each)",
                OnActivate = () => Say(WeaponSpawner.DropKitAtEachPlayer())
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => "Random Dice   (Drop & Roll)",
                OnActivate = () => Say(DiceSpawner.RollRandom())
            });

            Rows.Add(new MenuRow { Header = "Ammo Settings (Host Authoritative)" });
            Rows.Add(new MenuRow
            {
                GetLabel = () => $"Ammo Mod Master Switch: {(Plugin.AmmoEnabled.Value ? "ON" : "OFF")}",
                OnActivate = () =>
                {
                    Plugin.AmmoEnabled.Value = !Plugin.AmmoEnabled.Value;
                    Say($"Ammo Mod: {(Plugin.AmmoEnabled.Value ? "ON" : "OFF")}");
                },
                OnAdjust = _ =>
                {
                    Plugin.AmmoEnabled.Value = !Plugin.AmmoEnabled.Value;
                    Say($"Ammo Mod: {(Plugin.AmmoEnabled.Value ? "ON" : "OFF")}");
                }
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => $"Hunter Gun Infinite Ammo: {(Plugin.Gun.Infinite.Value ? "ON" : "OFF")}",
                OnActivate = () => ToggleInfinite("Hunter Gun", Plugin.Gun),
                OnAdjust = _ => ToggleInfinite("Hunter Gun", Plugin.Gun)
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => $"Hunter Gun Ammo Multiplier: {Plugin.Gun.Multiplier.Value:0.##}x",
                OnActivate = () => StepMultiplier("Hunter Gun", Plugin.Gun, 1),
                OnAdjust = delta => StepMultiplier("Hunter Gun", Plugin.Gun, delta)
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => $"Flamethrower Infinite Fuel: {(Plugin.Flamethrower.Infinite.Value ? "ON" : "OFF")}",
                OnActivate = () => ToggleInfinite("Flamethrower", Plugin.Flamethrower),
                OnAdjust = _ => ToggleInfinite("Flamethrower", Plugin.Flamethrower)
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => $"Flamethrower Fuel Multiplier: {Plugin.Flamethrower.Multiplier.Value:0.##}x",
                OnActivate = () => StepMultiplier("Flamethrower", Plugin.Flamethrower, 1),
                OnAdjust = delta => StepMultiplier("Flamethrower", Plugin.Flamethrower, delta)
            });
            Rows.Add(new MenuRow
            {
                GetLabel = () => "Apply & Refill All Active Guns / Flamethrowers Now",
                OnActivate = () =>
                {
                    int count = AmmoPatches.RefillAndRescaleActiveWeapons();
                    if (count < 0)
                    {
                        Say("Only the host can refill active weapons.");
                    }
                    else if (count == 0)
                    {
                        Say("No active Hunter Guns or Flamethrowers found in the scene.");
                    }
                    else
                    {
                        Say($"Applied ammo settings and refilled {count} active weapon(s).");
                    }
                }
            });

            _selected = 1;
        }

        private static void ToggleInfinite(string name, Plugin.WeaponConfig cfg)
        {
            cfg.Infinite.Value = !cfg.Infinite.Value;
            Say($"{name} Infinite: {(cfg.Infinite.Value ? "ON" : "OFF")}");
        }

        private static void StepMultiplier(string name, Plugin.WeaponConfig cfg, int direction)
        {
            float next = AmmoMath.StepPreset(cfg.Multiplier.Value, direction);
            cfg.Multiplier.Value = next;
            Say($"{name} Multiplier: {next:0.##}x (applies to new weapons, or run Apply Now)");
        }

        private static void Say(string text)
        {
            _status = text;
            _statusUntil = Time.unscaledTime + 4.5f;
            Plugin.Logger.LogInfo(text);
        }

        private static bool Pressed(KeyControl key)
        {
            return key?.wasPressedThisFrame ?? false;
        }

        private static bool Repeating(KeyControl key)
        {
            if (key == null)
            {
                return false;
            }
            if (key.wasPressedThisFrame)
            {
                _nextRepeat = Time.unscaledTime + 0.35f;
                return true;
            }
            if (key.isPressed && Time.unscaledTime >= _nextRepeat)
            {
                _nextRepeat = Time.unscaledTime + 0.08f;
                return true;
            }
            return false;
        }

        public static void Tick()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (!_toggleKeyParsed)
            {
                _toggleKeyParsed = true;
                if (!Enum.TryParse<Key>(Plugin.ToggleKey.Value, ignoreCase: true, out _toggleKey) || _toggleKey == Key.None)
                {
                    _toggleKey = Key.F6;
                    Plugin.Logger.LogWarning($"Unknown ToggleKey '{Plugin.ToggleKey.Value}', falling back to F6.");
                }
            }

            if (Pressed(kb[_toggleKey]))
            {
                _open = !_open;
                if (_open)
                {
                    EnsureRows();
                    WeaponSpawner.ClearCache();
                }
                else
                {
                    ReleaseGameInput();
                }
            }

            if (!_open)
            {
                return;
            }

            if (Pressed(kb.escapeKey))
            {
                _open = false;
                ReleaseGameInput();
                return;
            }

            BlockGameInput();
            EnsureRows();

            if (Repeating(kb.downArrowKey))
            {
                StepSelection(1);
            }
            if (Repeating(kb.upArrowKey))
            {
                StepSelection(-1);
            }

            MenuRow current = (_selected >= 0 && _selected < Rows.Count) ? Rows[_selected] : null;
            if (current == null || current.Header != null)
            {
                return;
            }

            if (Pressed(kb.leftArrowKey) && current.OnAdjust != null)
            {
                current.OnAdjust(-1);
            }
            if (Pressed(kb.rightArrowKey) && current.OnAdjust != null)
            {
                current.OnAdjust(1);
            }
            if (Pressed(kb.enterKey) || Pressed(kb.numpadEnterKey) || Pressed(kb.spaceKey))
            {
                try
                {
                    current.OnActivate?.Invoke();
                }
                catch (Exception e)
                {
                    Say($"Action failed (see BepInEx/LogOutput.log): {e.Message}");
                    Plugin.Logger.LogError(e);
                }
            }
        }

        private static void StepSelection(int direction)
        {
            int count = Rows.Count;
            if (count == 0)
            {
                return;
            }
            int idx = _selected;
            for (int i = 0; i < count; i++)
            {
                idx = (idx + direction + count) % count;
                if (Rows[idx].Header == null)
                {
                    _selected = idx;
                    return;
                }
            }
        }

        private static void BlockGameInput()
        {
            try
            {
                InputsManager instance = InputsManager._instance;
                if (instance != null)
                {
                    InputActionMap map = instance.currentActionMap;
                    if (map != null && map.enabled)
                    {
                        map.Disable();
                        _blockedGameInput = true;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Could not pause game input: {e.Message}");
            }
        }

        internal static void ReleaseGameInput()
        {
            if (!_blockedGameInput)
            {
                return;
            }
            _blockedGameInput = false;
            try
            {
                InputsManager instance = InputsManager._instance;
                if (instance != null)
                {
                    InputActionMap map = instance.currentActionMap;
                    if (map != null && !map.enabled)
                    {
                        map.Enable();
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Could not resume game input: {e.Message}");
            }
        }

        public static void Draw()
        {
            if (_guiFailed)
            {
                return;
            }

            bool showStatus = Time.unscaledTime < _statusUntil;
            if (!_open && !showStatus)
            {
                return;
            }

            try
            {
                float scale = Mathf.Clamp((float)Screen.height / 800f, 1f, 3f);
                Matrix4x4 prevMatrix = GUI.matrix;
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

                float width = 470f;
                float y = 16f;

                if (!_open)
                {
                    GUI.Box(new Rect(16f, y, width, 32f), "");
                    GUI.Label(new Rect(26f, y + 6f, width - 20f, 20f), _status);
                    GUI.matrix = prevMatrix;
                    return;
                }

                EnsureRows();
                int lineCount = Rows.Count + 4 + (showStatus ? 1 : 0);
                float height = 21f * lineCount + 26f;

                GUI.Box(new Rect(16f, y, width, height), "");
                GUI.Box(new Rect(16f, y, width, height), "");
                y += 10f;

                Color prevColor = GUI.color;
                string roleTag = NetworkServer.active ? "[HOST READY]" : "[NOT HOSTING]";
                GUI.color = NetworkServer.active ? Color.green : new Color(1f, 0.7f, 0.3f);
                GUI.Label(new Rect(26f, y, width - 20f, 20f), $"Invokyr Host Armory v{Plugin.PluginVersion}   {roleTag}");
                GUI.color = prevColor;
                y += 22f;

                GUI.Label(new Rect(26f, y, width - 20f, 20f), $"Up/Down: Pick   Left/Right: Amount/Value   Enter: Run/Toggle   {_toggleKey}/Esc: Close");
                y += 24f;

                for (int i = 0; i < Rows.Count; i++)
                {
                    MenuRow row = Rows[i];
                    if (row.Header != null)
                    {
                        y += 4f;
                        GUI.color = Color.cyan;
                        GUI.Label(new Rect(26f, y, width - 20f, 20f), $"--- {row.Header} ---");
                    }
                    else
                    {
                        bool isSelected = i == _selected;
                        GUI.color = isSelected ? Color.yellow : prevColor;
                        string prefix = isSelected ? "> " : "   ";
                        GUI.Label(new Rect(26f, y, width - 20f, 20f), prefix + row.GetLabel());
                    }
                    y += 21f;
                }

                GUI.color = prevColor;
                if (showStatus)
                {
                    y += 8f;
                    GUI.color = new Color(0.75f, 1f, 0.85f);
                    GUI.Label(new Rect(26f, y, width - 20f, 20f), _status);
                    GUI.color = prevColor;
                }

                GUI.matrix = prevMatrix;
            }
            catch (Exception e)
            {
                _guiFailed = true;
                Plugin.Logger.LogError($"On-screen menu failed to draw: {e}");
            }
        }
    }
}
