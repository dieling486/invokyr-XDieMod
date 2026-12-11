using System;
using UnityEngine;

namespace InvokyrHostArmory
{
    public sealed class ArmoryBehaviour : MonoBehaviour
    {
        public ArmoryBehaviour(IntPtr ptr) : base(ptr)
        {
        }

        private void Update()
        {
            try
            {
                ArmoryMenu.Tick();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError(e);
            }
        }

        private void OnGUI()
        {
            ArmoryMenu.Draw();
        }

        private void OnDisable()
        {
            try
            {
                ArmoryMenu.ReleaseGameInput();
            }
            catch
            {
            }
        }
    }
}
