using Dapper;
using System.Linq;

namespace FSO.Server.Database.DA.ZoneRent
{
    public class SqlZoneRent : AbstractSqlDA, IZoneRent
    {
        public SqlZoneRent(ISqlContext context) : base(context)
        {
        }

        public uint GetPaidUntil(int lot_id, uint zone_uid, uint avatar_id)
        {
            return Context.Connection.Query<uint>("SELECT paid_until FROM fso_zone_rent " +
                "WHERE lot_id = @lot_id AND zone_uid = @zone_uid AND avatar_id = @avatar_id",
                new { lot_id, zone_uid, avatar_id }).FirstOrDefault();
        }

        public bool UpdatePaidUntil(int lot_id, uint zone_uid, uint avatar_id, uint expected, uint paid_until)
        {
            return Context.Connection.Execute("UPDATE fso_zone_rent SET paid_until = @paid_until " +
                "WHERE lot_id = @lot_id AND zone_uid = @zone_uid AND avatar_id = @avatar_id AND paid_until = @expected",
                new { lot_id, zone_uid, avatar_id, expected, paid_until }) > 0;
        }

        public void EnsureExists(int lot_id, uint zone_uid, uint avatar_id)
        {
            Context.Connection.Execute("INSERT IGNORE INTO fso_zone_rent (lot_id, zone_uid, avatar_id) VALUES (@lot_id, @zone_uid, @avatar_id)",
                new { lot_id, zone_uid, avatar_id });
        }

        public void Purge(uint before)
        {
            Context.Connection.Execute("DELETE FROM fso_zone_rent WHERE paid_until < @before", new { before });
        }
    }
}
