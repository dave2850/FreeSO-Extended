using FSO.SimAntics.Model.TSOPlatform;
using FSO.SimAntics.NetPlay.Model.Commands;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FSO.SimAntics.Engine.TSOTransaction
{
    /// <summary>
    /// Charges tenants for the zones that they rent. Only used on the server, as only it has a clock and access to money.
    /// Rent is collected while the property is open. One payment is taken at a time, and time that the property
    /// was closed for after a payment ran out is never charged for.
    /// </summary>
    public class VMZoneRentCollector
    {
        public const int CHECK_PERIOD_TICKS = 30 * 5;
        public const uint RETRY_SECONDS = 60;

        public static Func<uint> GetTime = () => (uint)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;

        private int Ticker;
        private HashSet<Tuple<uint, uint>> InProgress = new HashSet<Tuple<uint, uint>>(); //zone, avatar
        private Dictionary<Tuple<uint, uint>, uint> RetryAt = new Dictionary<Tuple<uint, uint>, uint>();

        public void Tick(VM vm)
        {
            if (++Ticker < CHECK_PERIOD_TICKS) return;
            Ticker = 0;
            Collect(vm);
        }

        /// <summary>
        /// Charges every tenant whose paid time has ended.
        /// </summary>
        public void Collect(VM vm)
        {
            var state = vm.TSOState;
            if (state == null || state.CommunityLot || state.OwnerID == 0) return;
            var now = GetTime();
            foreach (var zone in state.Zones.Zones)
            {
                if (zone.Rent == 0) continue;
                foreach (var tenant in zone.Tenants)
                {
                    if (tenant.Status == VMTSOZoneRentStatus.Offered || tenant.PaidUntil > now) continue;
                    if (tenant.AgreedTo(zone))
                    {
                        uint retry;
                        lock (InProgress)
                        {
                            if (RetryAt.TryGetValue(Key(zone, tenant), out retry) && retry > now) continue;
                        }
                        Charge(vm, zone, tenant);
                    }
                    else
                    {
                        //the owner raised the rent. the tenant has to agree to it first.
                        vm.ForwardCommand(new VMNetZoneRentStateCmd()
                        {
                            ZoneUID = zone.UID,
                            AvatarID = tenant.AvatarID,
                            Status = VMTSOZoneRentStatus.Offered
                        });
                    }
                }
            }
        }

        private static Tuple<uint, uint> Key(VMTSOZone zone, VMTSOZoneTenant tenant)
        {
            return new Tuple<uint, uint>(zone.UID, tenant.AvatarID);
        }

        /// <summary>
        /// Takes one payment, unless the tenant still has time that they paid for. The tenant must have agreed to the zone's current rent.
        /// </summary>
        public void Charge(VM vm, VMTSOZone zone, VMTSOZoneTenant tenant)
        {
            var key = Key(zone, tenant);
            lock (InProgress)
            {
                if (!InProgress.Add(key)) return;
            }

            var charge = new VMZoneRentCharge()
            {
                ZoneUID = zone.UID,
                TenantID = tenant.AvatarID,
                OwnerID = vm.TSOState.OwnerID,
                Rent = zone.Rent,
                PeriodSeconds = zone.RentPeriod * 24u * 60u * 60u,
                PaidUntil = tenant.PaidUntil
            };
            var period = zone.RentPeriod;
            var wasTenant = tenant.Status != VMTSOZoneRentStatus.Offered;
            var wasOverdue = tenant.Status == VMTSOZoneRentStatus.Overdue;

            vm.GlobalLink.ChargeZoneRent(vm, charge, (result, paidUntil) =>
            {
                //may be on another thread, so the state can't be used here.
                lock (InProgress)
                {
                    InProgress.Remove(key);
                    if (result == VMZoneRentResult.Charged || result == VMZoneRentResult.AlreadyPaid) RetryAt.Remove(key);
                    else RetryAt[key] = GetTime() + RETRY_SECONDS;
                }

                if (result == VMZoneRentResult.Charged || result == VMZoneRentResult.AlreadyPaid)
                {
                    vm.ForwardCommand(new VMNetZoneRentStateCmd()
                    {
                        ZoneUID = charge.ZoneUID,
                        AvatarID = charge.TenantID,
                        Status = VMTSOZoneRentStatus.Paid,
                        Rent = charge.Rent,
                        RentPeriod = period,
                        PaidUntil = paidUntil,
                        Charged = result == VMZoneRentResult.Charged
                    });
                }
                else if (result == VMZoneRentResult.CannotPay && wasTenant && !wasOverdue)
                {
                    vm.ForwardCommand(new VMNetZoneRentStateCmd()
                    {
                        ZoneUID = charge.ZoneUID,
                        AvatarID = charge.TenantID,
                        Status = VMTSOZoneRentStatus.Overdue
                    });
                }
            });
        }
    }

    public class VMZoneRentCharge
    {
        public uint ZoneUID;
        public uint TenantID;
        public uint OwnerID;
        public int Rent;
        public uint PeriodSeconds;
        /// <summary>The end of the tenant's paid time according to the property's saved state.</summary>
        public uint PaidUntil;
    }

    public enum VMZoneRentResult
    {
        /// <summary>Something went wrong, or the payment can't be made at the moment. Try again later.</summary>
        Error,
        CannotPay,
        AlreadyPaid,
        Charged
    }
}
