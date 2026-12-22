using FSO.Client.UI.Controls;
using FSO.SimAntics.Model.TSOPlatform;
using FSO.SimAntics.NetPlay.Model.Commands;
using System;
using System.Collections.Generic;

namespace FSO.Client.UI.Panels.Zones
{
    /// <summary>
    /// Tells roommates when they are offered a zone to rent, when their rent goes up, and when they couldn't pay it.
    /// </summary>
    public class UIZoneRentPrompt
    {
        private UILotControl LotControl;
        private VMTSOZones LastZones;
        private int LastRevision;
        private HashSet<Tuple<uint, int, byte>> Shown = new HashSet<Tuple<uint, int, byte>>(); //zone, rent, period
        private HashSet<uint> ShownOverdue = new HashSet<uint>();
        private UIAlert Active;

        public UIZoneRentPrompt(UILotControl lotControl)
        {
            LotControl = lotControl;
        }

        public void Update()
        {
            var state = LotControl.vm.TSOState;
            if (state == null || state.CommunityLot || Active != null) return;
            if (state.Zones == LastZones && state.Zones.Revision == LastRevision) return;

            var me = LotControl.vm.MyUID;
            foreach (var zone in state.Zones.Zones)
            {
                var tenant = zone.GetTenant(me);
                if (tenant == null || zone.Rent == 0) continue;
                if (tenant.Status != VMTSOZoneRentStatus.Overdue) ShownOverdue.Remove(zone.UID);

                if (!tenant.AgreedTo(zone))
                {
                    if (!Shown.Add(new Tuple<uint, int, byte>(zone.UID, zone.Rent, zone.RentPeriod))) continue;
                    Active = AskToRent(LotControl, zone, () => Active = null);
                    return; //check for more when this is closed.
                }
                else if (tenant.Status == VMTSOZoneRentStatus.Overdue && ShownOverdue.Add(zone.UID))
                {
                    UIAlert.Alert(GameFacade.Strings.GetString("f129", "60"),
                        GameFacade.Strings.GetString("f129", "61", new string[] { FormatRent(zone), zone.Name }), false);
                }
            }
            LastZones = state.Zones;
            LastRevision = state.Zones.Revision;
        }

        /// <summary>
        /// Shows the rent for a zone, and starts renting it if the player agrees.
        /// </summary>
        public static UIAlert AskToRent(UILotControl lotControl, VMTSOZone zone, Action onClose)
        {
            //these are what the player agrees to, even if the zone changes while the dialog is open.
            var cmd = new VMNetZoneRentCmd()
            {
                ZoneUID = zone.UID,
                Accept = true,
                Rent = zone.Rent,
                RentPeriod = zone.RentPeriod
            };

            var changed = zone.GetTenant(lotControl.vm.MyUID)?.Status == VMTSOZoneRentStatus.Paid;
            var message = GameFacade.Strings.GetString("f129", changed ? "54" : "51", new string[] { zone.Name, FormatRent(zone) });
            return UIAlert.YesNo(GameFacade.Strings.GetString("f129", changed ? "53" : "50"), message, false, (yes) =>
            {
                onClose?.Invoke();
                if (!yes) return;
                //when the rent changes, nothing is paid until the time that was already paid for ends.
                if (!changed && lotControl.Budget < cmd.Rent)
                {
                    UIAlert.Alert(GameFacade.Strings.GetString("f129", "50"), GameFacade.Strings.GetString("f129", "52"), false);
                    return;
                }
                lotControl.vm.SendCommand(cmd);
            });
        }

        public static string FormatRent(VMTSOZone zone)
        {
            return GameFacade.Strings.GetString("f129", (zone.RentPeriod == VMTSOZone.DAILY) ? "40" : "41",
                new string[] { "$" + zone.Rent.ToString("##,#0") });
        }
    }
}
