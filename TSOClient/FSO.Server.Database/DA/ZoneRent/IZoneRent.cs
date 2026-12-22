namespace FSO.Server.Database.DA.ZoneRent
{
    public interface IZoneRent
    {
        /// <summary>
        /// Gets when a tenant's paid time ends. 0 if they have never paid.
        /// </summary>
        uint GetPaidUntil(int lot_id, uint zone_uid, uint avatar_id);

        /// <summary>
        /// Changes when a tenant's paid time ends, but only if it hasn't changed since we last checked. An entry must exist - see EnsureExists.
        /// </summary>
        bool UpdatePaidUntil(int lot_id, uint zone_uid, uint avatar_id, uint expected, uint paid_until);

        void EnsureExists(int lot_id, uint zone_uid, uint avatar_id);

        /// <summary>
        /// Deletes entries that ended before the given time.
        /// </summary>
        void Purge(uint before);
    }
}
