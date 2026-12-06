using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace TempRefFix
{
    public class Mod : UserMod2
    {
        public override void OnLoad( Harmony harmony )
        {
            base.OnLoad( harmony );
            PUtil.InitLibrary( false );
        }
    }
}
