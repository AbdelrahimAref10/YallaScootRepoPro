using Domain.Enums;
using Domain.Models;
using Infrastructure;
using Infrastructure.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Presentation.Hubs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Presentation.Services
{
    public class MerchantNotificationHubService : IMerchantNotificationHubService
    {
        private readonly IHubContext<MerchantNotificationHub> _hubContext;
        private readonly DatabaseContext _context;

        public MerchantNotificationHubService(
            IHubContext<MerchantNotificationHub> hubContext,
            DatabaseContext context)
        {
            _hubContext = hubContext;
            _context = context;
        }

        public async Task SendToMerchantsAsync(
            IEnumerable<int> merchantIds,
            string title,
            string message,
            NotificationType notificationType,
            int? orderId = null,
            string? orderCode = null,
            string? titleAr = null,
            string? messageAr = null)
        {
            try
            {
                var ids = merchantIds?.Distinct().Where(id => id > 0).ToList() ?? new List<int>();
                if (ids.Count == 0)
                    return;

                var notifications = ids.Select(merchantId =>
                    MerchantNotification.Create(
                        merchantId,
                        title,
                        message,
                        notificationType,
                        orderId,
                        "System",
                        titleAr,
                        messageAr)).ToList();

                _context.MerchantNotifications.AddRange(notifications);
                await _context.SaveChangesAsync();

                foreach (var notification in notifications)
                {
                    var dto = new
                    {
                        MerchantNotificationId = notification.MerchantNotificationId,
                        MerchantId = notification.MerchantId,
                        Title = notification.Title,
                        Message = notification.Message,
                        TitleAr = notification.TitleAr,
                        MessageAr = notification.MessageAr,
                        OrderId = notification.OrderId,
                        OrderCode = orderCode,
                        NotificationType = notification.NotificationType,
                        IsRead = notification.IsRead,
                        CreatedDate = notification.CreatedDate
                    };

                    // Only the merchant's owner and staff are in this group.
                    await _hubContext.Clients
                        .Group(MerchantNotificationHub.GroupName(notification.MerchantId))
                        .SendAsync("NewMerchantNotification", dto);
                }
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"[MerchantNotificationHubService] Error: {ex.Message}");
            }
        }
    }
}
