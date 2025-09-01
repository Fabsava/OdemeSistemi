using System.Security.Claims;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Identity;

namespace Helpers
{
    public class TenantGuard
    {
        private readonly UserManager<ApplicationUser> _users;
        private readonly ISubscriptionDal _subs;
        public TenantGuard(UserManager<ApplicationUser> users, ISubscriptionDal subs)
        {
            _users = users; _subs = subs;
        }

        public async Task<(ApplicationUser me, int? subId, bool isSysAdmin, bool isTenantAdmin)> WhoAmI(ClaimsPrincipal principal)
        {
            var me = await _users.GetUserAsync(principal);
            var isSysAdmin = me != null && await _users.IsInRoleAsync(me, "Admin");
            var isTenantAdmin = me?.IsTenantAdmin == true;
            return (me!, me?.SubscriptionId, isSysAdmin, isTenantAdmin);
        }

        public bool SameTenant(int? userSubId, int targetSubId) => userSubId is int s && s == targetSubId;
    }
}
