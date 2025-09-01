using System.Text.RegularExpressions;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;

namespace Hubs
{
    public class PaymentHub : Hub
    {
        public static string MerchantGroup(int merchantId) => $"merchant:{merchantId}";
        public static string InvoiceGroup(int invoiceId) => $"invoice:{invoiceId}";

        private readonly IMerchantMemberDal _memberDal;
        private readonly UserManager<ApplicationUser> _userManager;

        public PaymentHub(IMerchantMemberDal memberDal, UserManager<ApplicationUser> userManager)
        {
            _memberDal = memberDal; _userManager = userManager;
        }

        public async Task JoinMerchant(int merchantId)
        {
            var user = await _userManager.GetUserAsync(Context.User);
            var isAdmin = user != null && await _userManager.IsInRoleAsync(user, "Admin");
            if (!isAdmin)
            {
                var ok = _memberDal.GetList(x => x.MerchantId == merchantId && x.UserId == user!.Id && x.IsActive).Any();
                if (!ok) throw new HubException("not a member");
            }
            await Groups.AddToGroupAsync(Context.ConnectionId, MerchantGroup(merchantId));
        }

        public Task JoinInvoice(int invoiceId)
            => Groups.AddToGroupAsync(Context.ConnectionId, InvoiceGroup(invoiceId));
    }
}
