using FSO.SimAntics.Model.TSOPlatform;
using System.IO;

namespace FSO.SimAntics.NetPlay.Model.Commands
{
    /// <summary>
    /// Sent by the server when a tenant pays their rent, fails to, or their agreement ends.
    /// </summary>
    public class VMNetZoneRentStateCmd : VMNetCommandBodyAbstract
    {
        public override bool AcceptFromClient { get { return false; } }

        public uint ZoneUID;
        public uint AvatarID;
        public VMTSOZoneRentStatus Status;

        //only when paid
        public int Rent;
        public byte RentPeriod;
        public uint PaidUntil;
        /// <summary>False if the tenant had already paid for this time, for example if they left and came back.</summary>
        public bool Charged;

        public override bool Execute(VM vm)
        {
            var zone = vm.TSOState?.Zones.GetByUID(ZoneUID);
            var tenant = zone?.GetTenant(AvatarID);
            if (tenant == null) return false; //no longer a tenant. if they return, the database remembers what they paid.

            tenant.Status = Status;
            if (Status == VMTSOZoneRentStatus.Paid)
            {
                tenant.AgreedRent = Rent;
                tenant.AgreedPeriod = RentPeriod;
                tenant.PaidUntil = PaidUntil;

                var avatar = vm.GetAvatarByPersist(AvatarID);
                if (Charged && avatar != null)
                {
                    vm.SignalChatEvent(new VMChatEvent(avatar, VMChatEventType.Arch,
                        avatar.Name,
                        vm.GetUserIP(AvatarID),
                        "paid $" + Rent + " rent for the zone \"" + zone.Name + "\"."
                    ));
                }
            }
            vm.TSOState.Zones.SignalChange();
            return true;
        }

        public override bool Verify(VM vm, VMAvatar caller)
        {
            return !FromNet;
        }

        #region VMSerializable Members

        public override void SerializeInto(BinaryWriter writer)
        {
            base.SerializeInto(writer);
            writer.Write(ZoneUID);
            writer.Write(AvatarID);
            writer.Write((byte)Status);
            writer.Write(Rent);
            writer.Write(RentPeriod);
            writer.Write(PaidUntil);
            writer.Write(Charged);
        }

        public override void Deserialize(BinaryReader reader)
        {
            base.Deserialize(reader);
            ZoneUID = reader.ReadUInt32();
            AvatarID = reader.ReadUInt32();
            Status = (VMTSOZoneRentStatus)reader.ReadByte();
            Rent = reader.ReadInt32();
            RentPeriod = reader.ReadByte();
            PaidUntil = reader.ReadUInt32();
            Charged = reader.ReadBoolean();
        }

        #endregion
    }
}
