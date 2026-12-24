using System;
using System.Linq;
using TH20;

namespace TphCoop.Plugin.Development;

/// <summary>Makes situations with content that co-op has to refuse.</summary>
internal static class DevContent
{
    public static void GiveDlcOutfit(App app)
    {
        var options = app.Metagame.MetagameConfig.StaffCustomisationOptions;
        foreach (var staff in app.Level.CharacterManager.StaffMembers)
        {
            var outfit = options.GetOptions(staff.Definition._type)?
                .FirstOrDefault(option => option.DlcPackRequired != null && DLCUtils.IsDLCOwned(option.DlcPackRequired.Instance));
            if (outfit != null)
            {
                staff.Visual.SetCustomisationOption(outfit, staff, bForce: true);
                return;
            }
        }

        throw new InvalidOperationException("No staff member can wear an outfit of an available DLC.");
    }
}
