using TheCafePOS_WPF.Core;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services.Interfaces;

namespace TheCafePOS_WPF.Services
{
    public class HeldOrderInfo
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public DateTime HeldTime { get; set; } = CafeClock.Now;
        public ObservableCollection<OrderItem> Items { get; set; } = new ObservableCollection<OrderItem>();
        public decimal TotalAmount { get; set; }
        public string Note { get; set; } = string.Empty;
        public string ServiceType { get; set; } = "Mang đi";
        public string Channel { get; set; } = StoreSettings.Counter;
        public string CustomerPhone { get; set; } = "";

        public string DisplaySummary => $"Đơn giữ {HeldTime:HH:mm:ss} - {Items.Count} món ({TotalAmount:N0}đ)";
    }

    public class HoldOrderService : Interfaces.IHoldOrderService
    {
        private readonly IOrderService _orders;

        public ObservableCollection<HeldOrderInfo> HeldOrders { get; private set; } = new ObservableCollection<HeldOrderInfo>();

        public HoldOrderService(LocalDatabase db, IOrderService orders)
        {
            _orders = orders;
            HeldOrders = new ObservableCollection<HeldOrderInfo>(db.Read<System.Collections.Generic.List<HeldOrderInfo>>("held-orders") ?? new());
            if (orders is DataStoreService store) store.CustomerPhoneChanged += FollowNewPhone;
        }

        // A held cart is linked to the member by number; when the owner changes the number, the cart follows (FR-12.03).
        private void FollowNewPhone(string oldPhone, string newPhone)
        {
            var linked = HeldOrders.Where(h => h.CustomerPhone == oldPhone).ToList();
            if (linked.Count == 0) return;
            foreach (var held in linked) held.CustomerPhone = newPhone;
            try { _orders.SaveWorkspace(HeldOrders, null); }
            catch { foreach (var held in linked) held.CustomerPhone = oldPhone; throw; }
        }

        public void HoldOrder(ObservableCollection<OrderItem> items, decimal totalAmount, string note = "", string serviceType = "Mang đi", string channel = StoreSettings.Counter, string customerPhone = "")
        {
            if (items == null || items.Count == 0) return;

            var heldInfo = new HeldOrderInfo
            {
                HeldTime = CafeClock.Now,
                TotalAmount = totalAmount,
                Note = note, ServiceType = serviceType, Channel = channel, CustomerPhone = customerPhone
            };

            foreach (var item in items)
            {
                heldInfo.Items.Add(OrderConfigurationService.Clone(item));
            }

            HeldOrders.Insert(0, heldInfo);
            try { _orders.SaveWorkspace(HeldOrders, null); }
            catch { HeldOrders.Remove(heldInfo); throw; }
        }

        // Customer left without paying: drop the held cart. Same removal and persistence as recalling it.
        public bool DiscardOrder(string id) => RecallOrder(id) is not null;

        public HeldOrderInfo? RecallOrder(string id)
        {
            for (int i = 0; i < HeldOrders.Count; i++)
            {
                if (HeldOrders[i].Id == id)
                {
                    var item = HeldOrders[i];
                    HeldOrders.RemoveAt(i);
                    try { _orders.SaveWorkspace(HeldOrders, null); }
                    catch { HeldOrders.Insert(i, item); throw; }
                    return item;
                }
            }
            return null;
        }
    }
}

