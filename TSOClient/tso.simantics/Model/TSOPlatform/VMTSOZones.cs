using FSO.LotView.Model;
using FSO.SimAntics.Entities;
using FSO.SimAntics.NetPlay.Model;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FSO.SimAntics.Model.TSOPlatform
{
    /// <summary>
    /// What a sim can do on the tiles of a zone. Zones only restrict: these never allow anything that the
    /// sim's role on the property (visitor, roommate, build roommate) does not already allow.
    /// </summary>
    [Flags]
    public enum VMTSOZonePermissions : byte
    {
        None = 0,
        /// <summary>Send your sim to these tiles with "go here". Does not stop sims from walking through.</summary>
        Walk = 1,
        /// <summary>Interact with objects.</summary>
        Use = 2,
        /// <summary>Buy, place, move, upgrade and send back objects.</summary>
        Place = 4,
        /// <summary>Change walls, floors and terrain.</summary>
        Build = 8,

        All = Walk | Use | Place | Build
    }

    public enum VMTSOZoneRentStatus : byte
    {
        /// <summary>The roommate has not agreed to pay the rent, or their agreement ended.</summary>
        Offered = 0,
        Paid = 1,
        /// <summary>The roommate agreed to pay, but could not afford the latest payment.</summary>
        Overdue = 2
    }

    /// <summary>
    /// A roommate assigned to a zone.
    /// </summary>
    public class VMTSOZoneTenant : VMSerializable
    {
        public uint AvatarID;
        public VMTSOZoneRentStatus Status;
        public int AgreedRent;
        public byte AgreedPeriod;
        /// <summary>Unix time. Only the server can act on this, as clients do not share a clock.</summary>
        public uint PaidUntil;

        /// <summary>
        /// True if the tenant's agreement allows us to charge them the zone's current rent.
        /// </summary>
        public bool AgreedTo(VMTSOZone zone)
        {
            return Status != VMTSOZoneRentStatus.Offered && AgreedPeriod == zone.RentPeriod && AgreedRent >= zone.Rent;
        }

        /// <summary>
        /// True if the tenant can use the permissions reserved for the zone's roommates.
        /// If the rent changed, a tenant who already paid keeps them until their paid time ends.
        /// </summary>
        public bool IsActive(VMTSOZone zone)
        {
            return zone.Rent == 0 || Status == VMTSOZoneRentStatus.Paid;
        }

        public void SerializeInto(BinaryWriter writer)
        {
            writer.Write(AvatarID);
            writer.Write((byte)Status);
            writer.Write(AgreedRent);
            writer.Write(AgreedPeriod);
            writer.Write(PaidUntil);
        }

        public void Deserialize(BinaryReader reader)
        {
            AvatarID = reader.ReadUInt32();
            Status = (VMTSOZoneRentStatus)reader.ReadByte();
            AgreedRent = reader.ReadInt32();
            AgreedPeriod = reader.ReadByte();
            PaidUntil = reader.ReadUInt32();
        }
    }

    /// <summary>
    /// A group of tiles that the property owner has set aside, on every floor.
    /// </summary>
    public class VMTSOZone : VMSerializable
    {
        public const int MAX_NAME_LENGTH = 24;
        public const int MAX_RENT = 999999;
        public const byte DAILY = 1;
        public const byte WEEKLY = 7;

        /// <summary>Identifies the zone in the tile map. Reused when a zone is deleted.</summary>
        public byte ID;
        /// <summary>Identifies the zone everywhere else, including the database. Never reused.</summary>
        public uint UID;
        public string Name = "";
        public int Rent;
        /// <summary>How long each payment lasts, in days.</summary>
        public byte RentPeriod = WEEKLY;
        public VMTSOZonePermissions TenantPermissions = VMTSOZonePermissions.All;
        public VMTSOZonePermissions OtherPermissions = VMTSOZonePermissions.Walk | VMTSOZonePermissions.Use;
        public List<VMTSOZoneTenant> Tenants = new List<VMTSOZoneTenant>();

        public VMTSOZoneTenant GetTenant(uint avatarID)
        {
            return Tenants.FirstOrDefault(x => x.AvatarID == avatarID);
        }

        public static bool ValidName(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && name.Length <= MAX_NAME_LENGTH && !name.Any(x => char.IsControl(x));
        }

        public static bool ValidRent(int rent, byte period)
        {
            return rent >= 0 && rent <= MAX_RENT && (period == DAILY || period == WEEKLY);
        }

        public void SerializeInto(BinaryWriter writer)
        {
            writer.Write(ID);
            writer.Write(UID);
            writer.Write(Name);
            writer.Write(Rent);
            writer.Write(RentPeriod);
            writer.Write((byte)TenantPermissions);
            writer.Write((byte)OtherPermissions);
            writer.Write((byte)Tenants.Count);
            foreach (var tenant in Tenants) tenant.SerializeInto(writer);
        }

        public void Deserialize(BinaryReader reader)
        {
            ID = reader.ReadByte();
            UID = reader.ReadUInt32();
            Name = reader.ReadString();
            Rent = reader.ReadInt32();
            RentPeriod = reader.ReadByte();
            TenantPermissions = (VMTSOZonePermissions)reader.ReadByte();
            OtherPermissions = (VMTSOZonePermissions)reader.ReadByte();
            Tenants.Clear();
            var count = reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                var tenant = new VMTSOZoneTenant();
                tenant.Deserialize(reader);
                Tenants.Add(tenant);
            }
        }
    }

    /// <summary>
    /// The zones on a property, and which tiles belong to them. Each tile can be in one zone.
    /// </summary>
    public class VMTSOZones : VMSerializable
    {
        public const int MAX_ZONES = 24;
        public const int MAX_TENANTS = 32;

        public List<VMTSOZone> Zones = new List<VMTSOZone>();

        private int Width;
        private byte[] Tiles; //zone ID for each tile, 0 for none. null when there are no zones.

        /// <summary>Not saved. Changes whenever the zones do, so that UI can tell when to update.</summary>
        public int Revision { get; private set; }

        public void SignalChange()
        {
            Revision++;
        }

        public VMTSOZone GetByUID(uint uid)
        {
            return Zones.FirstOrDefault(x => x.UID == uid);
        }

        public byte GetTileID(int x, int y)
        {
            if (Tiles == null || x < 0 || y < 0 || x >= Width) return 0;
            var offset = x + y * Width;
            return (offset < Tiles.Length) ? Tiles[offset] : (byte)0;
        }

        public VMTSOZone GetAt(int x, int y)
        {
            var id = GetTileID(x, y);
            return (id == 0) ? null : Zones.FirstOrDefault(zone => zone.ID == id);
        }

        public int CountTiles(byte id)
        {
            return Tiles?.Count(x => x == id) ?? 0;
        }

        public VMTSOZone Create(uint uid, string name)
        {
            if (Zones.Count >= MAX_ZONES || uid == 0 || GetByUID(uid) != null) return null;
            byte id = 1;
            while (Zones.Any(x => x.ID == id)) id++;
            var zone = new VMTSOZone() { ID = id, UID = uid, Name = name };
            Zones.Add(zone);
            SignalChange();
            return zone;
        }

        public void Delete(VMTSOZone zone)
        {
            Zones.Remove(zone);
            if (Zones.Count == 0) Tiles = null;
            else ReplaceID(zone.ID, 0);
            SignalChange();
        }

        private void ReplaceID(byte from, byte to)
        {
            if (Tiles == null) return;
            for (int i = 0; i < Tiles.Length; i++)
            {
                if (Tiles[i] == from) Tiles[i] = to;
            }
        }

        /// <summary>
        /// Adds tiles to a zone, taking them from any other zone, or removes tiles from this zone only.
        /// </summary>
        public void Paint(VMTSOZone zone, Rectangle area, bool erase, int lotWidth, int lotHeight)
        {
            if (Tiles == null || Width != lotWidth || Tiles.Length != lotWidth * lotHeight)
            {
                Width = lotWidth;
                Tiles = new byte[lotWidth * lotHeight];
            }
            area = Rectangle.Intersect(area, new Rectangle(0, 0, lotWidth, lotHeight));
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    var offset = x + y * Width;
                    if (!erase) Tiles[offset] = zone.ID;
                    else if (Tiles[offset] == zone.ID) Tiles[offset] = 0;
                }
            }
            SignalChange();
        }

        /// <summary>
        /// Removes tenants who are not roommates any more, or who became the owner.
        /// </summary>
        public void PruneTenants(HashSet<uint> roommates, uint ownerID)
        {
            foreach (var zone in Zones)
            {
                if (zone.Tenants.RemoveAll(x => x.AvatarID == ownerID || !roommates.Contains(x.AvatarID)) > 0) SignalChange();
            }
        }

        /// <summary>
        /// Rotates the tile map in the same way that VMLotRotate rotates floors.
        /// </summary>
        public void Rotate(Point xDir, Point yDir, Point offset)
        {
            if (Tiles == null) return;
            var result = new byte[Tiles.Length];
            for (int i = 0; i < Tiles.Length; i++)
            {
                if (Tiles[i] == 0) continue;
                int x = i % Width, y = i / Width;
                var newX = x * xDir.X + y * yDir.X + offset.X;
                var newY = x * xDir.Y + y * yDir.Y + offset.Y;
                if (newX < 0 || newY < 0 || newX >= Width || newX + newY * Width >= result.Length) continue;
                result[newX + newY * Width] = Tiles[i];
            }
            Tiles = result;
            SignalChange();
        }

        public void SerializeInto(BinaryWriter writer)
        {
            writer.Write((byte)Zones.Count);
            foreach (var zone in Zones) zone.SerializeInto(writer);
            writer.Write((short)((Tiles == null) ? 0 : Width));
            writer.Write((short)((Tiles == null) ? 0 : Tiles.Length / Width));
            if (Tiles != null) writer.Write(Tiles);
        }

        public void Deserialize(BinaryReader reader)
        {
            Zones.Clear();
            var count = reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                var zone = new VMTSOZone();
                zone.Deserialize(reader);
                Zones.Add(zone);
            }
            Width = reader.ReadInt16();
            var height = reader.ReadInt16();
            Tiles = (Width == 0) ? null : reader.ReadBytes(Width * height);
            SignalChange();
        }

        //==== PERMISSIONS ====
        //these are used while executing commands, so must give the same result on every machine.

        /// <summary>
        /// Can this sim do something on a tile, as far as zones are concerned?
        /// </summary>
        /// <param name="avatarID">Persist ID of the sim. 0 is used for actions by the game itself, which are always allowed.</param>
        public static bool Allows(VM vm, uint avatarID, int x, int y, VMTSOZonePermissions permission)
        {
            var state = vm.TSOState;
            if (state == null || avatarID == 0 || state.CommunityLot) return true;
            var zone = state.Zones.GetAt(x, y);
            if (zone == null || avatarID == state.OwnerID) return true;
            //covers admins
            if (vm.GetAvatarByPersist(avatarID)?.AvatarState?.Permissions >= VMTSOAvatarPermissions.Owner) return true;

            var tenant = state.Roommates.Contains(avatarID) ? zone.GetTenant(avatarID) : null;
            var permissions = (tenant != null && tenant.IsActive(zone)) ? zone.TenantPermissions : zone.OtherPermissions;
            return (permissions & permission) == permission;
        }

        public static bool Allows(VM vm, uint avatarID, LotTilePos pos, VMTSOZonePermissions permission)
        {
            return pos == LotTilePos.OUT_OF_WORLD || Allows(vm, avatarID, pos.TileX, pos.TileY, permission);
        }

        /// <summary>
        /// Checks every tile that an object is on.
        /// </summary>
        public static bool Allows(VM vm, uint avatarID, VMEntity obj, VMTSOZonePermissions permission)
        {
            if (vm.TSOState == null || vm.TSOState.Zones.Zones.Count == 0) return true;
            return obj.MultitileGroup.Objects.All(x => x.Container is VMAvatar || Allows(vm, avatarID, x.Position, permission));
        }

        /// <summary>
        /// Can this sim move, sell or send back an object? Anyone can take back an object that they own.
        /// </summary>
        public static bool AllowsRemoval(VM vm, uint avatarID, VMEntity obj)
        {
            if ((obj.PlatformState as VMTSOObjectState)?.OwnerID == avatarID && obj.PersistID != 0) return true;
            return Allows(vm, avatarID, obj, VMTSOZonePermissions.Place);
        }

        /// <summary>
        /// Checks every tile that an object would be on, if it were moved to the given position.
        /// </summary>
        public static bool AllowsPlacement(VM vm, uint avatarID, VMMultitileGroup group, LotTilePos pos, Direction dir)
        {
            if (vm.TSOState == null || vm.TSOState.Zones.Zones.Count == 0 || pos == LotTilePos.OUT_OF_WORLD) return true;
            return group.GetTargetPositions(pos, dir).All(x => Allows(vm, avatarID, x, VMTSOZonePermissions.Place));
        }
    }
}
