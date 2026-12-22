using FSO.SimAntics.Model.TSOPlatform;
using Microsoft.Xna.Framework;
using System;
using System.IO;

namespace FSO.SimAntics.NetPlay.Model.Commands
{
    /// <summary>
    /// Sent by the property owner to change zones.
    /// </summary>
    public class VMNetZoneEditCmd : VMNetCommandBodyAbstract
    {
        public VMZoneEditMode Mode;
        public uint ZoneUID; //set by the server when creating a zone

        //create, update
        public string Name = "";

        //update
        public int Rent;
        public byte RentPeriod = VMTSOZone.WEEKLY;
        public VMTSOZonePermissions TenantPermissions;
        public VMTSOZonePermissions OtherPermissions;

        //assign, unassign
        public uint AvatarID;

        //paint, erase
        public short X;
        public short Y;
        public short Width;
        public short Height;

        public override bool Execute(VM vm, VMAvatar caller)
        {
            var state = vm.TSOState;
            if (state == null) return false;
            if (Mode == VMZoneEditMode.Create) return state.Zones.Create(ZoneUID, Name) != null;

            var zone = state.Zones.GetByUID(ZoneUID);
            if (zone == null) return false; //deleted before we got here

            switch (Mode)
            {
                case VMZoneEditMode.Update:
                    zone.Name = Name;
                    zone.Rent = Rent;
                    zone.RentPeriod = RentPeriod;
                    zone.TenantPermissions = TenantPermissions;
                    zone.OtherPermissions = OtherPermissions;
                    break;
                case VMZoneEditMode.Delete:
                    state.Zones.Delete(zone);
                    break;
                case VMZoneEditMode.Assign:
                    if (!CanAssign(state, zone, AvatarID)) return false;
                    zone.Tenants.Add(new VMTSOZoneTenant() { AvatarID = AvatarID });
                    break;
                case VMZoneEditMode.Unassign:
                    zone.Tenants.RemoveAll(x => x.AvatarID == AvatarID);
                    break;
                case VMZoneEditMode.Paint:
                case VMZoneEditMode.Erase:
                    var arch = vm.Context.Architecture;
                    var area = Rectangle.Intersect(new Rectangle(X, Y, Width, Height), arch.BuildableArea);
                    state.Zones.Paint(zone, area, Mode == VMZoneEditMode.Erase, arch.Width, arch.Height);
                    break;
                default:
                    return false;
            }
            state.Zones.SignalChange();
            return true;
        }

        private static bool CanAssign(VMTSOLotState state, VMTSOZone zone, uint avatarID)
        {
            return state.Roommates.Contains(avatarID) && avatarID != state.OwnerID && zone.GetTenant(avatarID) == null
                && zone.Tenants.Count < VMTSOZones.MAX_TENANTS;
        }

        /// <summary>
        /// Can this sim manage the property's zones? Also used by the UI.
        /// </summary>
        public static bool CanEdit(VM vm, VMAvatar avatar)
        {
            var state = vm.TSOState;
            return state != null && avatar != null && avatar.AvatarState.Permissions >= VMTSOAvatarPermissions.Owner
                && !state.CommunityLot && state.OwnerID != 0;
        }

        public override bool Verify(VM vm, VMAvatar caller)
        {
            if (!CanEdit(vm, caller)) return false;
            var zones = vm.TSOState.Zones;

            if (Mode == VMZoneEditMode.Create)
            {
                if (!VMTSOZone.ValidName(Name) || zones.Zones.Count >= VMTSOZones.MAX_ZONES) return false;
                do
                {
                    ZoneUID = (uint)Guid.NewGuid().GetHashCode();
                } while (ZoneUID == 0 || zones.GetByUID(ZoneUID) != null);
                return true;
            }

            var zone = zones.GetByUID(ZoneUID);
            if (zone == null) return false;
            switch (Mode)
            {
                case VMZoneEditMode.Update:
                    return VMTSOZone.ValidName(Name) && VMTSOZone.ValidRent(Rent, RentPeriod)
                        && (TenantPermissions | OtherPermissions | VMTSOZonePermissions.All) == VMTSOZonePermissions.All;
                case VMZoneEditMode.Assign:
                    return CanAssign(vm.TSOState, zone, AvatarID);
                case VMZoneEditMode.Paint:
                case VMZoneEditMode.Erase:
                    return Width > 0 && Height > 0;
                default:
                    return Mode == VMZoneEditMode.Delete || Mode == VMZoneEditMode.Unassign;
            }
        }

        #region VMSerializable Members

        public override void SerializeInto(BinaryWriter writer)
        {
            base.SerializeInto(writer);
            writer.Write((byte)Mode);
            writer.Write(ZoneUID);
            switch (Mode)
            {
                case VMZoneEditMode.Create:
                    writer.Write(Name);
                    break;
                case VMZoneEditMode.Update:
                    writer.Write(Name);
                    writer.Write(Rent);
                    writer.Write(RentPeriod);
                    writer.Write((byte)TenantPermissions);
                    writer.Write((byte)OtherPermissions);
                    break;
                case VMZoneEditMode.Assign:
                case VMZoneEditMode.Unassign:
                    writer.Write(AvatarID);
                    break;
                case VMZoneEditMode.Paint:
                case VMZoneEditMode.Erase:
                    writer.Write(X);
                    writer.Write(Y);
                    writer.Write(Width);
                    writer.Write(Height);
                    break;
            }
        }

        public override void Deserialize(BinaryReader reader)
        {
            base.Deserialize(reader);
            Mode = (VMZoneEditMode)reader.ReadByte();
            ZoneUID = reader.ReadUInt32();
            switch (Mode)
            {
                case VMZoneEditMode.Create:
                    Name = reader.ReadString();
                    break;
                case VMZoneEditMode.Update:
                    Name = reader.ReadString();
                    Rent = reader.ReadInt32();
                    RentPeriod = reader.ReadByte();
                    TenantPermissions = (VMTSOZonePermissions)reader.ReadByte();
                    OtherPermissions = (VMTSOZonePermissions)reader.ReadByte();
                    break;
                case VMZoneEditMode.Assign:
                case VMZoneEditMode.Unassign:
                    AvatarID = reader.ReadUInt32();
                    break;
                case VMZoneEditMode.Paint:
                case VMZoneEditMode.Erase:
                    X = reader.ReadInt16();
                    Y = reader.ReadInt16();
                    Width = reader.ReadInt16();
                    Height = reader.ReadInt16();
                    break;
            }
        }

        #endregion
    }

    public enum VMZoneEditMode : byte
    {
        Create,
        Update,
        Delete,
        Assign,
        Unassign,
        Paint,
        Erase
    }
}
