using MelonLoader;

namespace PetModATT.Server
{
    public sealed class ServerMod : MelonMod
    {
        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("Pet Mod ATT Server initialized.");
        }
    }
}
