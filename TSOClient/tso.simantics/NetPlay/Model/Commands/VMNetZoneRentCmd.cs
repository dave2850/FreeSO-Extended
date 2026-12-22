using FSO.SimAntics.Model.TSOPlatform;
using System.IO;

namespace FSO.SimAntics.NetPlay.Model.Commands
{
    /// <summary>
    /// Sent by a roommate to agree to pay rent for a zone they are assigned to, or to leave the zone.
    /// </summary>
    public class VMNetZoneRentCmd : VMNetCommandBodyAbstract
    {
        public uint ZoneUID;
        public bool Accept;

        //the terms shown to the roommate when they accepted. if these are out of date, nothing happens.
        public int Rent;
        public byte RentPeriod;

        /// <summary>
        /// Only runs for leaving the zone. When accepting, the server sends VMNetZoneRentStateCmd after payment.
        /// </summary>
        public override bool Execute(VM vm, VMAvatar caller)
        {
            var zone = vm.TSOState?.Zones.GetByUID(ZoneUID);
            if (Accept || zone == null || zone.Tenants.RemoveAll(x => x.AvatarID == ActorUID) == 0) return false;
            vm.TSOState.Zones.SignalChange();
            return true;
        }

        public override bool Verify(VM vm, VMAvatar caller)
        {
            var state = vm.TSOState;
            if (state == null || caller == null || state.CommunityLot) return false;
            var zone = state.Zones.GetByUID(ZoneUID);
            var tenant = zone?.GetTenant(caller.PersistID);
            if (tenant == null) return false;
            if (!Accept) return true;

            if (zone.Rent == 0 || Rent != zone.Rent || RentPeriod != zone.RentPeriod || tenant.AgreedTo(zone)) return false;
            state.ZoneRent.Charge(vm, zone, tenant);
            return false;
        }

        #region VMSerializable Members

        public override void SerializeInto(BinaryWriter writer)
        {
            base.SerializeInto(writer);
            writer.Write(ZoneUID);
            writer.Write(Accept);
            writer.Write(Rent);
            writer.Write(RentPeriod);
        }

        public override void Deserialize(BinaryReader reader)
        {
            base.Deserialize(reader);
            ZoneUID = reader.ReadUInt32();
            Accept = reader.ReadBoolean();
            Rent = reader.ReadInt32();
            RentPeriod = reader.ReadByte();
        }

        #endregion
    }
}
